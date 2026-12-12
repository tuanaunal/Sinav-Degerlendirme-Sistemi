using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;
using Sds.Api.YapayZeka;

namespace Sds.Api.Controllers;

/// <summary>
/// AnaSoruNolari[i]: kitapçığın (i+1). sorusunun A kitapçığındaki numarası. SikEslemeleri[i]: o sorunun şık eşlemesi ("CABDE": bu
/// kitapçığın A şıkkı A kitapçığında C'dir…); boş/null: şıklar A ile aynı sırada.
/// </summary>
public record KitapcikSiralamasi(char Kitapcik, List<int?> AnaSoruNolari, List<string?>? SikEslemeleri = null);
/// <summary>Anahtarlar: kitapçık → soru sırasıyla doğru cevaplar (A dahil); arayüz şık eşlemesi önerisi için kullanır.</summary>
public record KitapcikEslestirmeBilgisi(int SoruSayisi, bool Gerekli, bool Kaydedildi, List<KitapcikSiralamasi> Kitapciklar,
    Dictionary<string, List<string>>? Anahtarlar = null);
public record KitapcikEslestirmeKaydi(List<KitapcikSiralamasi> Kitapciklar);

public record CiktiBilgisi(int Id, int SiraNo, string Aciklama, List<int> Sorular);
/// <summary>Iliskiler: her soru–çıktı ilişkisinin düzeyi, puan payı ve gerekçesi. MetniOlanSoruSayisi: yapay zekâ önerisine girebilecek soru sayısı.</summary>
public record CiktiDurumu(
    int SoruSayisi, bool KitapcikEslestirmeGerekli, bool KitapcikEslestirmeKaydedildi,
    List<CiktiBilgisi> Ciktilar, int GetirilebilecekSayisi, string? GetirilecekDonem,
    List<SoruCiktiIliskisi>? Iliskiler = null, int MetniOlanSoruSayisi = 0);
public record YeniCikti(string Aciklama);
public record CiktiSorulari(int CiktiId, List<int> Sorular);
/// <summary>
/// Iliskiler verilirse (düzey, pay, gerekçe ile) kullanılır; yoksa eski biçim Eslestirmeler'den paylar eşit bölünür ve en küçük
/// numaralı çıktı birincil olur. YzOneriCagriId, ilişkilerin yapay zekâ önerisinden geldiğini işlem kaydına yazdırır.
/// </summary>
public record CiktiEslestirmeKaydi(List<CiktiSorulari>? Eslestirmeler, bool Tamamla, List<SoruCiktiIliskisi>? Iliskiler = null, long? YzOneriCagriId = null);

/// <summary>
/// Sorular: yalnızca bu sorular için öneri (boşsa tümü). KisiselVeriYokOnayi: metni kaydedilmemiş sorular PDF soru dosyasından okunacaksa
/// dosya olduğu gibi gönderilir; öğretim elemanı dosyanın öğrenci kişisel verisi içermediğini onaylamalıdır.
/// </summary>
public record CiktiOneriIstegi(List<int>? Sorular = null, bool KisiselVeriYokOnayi = false);

/// <summary>
/// Kitapçık eşleştirmesi (2. adım) ve öğrenme çıktıları (5. adım): B, C… kitapçıklarının sorularının A kitapçığındaki karşılıkları ve
/// dersin öğrenme çıktılarının hangi sorularla ölçüldüğü. Tamamlanınca sınav analize hazır olur.
/// </summary>
[ApiController]
[Route("api/sinavlar/{id:int}")]
[Authorize(Policy = Yetki.OgretimUyesi)]
public class OgrenmeCiktilariController(SdsDbContext db, YzServisi yz) : ControllerBase
{
    // ------------------------------------------------------------------ Kitapçık soru eşleştirme

    [HttpGet("kitapcik-eslestirme")]
    public async Task<ActionResult<KitapcikEslestirmeBilgisi>> KitapcikGetir(int id)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });

        var tumu = await db.KitapcikSorulari.Where(k => k.SinavId == id).ToListAsync();
        var sorular = tumu.Where(k => k.Kitapcik != 'A').ToList();
        var kitapciklar = Enumerable.Range(1, sinav.KitapcikSayisi - 1).Select(i => (char)('A' + i))
            .Select(h => new KitapcikSiralamasi(h,
                Enumerable.Range(1, sinav.TestSoruSayisi).Select(no => sorular.FirstOrDefault(k => k.Kitapcik == h && k.SoruNo == no)?.AnaSoruNo).ToList(),
                Enumerable.Range(1, sinav.TestSoruSayisi).Select(no => sorular.FirstOrDefault(k => k.Kitapcik == h && k.SoruNo == no)?.SikEslemesi).ToList()))
            .ToList();
        var anahtarlar = tumu.GroupBy(k => k.Kitapcik.ToString())
            .ToDictionary(g => g.Key, g => g.OrderBy(k => k.SoruNo).Select(k => k.DogruCevap).ToList());
        return new KitapcikEslestirmeBilgisi(sinav.TestSoruSayisi, sinav.KitapcikSayisi > 1, sinav.KitapcikEslestirmeKaydedildi, kitapciklar, anahtarlar);
    }

    /// <summary>
    /// Her kitapçık için: kitapçıktaki i. sorunun A kitapçığındaki numarası. Her A sorusu tam bir kez kullanılmalı ve
    /// iki kitapçıktaki doğru cevaplar aynı olmalıdır (farklıysa eşleştirme yanlış girilmiştir).
    /// </summary>
    [HttpPut("kitapcik-eslestirme")]
    [Islem(IslemKategorisi.Sinav, "Kitapçık soru eşleştirmesi kaydedildi", IslemHedefi.Sinav)]
    public async Task<ActionResult<KitapcikEslestirmeBilgisi>> KitapcikKaydet(int id, KitapcikEslestirmeKaydi istek)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        if (sinav.KitapcikSayisi < 2) return BadRequest(new { mesaj = "Bu sınavda tek kitapçık var; eşleştirme gerekmez." });

        var anahtar = await db.KitapcikSorulari.Where(k => k.SinavId == id).ToListAsync();
        var aAnahtari = anahtar.Where(k => k.Kitapcik == 'A').ToDictionary(k => k.SoruNo, k => k.DogruCevap);
        if (KitapcikEslestirmesiniDogrula(sinav.TestSoruSayisi, sinav.KitapcikSayisi, aAnahtari,
                anahtar.Where(k => k.Kitapcik != 'A').ToDictionary(k => (k.Kitapcik, k.SoruNo), k => k.DogruCevap), istek.Kitapciklar,
                (await db.SinavSorulari.Where(q => q.SinavId == id && q.Iptal).Select(q => q.SoruNo).ToListAsync()).ToHashSet()) is { } hata)
            return BadRequest(new { mesaj = hata });

        var sikli = 0;
        foreach (var kit in istek.Kitapciklar)
            for (var i = 0; i < sinav.TestSoruSayisi; i++)
            {
                var k = anahtar.Single(x => x.Kitapcik == kit.Kitapcik && x.SoruNo == i + 1);
                k.AnaSoruNo = kit.AnaSoruNolari[i];
                k.SikEslemesi = SikEslemesiNormal(kit.SikEslemeleri?.ElementAtOrDefault(i));
                if (k.SikEslemesi is not null) sikli++;
            }
        if (sikli > 0) HttpContext.IslemAyrintisi($"{sikli} soruda şık sırası eşlendi");

        sinav.KitapcikEslestirmeKaydedildi = true;
        await db.SaveChangesAsync();

        // Soru bazlı cevaplar A numarasına göre yeniden yazılır (analizler bu sırayı kullanır)
        if (sinav.TamamlananAdim >= 3)
        {
            await SinavPuanlama.YenidenHesaplaAsync(db, sinav);
            await db.SaveChangesAsync();
        }
        return await KitapcikGetir(id);
    }

    public static string? KitapcikEslestirmesiniDogrula(
        int n, int kitapcikSayisi, IReadOnlyDictionary<int, string> aAnahtari,
        IReadOnlyDictionary<(char, int), string> digerAnahtar, List<KitapcikSiralamasi>? kitapciklar,
        IReadOnlySet<int>? iptaller = null)
    {
        var beklenen = Enumerable.Range(1, kitapcikSayisi - 1).Select(i => (char)('A' + i)).ToList();
        if (kitapciklar is null || !kitapciklar.Select(k => k.Kitapcik).Order().SequenceEqual(beklenen))
            return $"{string.Join(", ", beklenen)} kitapçıklarının her biri için eşleştirme gönderilmelidir.";

        foreach (var kit in kitapciklar.OrderBy(k => k.Kitapcik))
        {
            if (kit.AnaSoruNolari is null || kit.AnaSoruNolari.Count != n || kit.AnaSoruNolari.Any(x => x is null))
                return $"{kit.Kitapcik} kitapçığının tüm soruları için A kitapçığındaki karşılığı seçilmelidir.";
            var tekrar = kit.AnaSoruNolari.GroupBy(x => x!.Value).FirstOrDefault(g => g.Count() > 1);
            if (tekrar is not null)
                return $"A kitapçığının {tekrar.Key}. sorusu {kit.Kitapcik} kitapçığında birden fazla soruyla eşleştirilmiş.";
            if (kit.AnaSoruNolari.Any(x => x < 1 || x > n)) return "Geçersiz soru numarası.";

            if (kit.SikEslemeleri is { } se)
            {
                if (se.Count != n) return $"{kit.Kitapcik} kitapçığının şık eşlemesi {n} soru için gönderilmelidir.";
                for (var i = 0; i < n; i++)
                    if (se[i] is { Length: > 0 } e && SikEslemesiNormal(e) is null && e.ToUpperInvariant() != Siklar)
                        return $"{kit.Kitapcik}{i + 1}: şık eşlemesi A, B, C, D, E harflerinin her birini bir kez içermelidir (ör. CABDE).";
            }
            // Eşlenen soruların doğru cevapları, şık eşlemesiyle A kitapçığı şıklarına çevrildiğinde A'nınkiyle aynı olmalı
            string AyaCevrilmis(int no)
            {
                var k = new KitapcikSorusu { SikEslemesi = SikEslemesiNormal(kit.SikEslemeleri?.ElementAtOrDefault(no - 1)) };
                return new string(digerAnahtar.GetValueOrDefault((kit.Kitapcik, no), "").Select(k.AyaCevir).Order().ToArray());
            }
            var uyusmayan = Enumerable.Range(1, n)
                // İptal edilen soruda herkes tam puan alır; cevabı boş bırakılabildiği için karşılaştırılmaz
                .Where(no => iptaller?.Contains(kit.AnaSoruNolari[no - 1]!.Value) != true)
                .Where(no => AyaCevrilmis(no) != new string(aAnahtari.GetValueOrDefault(kit.AnaSoruNolari[no - 1]!.Value, "").Order().ToArray()))
                .Take(3)
                .Select(no => $"{kit.Kitapcik}{no} ({digerAnahtar.GetValueOrDefault((kit.Kitapcik, no))}" +
                              (AyaCevrilmis(no) != digerAnahtar.GetValueOrDefault((kit.Kitapcik, no)) ? $" → A'da {AyaCevrilmis(no)}" : "") +
                              $") ↔ A{kit.AnaSoruNolari[no - 1]} ({aAnahtari.GetValueOrDefault(kit.AnaSoruNolari[no - 1]!.Value)})")
                .ToList();
            if (uyusmayan.Count > 0)
                return $"Eşleştirilen soruların doğru cevapları uyuşmuyor: {string.Join(", ", uyusmayan)}. " +
                       "Aynı sorunun iki kitapçıktaki doğru cevabı aynı olmalıdır; kitapçıkta şıklar karıştırıldıysa o soru için şık eşlemesini girin.";
        }
        return null;
    }

    private const string Siklar = "ABCDE";

    /// <summary>Geçerli şık eşlemesi (A-E'nin permütasyonu) büyük harfle; boş, geçersiz veya sıra değişmemişse (ABCDE) null.</summary>
    public static string? SikEslemesiNormal(string? e)
    {
        var u = e?.Trim().ToUpperInvariant();
        return u is { Length: 5 } && u.Order().SequenceEqual(Siklar) && u != Siklar ? u : null;
    }

    // ------------------------------------------------------------------ Öğrenme çıktıları

    [HttpGet("ogrenme-ciktilari")]
    public async Task<ActionResult<CiktiDurumu>> CiktiGetir(int id)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        return await Durum(sinav);
    }

    [HttpPost("ogrenme-ciktilari")]
    [Islem(IslemKategorisi.Ders, "Öğrenme çıktısı eklendi", IslemHedefi.Sinav)]
    public async Task<ActionResult<CiktiDurumu>> CiktiEkle(int id, YeniCikti istek)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        var aciklama = (istek.Aciklama ?? "").Trim();
        if (aciklama.Length is < 5 or > 500) return BadRequest(new { mesaj = "Öğrenme çıktısı açıklaması 5-500 karakter olmalıdır." });

        var mevcut = await db.OgrenmeCiktilari.Where(c => c.DersId == sinav.DersId).ToListAsync();
        if (mevcut.Any(c => string.Equals(c.Aciklama, aciklama, StringComparison.OrdinalIgnoreCase)))
            return Conflict(new { mesaj = "Bu öğrenme çıktısı zaten ekli." });

        db.OgrenmeCiktilari.Add(new OgrenmeCiktisi { DersId = sinav.DersId, Aciklama = aciklama, SiraNo = mevcut.Count == 0 ? 1 : mevcut.Max(c => c.SiraNo) + 1 });
        await db.SaveChangesAsync();
        return await Durum(sinav);
    }

    /// <summary>Çıktı dersin tüm sınavlarında ortaktır; başka bir sınavda sorulara bağlıysa silinemez.</summary>
    [HttpDelete("ogrenme-ciktilari/{ciktiId:int}")]
    [Islem(IslemKategorisi.Ders, "Öğrenme çıktısı silindi", IslemHedefi.Sinav)]
    public async Task<ActionResult<CiktiDurumu>> CiktiSil(int id, int ciktiId)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        var cikti = await db.OgrenmeCiktilari.FirstOrDefaultAsync(c => c.Id == ciktiId && c.DersId == sinav.DersId);
        if (cikti is null) return NotFound(new { mesaj = "Öğrenme çıktısı bulunamadı." });
        if (await db.SoruOgrenmeCiktilari.AnyAsync(s => s.OgrenmeCiktisiId == ciktiId && s.SinavId != id))
            return Conflict(new { mesaj = "Bu çıktı dersin başka bir sınavında kullanılıyor; silinemez." });

        db.SoruOgrenmeCiktilari.RemoveRange(await db.SoruOgrenmeCiktilari.Where(s => s.OgrenmeCiktisiId == ciktiId).ToListAsync());
        db.OgrenmeCiktilari.Remove(cikti);
        await db.SaveChangesAsync();
        return await Durum(sinav);
    }

    /// <summary>"Öğrenme Çıktılarını Getir": aynı ders kodunun en son tanımlı döneminden çıktıları kopyalar.</summary>
    [HttpPost("ogrenme-ciktilari/getir")]
    [Islem(IslemKategorisi.Ders, "Öğrenme çıktıları önceki dönemden kopyalandı", IslemHedefi.Sinav)]
    public async Task<ActionResult<CiktiDurumu>> CiktiGetirKopyala(int id)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });

        var (kaynak, _) = await GetirilecekCiktilar(sinav.DersId);
        if (kaynak.Count == 0) return BadRequest(new { mesaj = "Bu ders kodu için daha önceki dönemlerde tanımlı öğrenme çıktısı bulunamadı." });

        var mevcut = await db.OgrenmeCiktilari.Where(c => c.DersId == sinav.DersId).ToListAsync();
        var sira = mevcut.Count == 0 ? 0 : mevcut.Max(c => c.SiraNo);
        foreach (var c in kaynak.Where(k => mevcut.All(m => !string.Equals(m.Aciklama, k.Aciklama, StringComparison.OrdinalIgnoreCase))))
            db.OgrenmeCiktilari.Add(new OgrenmeCiktisi { DersId = sinav.DersId, Aciklama = c.Aciklama, SiraNo = ++sira });
        await db.SaveChangesAsync();
        return await Durum(sinav);
    }

    /// <summary>
    /// Çıktı - soru matrisini kaydeder. Tamamla=true ise sınav tamamlanır ("Kaydet ve Analizi Gör"):
    /// en az bir çıktı en az bir soruyla ilişkilendirilmiş ve kitapçık eşleştirmesi kaydedilmiş olmalıdır.
    /// </summary>
    [HttpPut("ogrenme-ciktilari/eslestirme")]
    [Islem(IslemKategorisi.Sinav, "Soru–öğrenme çıktısı eşleştirmesi kaydedildi", IslemHedefi.Sinav)]
    public async Task<ActionResult<CiktiDurumu>> CiktiEslestir(int id, CiktiEslestirmeKaydi istek)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        if (sinav.TamamlananAdim < 4) return BadRequest(new { mesaj = "Önce not düzenleme adımını tamamlayın." });
        if (sinav.KitapcikSayisi > 1 && !sinav.KitapcikEslestirmeKaydedildi)
            return BadRequest(new { mesaj = "Kazanım girişi için önce 2. adımdaki (Cevap Anahtarı) kitapçık eşleştirmesini tamamlayıp kaydedin." });

        var ciktilar = await db.OgrenmeCiktilari.Where(c => c.DersId == sinav.DersId).OrderBy(c => c.SiraNo).ToListAsync();
        var iliskiler = istek.Iliskiler ?? EskiBicimden(istek.Eslestirmeler ?? [], ciktilar);
        if (iliskiler.Any(e => ciktilar.All(c => c.Id != e.CiktiId))) return BadRequest(new { mesaj = "Geçersiz öğrenme çıktısı." });
        if (iliskiler.Any(e => e.SoruNo < 1 || e.SoruNo > sinav.SoruSayisi)) return BadRequest(new { mesaj = "Geçersiz soru numarası." });
        if (IliskileriDogrula(iliskiler) is { } hata) return BadRequest(new { mesaj = hata });

        db.SoruOgrenmeCiktilari.RemoveRange(await db.SoruOgrenmeCiktilari.Where(s => s.SinavId == id).ToListAsync());
        foreach (var e in iliskiler)
            db.SoruOgrenmeCiktilari.Add(new SoruOgrenmeCiktisi
            {
                SinavId = id, OgrenmeCiktisiId = e.CiktiId, SoruNo = e.SoruNo,
                Duzey = e.Duzey == CiktiOnerici.Birincil ? CiktiDuzeyi.Birincil : CiktiDuzeyi.Ikincil,
                Pay = Math.Round(e.Pay, 2),
                Gerekce = string.IsNullOrWhiteSpace(e.Gerekce) ? null : e.Gerekce.Trim()[..Math.Min(e.Gerekce.Trim().Length, 500)],
                YzOnerisi = e.YzOnerisi,
            });
        var cokluSoru = iliskiler.GroupBy(e => e.SoruNo).Count(g => g.Count() > 1);
        HttpContext.IslemAyrintisi($"{iliskiler.Select(e => e.SoruNo).Distinct().Count()} soru, {iliskiler.Count} ilişki" +
                                   (cokluSoru > 0 ? $"; {cokluSoru} soru birden fazla çıktıyı ölçüyor (puan payları tanımlı)" : "") +
                                   (istek.YzOneriCagriId is { } cagri ? $"; {iliskiler.Count(e => e.YzOnerisi)} ilişki yapay zekâ önerisinden (çağrı #{cagri})" : ""));

        if (istek.Tamamla)
        {
            if (iliskiler.Count == 0)
                return BadRequest(new { mesaj = "Analiz için en az bir öğrenme çıktısı ekleyip sorularla ilişkilendirmelisiniz." });
            sinav.TamamlananAdim = 5;
            sinav.Durum = SinavDurumu.Tamamlandi;
        }
        sinav.GuncellemeTarihi = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return await Durum(sinav);
    }

    /// <summary>
    /// Yapay zekâ ile soru–çıktı önerisi. Onaylanmış soru metinleri (cevap anahtarı soru dosyasından aktarıldıysa) kullanılır. Metni
    /// kaydedilmemiş sorular (elle girilen anahtar, açık uçlu ve karma sınavın klasik soruları) yüklenmiş soru dosyasından okunur:
    /// Word metni kimliksizleştirilip soru soru ayrılır, ayrılamayanlar için metnin tamamı verilir; PDF, kişisel veri içermediği
    /// onaylanırsa olduğu gibi eklenir. Öneri kaydedilmez: öğretim elemanı kabul eder, düzenler veya siler.
    /// </summary>
    [HttpPost("ogrenme-ciktilari/oneri")]
    [Islem(IslemKategorisi.Sinav, "Soru–çıktı eşleştirmesi yapay zekâ ile önerildi", IslemHedefi.Sinav)]
    public async Task<ActionResult<CiktiOnerisi>> Oner(int id, CiktiOneriIstegi istek, CancellationToken iptal)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        var ciktilar = await db.OgrenmeCiktilari.AsNoTracking().Where(c => c.DersId == sinav.DersId).OrderBy(c => c.SiraNo)
            .Select(c => new OneriCiktisi(c.Id, c.SiraNo, c.Aciklama)).ToListAsync(iptal);
        if (ciktilar.Count == 0) return BadRequest(new { mesaj = "Önce dersin öğrenme çıktılarını ekleyin." });

        var puanlar = await db.SinavSorulari.AsNoTracking().Where(q => q.SinavId == id).ToDictionaryAsync(q => q.SoruNo, q => q.Puan, iptal);
        bool Secili(int no) => istek.Sorular is not { Count: > 0 } secili || secili.Contains(no);
        var sorular = (await db.SoruMetinleri.AsNoTracking().Where(m => m.SinavId == id).OrderBy(m => m.SoruNo).ToListAsync(iptal))
            .Where(m => Secili(m.SoruNo))
            .Select(m => new OneriSorusu(m.SoruNo, puanlar.GetValueOrDefault(m.SoruNo), m.Metin, SecenekMetni(m.SeceneklerJson)))
            .ToList();

        // Metni kaydedilmemiş sorular soru dosyasından okunur
        var eksikNolar = puanlar.Keys.Where(Secili).Except(sorular.Select(s => s.SoruNo)).Order().ToList();
        var dosya = eksikNolar.Count > 0 ? await db.SoruDosyalari.AsNoTracking().FirstOrDefaultAsync(d => d.SinavId == id && d.Kitapcik == 'A', iptal) : null;
        var kimlik = await KimlikHazirlayici.SinavIcinAsync(db, sinav, iptal);
        List<YzEki>? ekler = null;
        string? dosyaBolumu = null;
        var dosyaUyarilari = new List<string>();
        if (dosya is not null)
        {
            if (dosya.MimeTuru == "application/pdf")
            {
                if (!istek.KisiselVeriYokOnayi)
                    return BadRequest(new { mesaj = $"{eksikNolar.Count} sorunun metni kayıtlı değil; öneri için PDF soru dosyası ({dosya.DosyaAdi}) olduğu gibi gönderilecek. " +
                                                    "Dosyanın öğrenci kişisel verisi içermediğini onaylayın.", onayGerekli = true });
                ekler = [new YzEki(dosya.DosyaAdi, dosya.MimeTuru, dosya.Icerik)];
                sorular.AddRange(eksikNolar.Select(no => new OneriSorusu(no, puanlar[no], "(metin ekteki soru dosyasında; soru numarasına göre bulun)", null)));
                dosyaUyarilari.Add($"{eksikNolar.Count} sorunun metni soru dosyasından (PDF) okundu.");
                if ((await yz.AyarAsync()).Saglayici == YzSaglayiciTuru.Deneme)
                    dosyaUyarilari.Add("Deneme sağlayıcısı PDF okuyamaz; bu sorular için öneri yapılamaz (Gemini/Claude seçin veya Word dosyası yükleyin).");
            }
            else
            {
                var (metin, _, _) = AnahtarAyristirici.WordMetniAyrintili(dosya.Icerik);
                var (ayrilan, _) = AnahtarAyristirici.Dogrula(AnahtarAyristirici.KuralTabanli(metin));
                var bulunan = ayrilan.Where(a => eksikNolar.Contains(a.SoruNo) && a.Metin.Length > 0).ToList();
                sorular.AddRange(bulunan.Select(a => new OneriSorusu(a.SoruNo, puanlar[a.SoruNo], a.Metin,
                    a.Secenekler.Count == 0 ? null : string.Join(" ", a.Secenekler.Select(c => $"{c.Harf}) {c.Metin}")))));
                var kalan = eksikNolar.Except(bulunan.Select(b => b.SoruNo)).ToList();
                if (kalan.Count > 0)
                {
                    // Soru soru ayrılamayan sorular için metnin tamamı verilir (kimliksizleştirilerek gönderilir)
                    sorular.AddRange(kalan.Select(no => new OneriSorusu(no, puanlar[no], "(metin aşağıdaki soru dosyası metninde; soru numarasına göre bulun)", null)));
                    dosyaBolumu = $"\n\nSoru dosyasının metni ({dosya.DosyaAdi}):\n---\n{(metin.Length > 30000 ? metin[..30000] : metin)}";
                }
                dosyaUyarilari.Add($"{eksikNolar.Count} sorunun metni soru dosyasından (Word) okundu.");
            }
        }
        sorular = sorular.OrderBy(s => s.SoruNo).ToList();
        if (sorular.Count == 0)
            return BadRequest(new { mesaj = "Soru metinleri yok. Öneri için soru dosyasını (PDF veya Word) yükleyin ya da eşleştirmeyi elle yapın." });

        var ders = await db.Dersler.AsNoTracking().FirstAsync(d => d.Id == sinav.DersId, iptal);
        var mesaj = CiktiOnerici.Mesaj($"Ders: {ders.Kod} {ders.Ad}. Sınav: {SinavAnahtari.Ad(sinav)}.", ciktilar, sorular) + dosyaBolumu;
        YzSonucu sonuc;
        try
        {
            sonuc = await yz.CalistirAsync("Soru–çıktı eşleştirme", CiktiOnerici.Talimat, mesaj, kimlik, CiktiOnerici.Sema(),
                ders.Id, sinav.Id, iptal, ekler, denemeYaniti: CiktiOnerici.KuralTabanli(ciktilar, sorular));
        }
        catch (YzHatasi e)
        {
            return BadRequest(new { mesaj = e.Message });
        }
        var (oneriler, uyarilar) = CiktiOnerici.Dogrula(sonuc.Metin, ciktilar, sorular.Select(s => s.SoruNo).ToList());
        uyarilar.InsertRange(0, dosyaUyarilari);
        var metinsiz = Enumerable.Range(1, sinav.SoruSayisi).Except(sorular.Select(s => s.SoruNo)).Count();
        if (metinsiz > 0 && istek.Sorular is not { Count: > 0 })
            uyarilar.Add($"{metinsiz} sorunun metni olmadığı için öneriye girmedi" + (dosya is null ? "; soru dosyası yüklerseniz bu sorular da önerilir." : "."));
        HttpContext.IslemAyrintisi($"{oneriler.Count} soru için {oneriler.Sum(o => o.Iliskiler.Count)} ilişki önerildi; model {sonuc.Model}, çağrı #{sonuc.CagriId}");
        return new CiktiOnerisi(oneriler, uyarilar, sonuc.Model, sonuc.CagriId);
    }

    /// <summary>Her ilişkili soruda tam bir birincil çıktı ve toplamı 100 olan pozitif paylar; bir soru en fazla 3 çıktıyla ilişkili.</summary>
    public static string? IliskileriDogrula(List<SoruCiktiIliskisi> iliskiler)
    {
        if (iliskiler.Any(e => e.Duzey is not (CiktiOnerici.Birincil or CiktiOnerici.Ikincil))) return "İlişki düzeyi Birincil veya Ikincil olmalıdır.";
        foreach (var g in iliskiler.GroupBy(e => e.SoruNo).OrderBy(g => g.Key))
        {
            if (g.GroupBy(e => e.CiktiId).Any(x => x.Count() > 1)) return $"S{g.Key}: aynı çıktı birden fazla kez eklenmiş.";
            if (g.Count() > CiktiOnerici.EnFazlaCikti) return $"S{g.Key}: bir soru en fazla {CiktiOnerici.EnFazlaCikti} çıktıyla ilişkilendirilebilir.";
            if (g.Count(e => e.Duzey == CiktiOnerici.Birincil) != 1) return $"S{g.Key}: her sorunun tam bir birincil çıktısı olmalıdır.";
            if (g.Any(e => e.Pay <= 0)) return $"S{g.Key}: puan payları sıfırdan büyük olmalıdır.";
            if (Math.Abs(g.Sum(e => e.Pay) - 100) > 0.05m) return $"S{g.Key}: puan paylarının toplamı %100 olmalıdır (şu an %{g.Sum(e => e.Pay):0.##}).";
        }
        return null;
    }

    /// <summary>Eski biçim (çıktı → sorular): paylar eşit bölünür, en küçük sıra numaralı çıktı birincil olur.</summary>
    private static List<SoruCiktiIliskisi> EskiBicimden(List<CiktiSorulari> eslestirmeler, List<OgrenmeCiktisi> ciktilar)
    {
        var sira = ciktilar.ToDictionary(c => c.Id, c => c.SiraNo);
        return eslestirmeler.SelectMany(e => (e.Sorular ?? []).Distinct().Select(no => (no, e.CiktiId)))
            .GroupBy(x => x.no)
            .SelectMany(g =>
            {
                var liste = g.Select(x => x.CiktiId).Distinct().OrderBy(c => sira.GetValueOrDefault(c, int.MaxValue)).ToList();
                var paylar = CiktiOnerici.PaylariDuzelt(liste.Select(_ => 1m).ToList(), out _);
                return liste.Select((c, k) => new SoruCiktiIliskisi(g.Key, c, k == 0 ? CiktiOnerici.Birincil : CiktiOnerici.Ikincil, paylar[k]));
            }).ToList();
    }

    private static string? SecenekMetni(string? json)
    {
        if (json is null) return null;
        try
        {
            var liste = System.Text.Json.JsonSerializer.Deserialize<List<SecenekOnerisi>>(json, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
            return liste is { Count: > 0 } ? string.Join(" ", liste.Select(x => $"{x.Harf}) {x.Metin}")) : null;
        }
        catch (System.Text.Json.JsonException) { return null; }
    }

    private async Task<(List<OgrenmeCiktisi> Ciktilar, string? Donem)> GetirilecekCiktilar(int dersId)
    {
        var ders = await db.Dersler.FindAsync(dersId);
        var kaynakDers = await db.Dersler
            .Where(d => d.Kod == ders!.Kod && d.Id != dersId && d.OgrenmeCiktilari.Any())
            .OrderByDescending(d => d.AkademikYil).ThenByDescending(d => d.Donem)
            .Include(d => d.OgrenmeCiktilari)
            .FirstOrDefaultAsync();
        return kaynakDers is null
            ? ([], null)
            : (kaynakDers.OgrenmeCiktilari.OrderBy(c => c.SiraNo).ToList(), $"{kaynakDers.AkademikYil} {(kaynakDers.Donem == Donem.Guz ? "Güz" : "Bahar")}");
    }

    private async Task<CiktiDurumu> Durum(Sinav sinav)
    {
        var ciktilar = await db.OgrenmeCiktilari.Where(c => c.DersId == sinav.DersId).OrderBy(c => c.SiraNo).ToListAsync();
        var eslesme = await db.SoruOgrenmeCiktilari.Where(s => s.SinavId == sinav.Id).ToListAsync();
        var (kaynak, donem) = await GetirilecekCiktilar(sinav.DersId);
        var getirilebilir = kaynak.Count(k => ciktilar.All(c => !string.Equals(c.Aciklama, k.Aciklama, StringComparison.OrdinalIgnoreCase)));

        var metinli = await db.SoruMetinleri.CountAsync(m => m.SinavId == sinav.Id);
        return new CiktiDurumu(sinav.SoruSayisi, sinav.KitapcikSayisi > 1, sinav.KitapcikEslestirmeKaydedildi,
            ciktilar.Select(c => new CiktiBilgisi(c.Id, c.SiraNo, c.Aciklama,
                eslesme.Where(e => e.OgrenmeCiktisiId == c.Id).Select(e => e.SoruNo).Order().ToList())).ToList(),
            getirilebilir, donem,
            eslesme.OrderBy(e => e.SoruNo).ThenBy(e => e.Duzey)
                .Select(e => new SoruCiktiIliskisi(e.SoruNo, e.OgrenmeCiktisiId, e.Duzey == CiktiDuzeyi.Birincil ? CiktiOnerici.Birincil : CiktiOnerici.Ikincil, e.Pay, e.Gerekce, e.YzOnerisi))
                .ToList(),
            metinli);
    }
}
