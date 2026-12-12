using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Degerlendirme.Raporlama;
using Sds.Api.Domain;

namespace Sds.Api.Controllers;

/// <summary>Bankadaki sorunun bir sınavdaki kullanımı ve o sınavın analizinden gelen istatistikleri.</summary>
public record KullanimBilgisi(int SinavId, int DersId, string Donem, string Sinav, int SoruNo, int? OgrenciSayisi, decimal? Basari,
    decimal? Guclik, decimal? AyirtEdicilik, bool Iptal, bool Erisilebilir, string Yol = "");

/// <summary>
/// Bankadaki soru. Metin, seçenekler ve doğru cevap yalnızca dersin öğretim elemanlarına gösterilir (diğerlerine null).
/// Degisim: son kullanımın başarısı − ilk kullanımın başarısı (yüzde puanı).
/// </summary>
public record BankaSorusuBilgisi(
    int Id, string DersKodu, string Tur, string? Metin, List<SecenekOnerisi>? Secenekler, string? DogruCevap, string? Konu, string? Notlar,
    List<string> Ciktilar, int KullanimSayisi, decimal? OrtalamaBasari, decimal? SonBasari, decimal? Degisim, List<string> Uyarilar,
    List<KullanimBilgisi> Kullanimlar, string OlusturanAdi, DateTime OlusturmaTarihi);

public record BankaListesi(string DersKodu, string DersAdi, bool MetinGorunur, bool Duzenleyebilir, List<BankaSorusuBilgisi> Sorular);

/// <summary>Sınavdaki bir soru için bankada bulunan aynı (Ayni) veya benzer metinli soru.</summary>
public record BankaEslesmeOnerisi(int BankaSorusuId, string Metin, bool Ayni, decimal Benzerlik, int KullanimSayisi, decimal? OrtalamaBasari);

public record SinavBankaSorusu(
    int SoruNo, decimal Puan, bool Klasik, bool Iptal, string? Metin, string? DogruCevap, decimal? Basari, decimal? Guclik, decimal? AyirtEdicilik,
    BankaSorusuBilgisi? Banka, BankaEslesmeOnerisi? Oneri);

public record SinavBankaDurumu(int SinavId, string DersKodu, string Sinav, string Donem, List<SinavBankaSorusu> Sorular);

/// <summary>BankaSorusuId verilirse soru o banka sorusuna bağlanır (tekrar kullanım); verilmezse metinle yeni banka sorusu açılır.</summary>
public record BankayaEkle(int SoruNo, string? Metin = null, int? BankaSorusuId = null, string? Konu = null);

public record BankaGuncelleme(string? Metin, string? Konu, string? Notlar);

/// <summary>
/// Soru bankası. Yönerge: "Tekrar kullanılan soruların geçmiş başarısı soru bankasında izlenir; erişim ve gizlilik kurallarına
/// uyulur." Banka ders koduna bağlıdır. Sınav analizinden soru bankaya eklenir; aynı metinli soru daha önce kullanıldıysa yeni kayıt
/// açılmaz, mevcut soruya kullanım olarak bağlanır. Her kullanımın başarısı, güçlüğü ve ayırt ediciliği o sınavın analizinden
/// hesaplanır (saklanmaz). Gizlilik: soru metni sınav güvenliği gereği yalnızca o ders kodunun öğretim elemanlarına açıktır;
/// bölüm başkanı ve dekanlık istatistikleri görür. Öğrenci kimliği hiçbir yerde yer almaz. Banka kaydı sınav kaydını değiştirmediği
/// için arşivdeki sınavların soruları da bankaya eklenebilir.
/// </summary>
[ApiController]
[Route("api/soru-bankasi")]
[Authorize(Policy = Yetki.Okuyucu)]
public partial class SoruBankasiController(SdsDbContext db) : ControllerBase
{
    private static readonly JsonSerializerOptions JsonAyari = new(JsonSerializerDefaults.Web);
    private readonly Dictionary<int, SinavAnaliziYaniti?> analizler = [];

    // ------------------------------------------------------------------------------------------------ Metin eşleştirme

    [GeneratedRegex(@"^\s*(soru\s*)?\d+\s*[\.\)\-:]\s*", RegexOptions.IgnoreCase)]
    private static partial Regex SoruNumarasi();

    [GeneratedRegex(@"[^\p{L}\p{N}]+")]
    private static partial Regex Ayirac();

    /// <summary>Küçük harf, baştaki soru numarası ve noktalama atılmış, boşlukları sadeleştirilmiş metin.</summary>
    public static string Normal(string metin) =>
        Ayirac().Replace(SoruNumarasi().Replace(metin, "").ToLower(ResmiFormUretici.Tr), " ").Trim();

    public static string Parmakizi(string metin) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Normal(metin))))[..32];

    /// <summary>Kelime kümelerinin Jaccard benzerliği (0–1).</summary>
    public static decimal Benzerlik(string a, string b)
    {
        var x = Normal(a).Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        var y = Normal(b).Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        if (x.Count == 0 || y.Count == 0) return 0;
        return Math.Round((decimal)x.Intersect(y).Count() / x.Union(y).Count(), 2);
    }

    public const decimal BenzerlikEsigi = 0.6m;

    // ------------------------------------------------------------------------------------------------ Banka listesi

    /// <summary>Dersin kodundaki banka soruları ve her kullanımın istatistikleri.</summary>
    [HttpGet("dersler/{dersId:int}")]
    public async Task<ActionResult<BankaListesi>> DersBankasi(int dersId)
    {
        var ders = await (await db.GorulebilirDerslerAsync(User.KullaniciId())).AsNoTracking().FirstOrDefaultAsync(d => d.Id == dersId);
        if (ders is null) return NotFound(new { mesaj = "Ders bulunamadı veya bu derse erişim yetkiniz yok." });
        var metinGorunur = await KodEgitmeniMiAsync(ders.Kod);
        var sorular = await db.BankaSorulari.AsNoTracking().Include(s => s.Kullanimlar).Where(s => s.DersKodu == ders.Kod)
            .OrderBy(s => s.Id).ToListAsync();
        var liste = new List<BankaSorusuBilgisi>();
        foreach (var s in sorular) liste.Add(await BilgiAsync(s, metinGorunur));
        return new BankaListesi(ders.Kod, ders.Ad, metinGorunur, metinGorunur, liste.OrderByDescending(x => x.KullanimSayisi).ThenBy(x => x.Id).ToList());
    }

    /// <summary>Soru bankası raporu (PDF, Word veya Excel). Soru metinleri ekrandaki gibi yalnızca dersin öğretim elemanlarına yazılır.</summary>
    [HttpGet("dersler/{dersId:int}/rapor")]
    public async Task<IActionResult> Rapor(int dersId, string? bicim = null)
    {
        if (RaporBicimleri.Coz(bicim) is not { } b) return BadRequest(new { mesaj = RaporBicimleri.Hata });
        var liste = await DersBankasi(dersId);
        if (liste.Value is not { } l) return liste.Result!;
        var ders = await RaporImzalari.DersiAsync(db, dersId);
        var (icerik, mime, ad) = RaporCizici.Ciz(RaporEkBelgeleri.SoruBankasi(ders, l) with { Imzalar = [RaporImzalari.Sorumlu(ders)] }, b);
        return File(icerik, mime, ad);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    [Islem(IslemKategorisi.Ders, "Soru bankası sorusu güncellendi")]
    public async Task<ActionResult<BankaSorusuBilgisi>> Guncelle(int id, BankaGuncelleme istek)
    {
        var s = await db.BankaSorulari.Include(x => x.Kullanimlar).FirstOrDefaultAsync(x => x.Id == id);
        if (s is null || !await KodEgitmeniMiAsync(s.DersKodu)) return NotFound(new { mesaj = "Soru bulunamadı veya bu soruya erişim yetkiniz yok." });
        if (istek.Metin is { } m)
        {
            m = m.Trim();
            if (m.Length is < 5 or > 4000) return BadRequest(new { mesaj = "Soru metni 5–4000 karakter olmalıdır." });
            s.Metin = m;
            s.Parmakizi = Parmakizi(m);
        }
        s.Konu = string.IsNullOrWhiteSpace(istek.Konu) ? null : istek.Konu.Trim()[..Math.Min(150, istek.Konu.Trim().Length)];
        s.Notlar = string.IsNullOrWhiteSpace(istek.Notlar) ? null : istek.Notlar.Trim()[..Math.Min(2000, istek.Notlar.Trim().Length)];
        s.GuncellemeTarihi = DateTime.UtcNow;
        await db.SaveChangesAsync();
        HttpContext.IslemHedefAdi($"{s.DersKodu} soru bankası #{s.Id}");
        return await BilgiAsync(s, true);
    }

    // ------------------------------------------------------------------------------------------------ Sınav görünümü

    /// <summary>Sınavın soruları: bankadaki karşılığı ve geçmiş kullanımları, yoksa aynı/benzer metinli banka sorusu önerisi.</summary>
    [HttpGet("sinavlar/{sinavId:int}")]
    public async Task<ActionResult<SinavBankaDurumu>> SinavDurumu(int sinavId)
    {
        var (sinav, ders, hata) = await SinavAsync(sinavId);
        if (hata is not null) return hata;
        var analiz = await AnalizAsync(sinav!);
        var sorular = await db.SinavSorulari.AsNoTracking().Where(q => q.SinavId == sinavId).OrderBy(q => q.SoruNo).ToListAsync();
        var metinler = await db.SoruMetinleri.AsNoTracking().Where(m => m.SinavId == sinavId).ToDictionaryAsync(m => m.SoruNo, m => m.Metin);
        var anahtar = await AnahtarAsync(sinavId);
        var banka = await db.BankaSorulari.AsNoTracking().Include(b => b.Kullanimlar).Where(b => b.DersKodu == ders!.Kod).ToListAsync();
        var kullanimlar = banka.SelectMany(b => b.Kullanimlar.Where(k => k.SinavId == sinavId).Select(k => (k.SoruNo, BankaSorusu: b))).ToList();
        var bagliIdler = kullanimlar.Select(k => k.BankaSorusu.Id).ToHashSet();

        var sonuc = new List<SinavBankaSorusu>();
        foreach (var q in sorular)
        {
            var a = analiz?.Sorular.FirstOrDefault(x => x.SoruNo == q.SoruNo);
            var bagli = kullanimlar.FirstOrDefault(k => k.SoruNo == q.SoruNo).BankaSorusu;
            var metin = metinler.GetValueOrDefault(q.SoruNo) ?? bagli?.Metin;
            BankaEslesmeOnerisi? oneri = null;
            if (bagli is null && metin is not null)
            {
                var parmak = Parmakizi(metin);
                var aday = banka.Where(b => !bagliIdler.Contains(b.Id))
                    .Select(b => (b, Ayni: b.Parmakizi == parmak, Puan: b.Parmakizi == parmak ? 1m : Benzerlik(metin, b.Metin)))
                    .Where(x => x.Puan >= BenzerlikEsigi).OrderByDescending(x => x.Puan).FirstOrDefault();
                if (aday.b is not null)
                {
                    var bilgi = await BilgiAsync(aday.b, true);
                    oneri = new BankaEslesmeOnerisi(aday.b.Id, aday.b.Metin, aday.Ayni, aday.Puan, bilgi.KullanimSayisi, bilgi.OrtalamaBasari);
                }
            }
            sonuc.Add(new SinavBankaSorusu(q.SoruNo, q.Puan, q.Klasik, q.Iptal, metin, anahtar.GetValueOrDefault(q.SoruNo),
                a is null || a.Iptal ? null : a.BasariOrani, a?.Guclik, a?.AyirtEdicilik, bagli is null ? null : await BilgiAsync(bagli, true), oneri));
        }
        return new SinavBankaDurumu(sinavId, ders!.Kod, DonemAnalizServisi.SinavAdi(sinav!), KuralServisi.DonemAdi(ders.AkademikYil, ders.Donem), sonuc);
    }

    /// <summary>
    /// Sınav sorularını bankaya ekler. Aynı metinli soru bankada varsa yeni kayıt açılmaz, mevcut soruya kullanım olarak bağlanır.
    /// </summary>
    [HttpPost("sinavlar/{sinavId:int}")]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    [Islem(IslemKategorisi.Sinav, "Sorular soru bankasına eklendi", IslemHedefi.Sinav)]
    public async Task<ActionResult<SinavBankaDurumu>> Ekle(int sinavId, List<BankayaEkle> istek)
    {
        var (sinav, ders, hata) = await SinavAsync(sinavId);
        if (hata is not null) return hata;
        if (istek is not { Count: > 0 }) return BadRequest(new { mesaj = "Eklenecek soru seçilmedi." });
        var sorular = await db.SinavSorulari.AsNoTracking().Where(q => q.SinavId == sinavId).ToDictionaryAsync(q => q.SoruNo);
        var metinler = await db.SoruMetinleri.AsNoTracking().Where(m => m.SinavId == sinavId).ToDictionaryAsync(m => m.SoruNo);
        var anahtar = await AnahtarAsync(sinavId);
        var mevcut = await db.SoruKullanimlari.Where(k => k.SinavId == sinavId).ToListAsync();
        var adi = (await db.Kullanicilar.FindAsync(User.KullaniciId()))?.TamAd ?? "";
        var yeni = 0; var bagli = 0;

        foreach (var e in istek.DistinctBy(x => x.SoruNo))
        {
            if (!sorular.TryGetValue(e.SoruNo, out var q)) return BadRequest(new { mesaj = $"Sınavda {e.SoruNo}. soru yok." });
            if (mevcut.Any(k => k.SoruNo == e.SoruNo)) return BadRequest(new { mesaj = $"S{e.SoruNo} zaten soru bankasında." });
            BankaSorusu? hedef;
            if (e.BankaSorusuId is { } bid)
            {
                hedef = await db.BankaSorulari.FirstOrDefaultAsync(b => b.Id == bid && b.DersKodu == ders!.Kod);
                if (hedef is null) return BadRequest(new { mesaj = $"S{e.SoruNo} için seçilen banka sorusu bu derse ait değil." });
            }
            else
            {
                var metin = (e.Metin ?? metinler.GetValueOrDefault(e.SoruNo)?.Metin ?? "").Trim();
                if (metin.Length is < 5 or > 4000) return BadRequest(new { mesaj = $"S{e.SoruNo} için soru metnini yazın (5–4000 karakter)." });
                var parmak = Parmakizi(metin);
                hedef = await db.BankaSorulari.FirstOrDefaultAsync(b => b.DersKodu == ders!.Kod && b.Parmakizi == parmak);
                if (hedef is null)
                {
                    hedef = new BankaSorusu
                    {
                        DersKodu = ders!.Kod, BolumId = ders.BolumId, Metin = metin, Parmakizi = parmak,
                        Tur = q.Klasik || sinav!.Format == SinavFormati.AcikUclu ? BankaSoruTuru.AcikUclu : BankaSoruTuru.CoktanSecmeli,
                        SeceneklerJson = metinler.GetValueOrDefault(e.SoruNo)?.SeceneklerJson, DogruCevap = anahtar.GetValueOrDefault(e.SoruNo),
                        Konu = string.IsNullOrWhiteSpace(e.Konu) ? null : e.Konu.Trim(), OlusturanAdi = adi,
                    };
                    db.BankaSorulari.Add(hedef);
                    yeni++;
                }
            }
            if (hedef.Id != 0 && mevcut.Any(k => k.BankaSorusuId == hedef.Id) || db.SoruKullanimlari.Local.Any(k => k.SinavId == sinavId && k.BankaSorusu == hedef))
                return BadRequest(new { mesaj = $"S{e.SoruNo} ile eşleşen banka sorusu bu sınavda başka bir soruya zaten bağlı." });
            if (hedef.Id != 0) bagli++;
            db.SoruKullanimlari.Add(new SoruKullanimi { BankaSorusu = hedef, SinavId = sinavId, SoruNo = e.SoruNo });
        }
        await db.SaveChangesAsync();
        HttpContext.IslemAyrintisi($"{yeni} yeni soru, {bagli} tekrar kullanım");
        return await SinavDurumu(sinavId);
    }

    /// <summary>Sorunun banka bağlantısını kaldırır; başka kullanımı kalmayan banka sorusu silinir.</summary>
    [HttpDelete("sinavlar/{sinavId:int}/{soruNo:int}")]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    [Islem(IslemKategorisi.Sinav, "Soru bankası bağlantısı kaldırıldı", IslemHedefi.Sinav)]
    public async Task<IActionResult> Kaldir(int sinavId, int soruNo)
    {
        var (_, _, hata) = await SinavAsync(sinavId);
        if (hata is not null) return hata;
        var k = await db.SoruKullanimlari.Include(x => x.BankaSorusu).ThenInclude(b => b.Kullanimlar).FirstOrDefaultAsync(x => x.SinavId == sinavId && x.SoruNo == soruNo);
        if (k is null) return NotFound(new { mesaj = "Bu soru bankada değil." });
        if (k.BankaSorusu.Kullanimlar.Count == 1) db.BankaSorulari.Remove(k.BankaSorusu);
        else db.SoruKullanimlari.Remove(k);
        await db.SaveChangesAsync();
        HttpContext.IslemAyrintisi($"S{soruNo}");
        return NoContent();
    }

    // ------------------------------------------------------------------------------------------------ Yardımcılar

    /// <summary>Sınav, dersin eğitmenine açıktır ve analizin hazır olması (not düzenleme adımı) gerekir.</summary>
    private async Task<(Sinav?, Ders?, ActionResult?)> SinavAsync(int sinavId)
    {
        var sinav = await db.GorulebilirSinavAsync(sinavId, User.KullaniciId());
        if (sinav is null) return (null, null, NotFound(new { mesaj = "Sınav bulunamadı." }));
        if (!await db.EgitmenMiAsync(sinav.DersId, User.KullaniciId()))
            return (null, null, StatusCode(403, new { mesaj = "Sınavın soru bankası işlemleri dersin öğretim elemanlarına açıktır." }));
        if (sinav.TamamlananAdim < 4)
            return (null, null, BadRequest(new { mesaj = "Soru bankası için sınav girişinin en az not düzenleme adımına kadar tamamlanması gerekir." }));
        var ders = await db.Dersler.AsNoTracking().FirstAsync(d => d.Id == sinav.DersId);
        return (sinav, ders, null);
    }

    private Task<bool> KodEgitmeniMiAsync(string kod)
    {
        var id = User.KullaniciId();
        return db.Dersler.AnyAsync(d => d.Kod == kod && d.Egitmenler.Any(e => e.KullaniciId == id));
    }

    private async Task<Dictionary<int, string>> AnahtarAsync(int sinavId) =>
        await db.KitapcikSorulari.AsNoTracking().Where(k => k.SinavId == sinavId && k.Kitapcik == 'A')
            .ToDictionaryAsync(k => k.SoruNo, k => k.DogruCevap);

    private async Task<SinavAnaliziYaniti?> AnalizAsync(Sinav sinav)
    {
        if (analizler.TryGetValue(sinav.Id, out var a)) return a;
        try { a = sinav.TamamlananAdim >= 4 ? await SinavAnalizServisi.HesaplaAsync(db, sinav) : null; }
        catch (InvalidOperationException) { a = null; }
        return analizler[sinav.Id] = a;
    }

    private async Task<BankaSorusuBilgisi> BilgiAsync(BankaSorusu s, bool metinGorunur)
    {
        var kullaniciId = User.KullaniciId();
        var sinavIdleri = s.Kullanimlar.Select(k => k.SinavId).ToList();
        var sinavlar = await db.Sinavlar.AsNoTracking().Include(x => x.Ders).Where(x => sinavIdleri.Contains(x.Id)).ToListAsync();
        var erisilebilir = (await (await db.GorulebilirDerslerAsync(kullaniciId)).Where(d => d.Kod == s.DersKodu).Select(d => d.Id).ToListAsync()).ToHashSet();
        var ciktilar = await db.SoruOgrenmeCiktilari.AsNoTracking()
            .Where(e => sinavIdleri.Contains(e.SinavId) && e.Duzey == CiktiDuzeyi.Birincil)
            .Select(e => new { e.SinavId, e.SoruNo, e.OgrenmeCiktisi.SiraNo }).ToListAsync();

        var kullanimlar = new List<KullanimBilgisi>();
        foreach (var k in s.Kullanimlar)
        {
            var sinav = sinavlar.FirstOrDefault(x => x.Id == k.SinavId);
            if (sinav is null) continue;
            // Bölüm başkanlığı ve dekanlık, raporu gönderilmemiş sınavın soru istatistiklerini görmez
            var a = metinGorunur || RaporDurumlari.BirimeAcik(sinav.RaporDurumu) ? await AnalizAsync(sinav) : null;
            var q = a?.Sorular.FirstOrDefault(x => x.SoruNo == k.SoruNo);
            kullanimlar.Add(new KullanimBilgisi(sinav.Id, sinav.DersId, KuralServisi.DonemAdi(sinav.Ders.AkademikYil, sinav.Ders.Donem),
                DonemAnalizServisi.SinavAdi(sinav), k.SoruNo, a?.Ozet.Giren, q is null || q.Iptal ? null : q.BasariOrani, q?.Guclik, q?.AyirtEdicilik,
                q?.Iptal ?? false, erisilebilir.Contains(sinav.DersId), SinavAnahtari.Yol(sinav)));
        }
        kullanimlar = kullanimlar.OrderBy(x => sinavlar.First(y => y.Id == x.SinavId) is var y
            ? KuralServisi.DonemAnahtari(y.Ders.AkademikYil, y.Ders.Donem) * 10 + (int)y.Tur : 0).ToList();

        var olculen = kullanimlar.Where(x => x.Basari.HasValue).ToList();
        decimal? ort = olculen.Count == 0 ? null : Math.Round(olculen.Average(x => x.Basari!.Value), 1);
        var son = olculen.LastOrDefault();
        decimal? degisim = olculen.Count >= 2 ? Math.Round(son!.Basari!.Value - olculen[0].Basari!.Value, 1) : null;
        var uyarilar = new List<string>();
        if (son?.AyirtEdicilik is { } d && d < 0.20m) uyarilar.Add($"Son kullanımda ayırt edicilik düşük (D = {d.ToString("0.##", ResmiFormUretici.Tr)})");
        if (son?.Guclik is { } p && p > 0.90m) uyarilar.Add("Son kullanımda çok kolay (p > 0,90)");
        if (son?.Guclik is { } p2 && p2 < 0.20m) uyarilar.Add("Son kullanımda çok zor (p < 0,20)");
        if (degisim is <= -15) uyarilar.Add($"Başarı ilk kullanıma göre {(-degisim.Value).ToString("0.#", ResmiFormUretici.Tr)} puan düştü");
        if (kullanimlar.Any(x => x.Iptal)) uyarilar.Add("Bir kullanımda iptal edildi");

        return new BankaSorusuBilgisi(s.Id, s.DersKodu, s.Tur.ToString(), metinGorunur ? s.Metin : null,
            metinGorunur && s.SeceneklerJson is not null ? JsonSerializer.Deserialize<List<SecenekOnerisi>>(s.SeceneklerJson, JsonAyari) : null,
            metinGorunur ? s.DogruCevap : null, s.Konu, metinGorunur ? s.Notlar : null,
            ciktilar.Where(c => s.Kullanimlar.Any(k => k.SinavId == c.SinavId && k.SoruNo == c.SoruNo))
                .Select(c => c.SiraNo).Distinct().Order().Select(n => $"ÖÇ{n}").ToList(), kullanimlar.Count, ort, son?.Basari, degisim, uyarilar, kullanimlar,
            s.OlusturanAdi, s.OlusturmaTarihi);
    }
}
