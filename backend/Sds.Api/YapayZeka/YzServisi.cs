using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.YapayZeka;

/// <summary>Kimliği geri açılmış yanıt ve kaydın kimliği.</summary>
public record YzSonucu(string Metin, string Model, long CagriId, int MaskelenenSayisi, string GonderilenMetin);

/// <summary>
/// Yapay zekâ özelliklerinin tek giriş noktası. Ayarlardaki sağlayıcı ve modeli seçer, metni kimliksizleştirip gönderir,
/// yanıttaki takma adları geri açar ve her çağrıyı (başarılı ya da başarısız) değiştirilemez bir kayda yazar.
/// Yapay zekâ yalnızca öneri üretir; bu servis hiçbir notu veya kaydı değiştirmez.
/// </summary>
public class YzServisi(SdsDbContext db, IEnumerable<IYzSaglayici> saglayicilar, IHttpContextAccessor erisim, ILogger<YzServisi> gunluk)
{
    // Yanıt kaydı dönem yorumu gibi uzun JSON yanıtları kesmeden saklar (kayıttan yeniden okunur)
    private const int MetinSiniri = 20000;

    /// <summary>
    /// Geçici sağlayıcı hatalarında (yoğunluk, istek sınırı, sunucu hatası) tekrar denemeden önceki beklemeler. İlk istek + bu
    /// kadar tekrar yapılır; kalıcı hatalar (geçersiz anahtar, ret) tekrar denenmez. Testlerde sıfırlanır.
    /// </summary>
    public static TimeSpan[] TekrarBeklemeleri { get; set; } = [TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(8)];

    /// <summary>Tek denemenin en uzun süresi; aşılırsa istek geçici hata sayılır ve tekrar denenir (sağlayıcı takılırsa beklenmez).</summary>
    public static TimeSpan IstekZamanAsimi { get; set; } = TimeSpan.FromSeconds(90);

    public IYzSaglayici Saglayici(YzSaglayiciTuru tur) => saglayicilar.Single(s => s.Tur == tur);

    public async Task<YzAyari> AyarAsync() =>
        await db.YzAyarlari.FirstOrDefaultAsync() ?? new YzAyari();

    public static string Model(YzAyari ayar) => ayar.Saglayici switch
    {
        YzSaglayiciTuru.Gemini => ayar.GeminiModeli,
        YzSaglayiciTuru.Claude => ayar.ClaudeModeli,
        _ => DenemeSaglayici.ModelAdi,
    };

    /// <summary>
    /// İsteği gönderir. Sistem talimatı ve mesaj <paramref name="kimlik"/> ile maskelenir (talimat da kişisel veri içerebilir);
    /// yanıt geri açılarak döner. Yapay zekâ kapalıysa veya sağlayıcı hazır değilse <see cref="YzHatasi"/> fırlatır.
    /// </summary>
    public async Task<YzSonucu> CalistirAsync(string amac, string sistem, string mesaj, Kimliksizlestirici kimlik,
        JsonObject? jsonSemasi = null, int? dersId = null, int? sinavId = null, CancellationToken iptal = default,
        IReadOnlyList<YzEki>? ekler = null, string? denemeYaniti = null)
    {
        var ayar = await AyarAsync();
        if (!ayar.Etkin) throw new YzHatasi("Yapay zekâ özellikleri yönetici tarafından kapatılmış.");
        var saglayici = Saglayici(ayar.Saglayici);
        var model = Model(ayar);

        var maskeliSistem = kimlik.Maskele(sistem);
        var maskelenen = kimlik.MaskelenenSayisi;
        var maskeliMesaj = kimlik.Maskele(mesaj);
        maskelenen += kimlik.MaskelenenSayisi;

        var kayit = new YzCagrisi
        {
            Amac = amac,
            Saglayici = ayar.Saglayici,
            IstenenModel = model,
            DersId = dersId,
            SinavId = sinavId,
            MaskelenenSayisi = maskelenen,
            GonderilenMetin = Kisalt($"[Sistem]\n{maskeliSistem}\n\n[Mesaj]\n{maskeliMesaj}" +
                string.Concat((ekler ?? []).Select(e => $"\n\n[Ek] {e.Ad} ({e.MimeTuru}, {e.Veri.Length:N0} bayt; olduğu gibi gönderildi)"))),
        };
        await KullaniciyiYazAsync(kayit);

        var sure = Stopwatch.StartNew();
        try
        {
            var istek = new YzIstegi(maskeliSistem, maskeliMesaj, jsonSemasi, Ekler: ekler, DenemeYaniti: denemeYaniti);
            YzYaniti yanit;
            for (var deneme = 0; ; deneme++)
            {
                try
                {
                    using var sinir = CancellationTokenSource.CreateLinkedTokenSource(iptal);
                    sinir.CancelAfter(IstekZamanAsimi);
                    try
                    {
                        yanit = await saglayici.TamamlaAsync(istek, model, sinir.Token);
                    }
                    catch (OperationCanceledException e) when (!iptal.IsCancellationRequested)
                    {
                        throw new YzHatasi($"Sağlayıcı {IstekZamanAsimi.TotalSeconds:0} saniye içinde yanıt vermedi.", e, gecici: true);
                    }
                    break;
                }
                catch (YzHatasi e) when (e.Gecici && deneme < TekrarBeklemeleri.Length)
                {
                    gunluk.LogWarning("Yapay zekâ ({Amac}) geçici hata, {Sure} ms sonra {Deneme}. tekrar: {Hata}", amac,
                        sure.ElapsedMilliseconds, deneme + 1, e.Message);
                    await Task.Delay(TekrarBeklemeleri[deneme], iptal);
                }
                catch (YzHatasi e) when (e.Gecici)
                {
                    throw new YzHatasi($"{e.Message} ({deneme + 1} kez denendi; sağlayıcı şu an yoğun, birkaç dakika sonra tekrar deneyin.)", e, gecici: true);
                }
            }
            kayit.Basarili = true;
            kayit.YanitModeli = yanit.Model;
            kayit.YanitMetni = Kisalt(yanit.Metin);
            kayit.GirdiTokeni = yanit.GirdiTokeni;
            kayit.CiktiTokeni = yanit.CiktiTokeni;
            kayit.SureMs = (int)sure.ElapsedMilliseconds;
            db.YzCagrilari.Add(kayit);
            await db.SaveChangesAsync(iptal);
            return new YzSonucu(kimlik.GeriAc(yanit.Metin), yanit.Model, kayit.Id, maskelenen, kayit.GonderilenMetin);
        }
        catch (YzHatasi e)
        {
            kayit.Basarili = false;
            kayit.Hata = Kisalt(e.Message, 500);
            kayit.SureMs = (int)sure.ElapsedMilliseconds;
            db.YzCagrilari.Add(kayit);
            await db.SaveChangesAsync(CancellationToken.None);
            throw;
        }
    }

    private async Task KullaniciyiYazAsync(YzCagrisi kayit)
    {
        var kullanici = erisim.HttpContext?.User;
        if (kullanici?.Identity?.IsAuthenticated != true) return;
        var id = kullanici.KullaniciId();
        var k = await db.Kullanicilar.AsNoTracking().Where(x => x.Id == id).Select(x => new { x.Id, x.Unvan, x.Ad, x.Soyad }).FirstOrDefaultAsync();
        if (k is null) return;
        kayit.KullaniciId = k.Id;
        kayit.KullaniciAdi = string.Join(' ', new[] { k.Unvan, k.Ad, k.Soyad }.Where(s => !string.IsNullOrWhiteSpace(s)));
    }

    /// <summary>En fazla <paramref name="n"/> karakter (kısaltılırsa "…" dahil); sütun sınırını aşmaz.</summary>
    public static string Kisalt(string s, int n = MetinSiniri) => s.Length <= n ? s : s[..(n - 1)] + "…";
}
