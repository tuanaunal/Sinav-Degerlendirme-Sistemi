using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Domain;
using Sds.Api.Dosyalar;

namespace Sds.Api.Controllers.Yonetim;

public record BolumBilgisi(int Id, int FakulteId, string Ad, int DersSayisi, int KullaniciSayisi);
public record FakulteBilgisi(int Id, string Ad, List<BolumBilgisi> Bolumler);
public record FakulteKaydi(string Ad);
public record BolumKaydi(int FakulteId, string Ad);

public record DonemBilgisi(int Id, string AkademikYil, string Donem, string Ad, bool Guncel, int DersSayisi,
    string Durum = "Acik", DateTime? DurumTarihi = null, string? DurumuDegistiren = null, int TamamlanmamisSinav = 0);
public record DonemDurumKaydi(DonemDurumu Durum);
public record DonemKaydi(string AkademikYil, Donem Donem);
public record ProgramCiktisiKaydi(int? Id, string Aciklama);

/// <summary>
/// Kurum tanımları: fakülteler, bölümler ve akademik dönemler. Listeleri tüm kullanıcılar görür (ders ve kullanıcı
/// formlarında seçilir). Fakülte tanımı bilgi işleme aittir; bölümleri (kendi fakültesinde) ve akademik dönemleri Dekanlık
/// Yönetimi de yönetir (<see cref="Yetki.DekanlikYonetimi"/>). Kullanımdaki kayıt silinemez.
/// </summary>
[ApiController]
[Route("api/tanimlar")]
[Authorize]
public class TanimlarController(SdsDbContext db) : ControllerBase
{
    // ---- Fakülteler ve bölümler ----

    [HttpGet("fakulteler")]
    public async Task<List<FakulteBilgisi>> Fakulteler()
    {
        var fakulteler = await db.Fakulteler.AsNoTracking().Include(f => f.Bolumler).OrderBy(f => f.Ad).ToListAsync();
        var dersSayilari = await db.Dersler.GroupBy(d => d.BolumId).Select(g => new { g.Key, Sayi = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Sayi);
        var kullaniciSayilari = await db.Kullanicilar.Where(k => k.BolumId != null)
            .GroupBy(k => k.BolumId!.Value).Select(g => new { g.Key, Sayi = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Sayi);

        return fakulteler.Select(f => new FakulteBilgisi(f.Id, f.Ad,
            f.Bolumler.OrderBy(b => b.Ad).Select(b => new BolumBilgisi(b.Id, f.Id, b.Ad,
                dersSayilari.GetValueOrDefault(b.Id), kullaniciSayilari.GetValueOrDefault(b.Id))).ToList())).ToList();
    }

    [HttpPost("fakulteler")]
    [Authorize(Policy = Yetki.Yonetici)]
    [Islem(IslemKategorisi.Kurum, "Fakülte eklendi")]
    public async Task<IActionResult> FakulteEkle(FakulteKaydi istek)
    {
        if (await FakulteAdiHatasi(istek.Ad, null) is { } hata) return BadRequest(new { mesaj = hata });
        var f = new Fakulte { Ad = Metin.Duzelt(istek.Ad) };
        db.Fakulteler.Add(f);
        await db.SaveChangesAsync();
        HttpContext.IslemHedefAdi(f.Ad);
        return Ok(new { id = f.Id, mesaj = $"{f.Ad} eklendi." });
    }

    [HttpPut("fakulteler/{id:int}")]
    [Authorize(Policy = Yetki.Yonetici)]
    [Islem(IslemKategorisi.Kurum, "Fakülte adı değiştirildi")]
    public async Task<IActionResult> FakulteGuncelle(int id, FakulteKaydi istek)
    {
        var f = await db.Fakulteler.FindAsync(id);
        if (f is null) return NotFound(new { mesaj = "Fakülte bulunamadı." });
        if (await FakulteAdiHatasi(istek.Ad, id) is { } hata) return BadRequest(new { mesaj = hata });
        HttpContext.IslemAyrintisi($"{f.Ad} → {Metin.Duzelt(istek.Ad)}");
        HttpContext.IslemDegisimi(f.Ad, Metin.Duzelt(istek.Ad));
        f.Ad = Metin.Duzelt(istek.Ad);
        await db.SaveChangesAsync();
        HttpContext.IslemHedefAdi(f.Ad);
        return Ok(new { mesaj = "Fakülte adı güncellendi." });
    }

    [HttpDelete("fakulteler/{id:int}")]
    [Authorize(Policy = Yetki.Yonetici)]
    [Islem(IslemKategorisi.Kurum, "Fakülte silindi")]
    public async Task<IActionResult> FakulteSil(int id)
    {
        var f = await db.Fakulteler.FindAsync(id);
        if (f is null) return NotFound(new { mesaj = "Fakülte bulunamadı." });
        if (await db.Bolumler.AnyAsync(b => b.FakulteId == id))
            return BadRequest(new { mesaj = "Bölümü olan fakülte silinemez. Önce bölümlerini silin veya başka fakülteye taşıyın." });
        if (await db.Kullanicilar.AnyAsync(k => k.FakulteId == id))
            return BadRequest(new { mesaj = "Bu fakülteye bağlı dekanlık hesabı var; fakülte silinemez." });
        db.Fakulteler.Remove(f);
        await db.SaveChangesAsync();
        HttpContext.IslemHedefAdi(f.Ad);
        return Ok(new { mesaj = $"{f.Ad} silindi." });
    }

    [HttpPost("bolumler")]
    [Authorize(Policy = Yetki.DekanlikYonetimi)]
    [Islem(IslemKategorisi.Kurum, "Bölüm eklendi")]
    public async Task<IActionResult> BolumEkle(BolumKaydi istek)
    {
        var kapsam = await YonetimKapsami.AlAsync(db, User);
        if (istek.FakulteId != kapsam.FakulteId) return StatusCode(403, new { mesaj = YonetimKapsami.FakulteDisiHatasi });
        if (await BolumHatasi(istek, null) is { } hata) return BadRequest(new { mesaj = hata });
        var b = new Bolum { FakulteId = istek.FakulteId, Ad = Metin.Duzelt(istek.Ad) };
        db.Bolumler.Add(b);
        await db.SaveChangesAsync();
        HttpContext.IslemHedefAdi(b.Ad);
        return Ok(new { id = b.Id, mesaj = $"{b.Ad} bölümü eklendi." });
    }

    /// <summary>Bölümün adını değiştirir. Bölüm başka fakülteye taşınamaz (hiçbir dekanlık başka fakültenin bölümüne karışamaz).</summary>
    [HttpPut("bolumler/{id:int}")]
    [Authorize(Policy = Yetki.DekanlikYonetimi)]
    [Islem(IslemKategorisi.Kurum, "Bölüm güncellendi")]
    public async Task<IActionResult> BolumGuncelle(int id, BolumKaydi istek)
    {
        var b = await db.Bolumler.FindAsync(id);
        if (b is null) return NotFound(new { mesaj = "Bölüm bulunamadı." });
        var kapsam = await YonetimKapsami.AlAsync(db, User);
        if (b.FakulteId != kapsam.FakulteId) return StatusCode(403, new { mesaj = YonetimKapsami.FakulteDisiHatasi });
        if (istek.FakulteId != b.FakulteId) return StatusCode(403, new { mesaj = "Bölüm başka fakülteye taşınamaz." });
        if (await BolumHatasi(istek, id) is { } hata) return BadRequest(new { mesaj = hata });
        HttpContext.IslemAyrintisi($"{b.Ad} → {Metin.Duzelt(istek.Ad)}");
        HttpContext.IslemDegisimi(b.Ad, Metin.Duzelt(istek.Ad));
        b.Ad = Metin.Duzelt(istek.Ad);
        await db.SaveChangesAsync();
        HttpContext.IslemHedefAdi(b.Ad);
        return Ok(new { mesaj = "Bölüm güncellendi." });
    }

    [HttpDelete("bolumler/{id:int}")]
    [Authorize(Policy = Yetki.DekanlikYonetimi)]
    [Islem(IslemKategorisi.Kurum, "Bölüm silindi")]
    public async Task<IActionResult> BolumSil(int id)
    {
        var b = await db.Bolumler.FindAsync(id);
        if (b is null) return NotFound(new { mesaj = "Bölüm bulunamadı." });
        if (b.FakulteId != (await YonetimKapsami.AlAsync(db, User)).FakulteId) return StatusCode(403, new { mesaj = YonetimKapsami.FakulteDisiHatasi });
        var ders = await db.Dersler.CountAsync(d => d.BolumId == id);
        var kullanici = await db.Kullanicilar.CountAsync(k => k.BolumId == id);
        if (ders + kullanici > 0)
            return BadRequest(new { mesaj = $"Bu bölüme bağlı {ders} ders ve {kullanici} kullanıcı var; bölüm silinemez." });
        db.Bolumler.Remove(b);
        await db.SaveChangesAsync();
        HttpContext.IslemHedefAdi(b.Ad);
        return Ok(new { mesaj = $"{b.Ad} bölümü silindi." });
    }

    private async Task<string?> FakulteAdiHatasi(string? ad, int? id)
    {
        var temiz = Metin.Duzelt(ad);
        if (temiz.Length is < 3 or > 150) return "Fakülte adı 3-150 karakter olmalıdır.";
        var anahtar = temiz.ToLower();
        return await db.Fakulteler.AnyAsync(f => f.Id != id && f.Ad.ToLower() == anahtar) ? $"\"{temiz}\" zaten tanımlı." : null;
    }

    private async Task<string?> BolumHatasi(BolumKaydi istek, int? id)
    {
        var temiz = Metin.Duzelt(istek.Ad);
        if (temiz.Length is < 3 or > 150) return "Bölüm adı 3-150 karakter olmalıdır.";
        if (!await db.Fakulteler.AnyAsync(f => f.Id == istek.FakulteId)) return "Fakülte bulunamadı.";
        var anahtar = temiz.ToLower();
        return await db.Bolumler.AnyAsync(b => b.Id != id && b.FakulteId == istek.FakulteId && b.Ad.ToLower() == anahtar)
            ? $"Bu fakültede \"{temiz}\" bölümü zaten var." : null;
    }

    // ---- Program çıktıları (Bologna) ----

    /// <summary>Bölümün program çıktıları; ders Bologna ekranındaki katkı matrisinin sütunlarıdır.</summary>
    [HttpGet("bolumler/{id:int}/program-ciktilari")]
    public async Task<ActionResult<List<ProgramCiktisiBilgisi>>> ProgramCiktilari(int id)
    {
        if (!await db.Bolumler.AnyAsync(b => b.Id == id)) return NotFound(new { mesaj = "Bölüm bulunamadı." });
        return await db.ProgramCiktilari.AsNoTracking().Where(p => p.BolumId == id).OrderBy(p => p.SiraNo)
            .Select(p => new ProgramCiktisiBilgisi(p.Id, p.SiraNo, p.Aciklama)).ToListAsync();
    }

    /// <summary>
    /// Program çıktılarını ekrandaki sırayla kaydeder (liste tamamen değiştirilir). Yalnızca o bölümün başkanı
    /// düzenler; dekanlık okur. Listeden çıkarılan çıktının derslerdeki katkı ilişkileri de silinir.
    /// </summary>
    [HttpPut("bolumler/{id:int}/program-ciktilari")]
    [Islem(IslemKategorisi.Kurum, "Program çıktıları güncellendi")]
    public async Task<ActionResult<List<ProgramCiktisiBilgisi>>> ProgramCiktilariKaydet(int id, List<ProgramCiktisiKaydi> istek)
    {
        var bolum = await db.Bolumler.FindAsync(id);
        if (bolum is null) return NotFound(new { mesaj = "Bölüm bulunamadı." });
        var baskan = User.IsInRole(nameof(KullaniciRolu.BolumBaskani))
                     && await db.Kullanicilar.AnyAsync(k => k.Id == User.KullaniciId() && k.Rol == KullaniciRolu.BolumBaskani && k.BolumId == id);
        if (!baskan) return StatusCode(403, new { mesaj = "Program çıktılarını yalnızca bölümün başkanı düzenleyebilir." });

        istek ??= [];
        if (istek.Count > 30) return BadRequest(new { mesaj = "En fazla 30 program çıktısı girilebilir." });
        for (var i = 0; i < istek.Count; i++)
            if (Metin.Duzelt(istek[i].Aciklama).Length is < 5 or > 500) return BadRequest(new { mesaj = $"PÇ{i + 1}: açıklama 5-500 karakter olmalıdır." });

        var mevcut = await db.ProgramCiktilari.Where(p => p.BolumId == id).ToListAsync();
        if (istek.Any(g => g.Id is { } pid && mevcut.All(m => m.Id != pid))) return BadRequest(new { mesaj = "Program çıktısı bu bölüme ait değil." });

        var silinecek = mevcut.Where(m => istek.All(g => g.Id != m.Id)).ToList();
        if (silinecek.Count > 0)
        {
            // Arşivdeki derslerin program çıktısı başarısı bu ilişkilerden hesaplanır; silinirse arşiv sonuçları değişir
            var silinenler = silinecek.Select(s => s.Id).ToList();
            var arsivdeki = await db.CiktiKatkilari.Where(k => silinenler.Contains(k.ProgramCiktisiId)
                    && db.AkademikDonemler.Any(a => a.Durum == DonemDurumu.Arsiv && a.AkademikYil == k.OgrenmeCiktisi.Ders.AkademikYil && a.Donem == k.OgrenmeCiktisi.Ders.Donem))
                .Select(k => (int?)k.ProgramCiktisiId).FirstOrDefaultAsync();
            if (arsivdeki is { } kullanilan)
                return Conflict(new { mesaj = $"PÇ{mevcut.Single(m => m.Id == kullanilan).SiraNo} arşivlenmiş bir dönemin derslerinde kullanılıyor; silinirse arşivdeki sonuçlar değişir. Metnini düzenleyebilir veya yeni çıktı ekleyebilirsiniz." });
        }
        var katkiSayisi = await db.CiktiKatkilari.CountAsync(k => silinecek.Select(s => s.Id).Contains(k.ProgramCiktisiId));

        // (Bölüm, sıra) benzersiz olduğu için önce geçici sıralara alınır, sonra 1..n verilir; ikisi tek işlemde
        await using var islem = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync() : null;
        db.CiktiKatkilari.RemoveRange(await db.CiktiKatkilari.Where(k => silinecek.Select(s => s.Id).Contains(k.ProgramCiktisiId)).ToListAsync());
        db.ProgramCiktilari.RemoveRange(silinecek);
        foreach (var m in mevcut.Except(silinecek)) m.SiraNo += 1000;
        await db.SaveChangesAsync();
        for (var i = 0; i < istek.Count; i++)
        {
            var g = istek[i];
            var p = g.Id is { } pid ? mevcut.Single(m => m.Id == pid) : db.ProgramCiktilari.Add(new ProgramCiktisi { BolumId = id }).Entity;
            p.Aciklama = Metin.Duzelt(g.Aciklama);
            p.SiraNo = i + 1;
        }
        await db.SaveChangesAsync();
        if (islem is not null) await islem.CommitAsync();

        HttpContext.IslemHedefAdi(bolum.Ad);
        HttpContext.IslemAyrintisi($"{istek.Count} program çıktısı" + (silinecek.Count > 0 ? $"; {silinecek.Count} çıktı silindi ({katkiSayisi} katkı ilişkisiyle)" : ""));
        return await ProgramCiktilari(id);
    }

    // ---- Akademik dönemler ----

    [HttpGet("donemler")]
    public async Task<List<DonemBilgisi>> Donemler()
    {
        var donemler = await db.AkademikDonemler.AsNoTracking()
            .OrderByDescending(d => d.AkademikYil).ThenByDescending(d => d.Donem).ToListAsync();
        var dersSayilari = await db.Dersler.GroupBy(d => new { d.AkademikYil, d.Donem })
            .Select(g => new { g.Key.AkademikYil, g.Key.Donem, Sayi = g.Count() }).ToListAsync();
        var taslaklar = await db.Sinavlar.Where(s => s.Durum != SinavDurumu.Tamamlandi).GroupBy(s => new { s.Ders.AkademikYil, s.Ders.Donem })
            .Select(g => new { g.Key.AkademikYil, g.Key.Donem, Sayi = g.Count() }).ToListAsync();
        return donemler.Select(d => new DonemBilgisi(d.Id, d.AkademikYil, d.Donem.ToString(), DonemAdi(d), d.Guncel,
            dersSayilari.FirstOrDefault(x => x.AkademikYil == d.AkademikYil && x.Donem == d.Donem)?.Sayi ?? 0,
            d.Durum.ToString(), d.DurumTarihi, d.DurumuDegistiren,
            taslaklar.FirstOrDefault(x => x.AkademikYil == d.AkademikYil && x.Donem == d.Donem)?.Sayi ?? 0)).ToList();
    }

    /// <summary>
    /// Dönemi kapatır, yeniden açar veya arşivler. Açık ⇄ Kapalı serbesttir; arşivleme yalnızca kapalı, güncel olmayan ve tüm sınav
    /// girişleri tamamlanmış dönemde yapılır ve geri alınamaz. Arşivdeki dönemin dersleri salt okunurdur.
    /// </summary>
    [HttpPost("donemler/{id:int}/durum")]
    [Authorize(Policy = Yetki.DekanlikYonetimi)]
    [Islem(IslemKategorisi.Kurum, "Dönem durumu değiştirildi")]
    public async Task<IActionResult> DurumDegistir(int id, DonemDurumKaydi istek)
    {
        var d = await db.AkademikDonemler.FindAsync(id);
        if (d is null) return NotFound(new { mesaj = "Dönem bulunamadı." });
        if (!Enum.IsDefined(istek.Durum)) return BadRequest(new { mesaj = "Durum Acik, Kapali veya Arsiv olmalıdır." });
        if (d.Durum == istek.Durum) return BadRequest(new { mesaj = "Dönem zaten bu durumda." });
        if (d.Durum == DonemDurumu.Arsiv) return BadRequest(new { mesaj = "Arşivlenmiş dönem yeniden açılamaz; kayıtları salt okunurdur." });
        if (istek.Durum != DonemDurumu.Acik && d.Guncel) return BadRequest(new { mesaj = "Güncel dönem kapatılamaz veya arşivlenemez. Önce başka bir dönemi güncel yapın." });
        if (istek.Durum == DonemDurumu.Arsiv)
        {
            if (d.Durum != DonemDurumu.Kapali) return BadRequest(new { mesaj = "Dönem arşivlenmeden önce kapatılmalıdır." });
            var eksik = await db.Sinavlar.Where(s => s.Ders.AkademikYil == d.AkademikYil && s.Ders.Donem == d.Donem && s.Durum != SinavDurumu.Tamamlandi)
                .Select(s => s.Ders.Kod + " " + s.Ders.Ad).Distinct().ToListAsync();
            if (eksik.Count > 0)
                return BadRequest(new { mesaj = $"Girişi tamamlanmamış sınavı olan dersler var: {string.Join(", ", eksik.Take(5))}{(eksik.Count > 5 ? $" ve {eksik.Count - 5} ders daha" : "")}. Sınavları tamamlayın veya silin." });
        }
        var eski = d.Durum;
        d.Durum = istek.Durum;
        d.DurumTarihi = DateTime.UtcNow;
        d.DurumuDegistiren = (await db.Kullanicilar.FindAsync(User.KullaniciId()))?.TamAd;
        await db.SaveChangesAsync();
        HttpContext.IslemHedefAdi(DonemAdi(d));
        HttpContext.IslemAyrintisi($"{DurumAdi(eski)} → {DurumAdi(d.Durum)}");
        HttpContext.IslemDegisimi(DurumAdi(eski), DurumAdi(d.Durum));
        return Ok(new { mesaj = $"{DonemAdi(d)} dönemi: {DurumAdi(d.Durum)}." });
    }

    public static string DurumAdi(DonemDurumu d) => d switch { DonemDurumu.Acik => "Açık", DonemDurumu.Kapali => "Kapalı", _ => "Arşiv" };

    [HttpPost("donemler")]
    [Authorize(Policy = Yetki.DekanlikYonetimi)]
    [Islem(IslemKategorisi.Kurum, "Akademik dönem eklendi")]
    public async Task<IActionResult> DonemEkle(DonemKaydi istek)
    {
        if (!AkademikTakvim.GecerliMi(istek.AkademikYil))
            return BadRequest(new { mesaj = "Akademik yıl \"2026-2027\" biçiminde, ardışık iki yıl olmalıdır." });
        if (!Enum.IsDefined(istek.Donem)) return BadRequest(new { mesaj = "Dönem Güz veya Bahar olmalıdır." });
        if (await db.AkademikDonemler.AnyAsync(d => d.AkademikYil == istek.AkademikYil && d.Donem == istek.Donem))
            return BadRequest(new { mesaj = "Bu dönem zaten tanımlı." });

        var d = new AkademikDonem
        {
            AkademikYil = istek.AkademikYil, Donem = istek.Donem,
            Guncel = !await db.AkademikDonemler.AnyAsync(),
        };
        db.AkademikDonemler.Add(d);
        await db.SaveChangesAsync();
        HttpContext.IslemHedefAdi(DonemAdi(d));
        return Ok(new { id = d.Id, mesaj = $"{DonemAdi(d)} dönemi eklendi." });
    }

    /// <summary>Güncel dönem panoda ve yeni ders formunda önceden seçili gelir; aynı anda yalnızca bir dönem günceldir.</summary>
    [HttpPost("donemler/{id:int}/guncel")]
    [Authorize(Policy = Yetki.DekanlikYonetimi)]
    [Islem(IslemKategorisi.Kurum, "Güncel dönem değiştirildi")]
    public async Task<IActionResult> GuncelYap(int id)
    {
        var donemler = await db.AkademikDonemler.ToListAsync();
        var secilen = donemler.FirstOrDefault(d => d.Id == id);
        if (secilen is null) return NotFound(new { mesaj = "Dönem bulunamadı." });
        var eski = donemler.FirstOrDefault(d => d.Guncel);
        foreach (var d in donemler) d.Guncel = d.Id == id;
        await db.SaveChangesAsync();
        HttpContext.IslemHedefAdi(DonemAdi(secilen));
        if (eski is not null)
        {
            HttpContext.IslemAyrintisi($"{DonemAdi(eski)} → {DonemAdi(secilen)}");
            HttpContext.IslemDegisimi(DonemAdi(eski), DonemAdi(secilen));
        }
        return Ok(new { mesaj = $"Güncel dönem: {DonemAdi(secilen)}." });
    }

    [HttpDelete("donemler/{id:int}")]
    [Authorize(Policy = Yetki.DekanlikYonetimi)]
    [Islem(IslemKategorisi.Kurum, "Akademik dönem silindi")]
    public async Task<IActionResult> DonemSil(int id)
    {
        var d = await db.AkademikDonemler.FindAsync(id);
        if (d is null) return NotFound(new { mesaj = "Dönem bulunamadı." });
        if (d.Guncel) return BadRequest(new { mesaj = "Güncel dönem silinemez. Önce başka bir dönemi güncel yapın." });
        if (d.Durum == DonemDurumu.Arsiv) return BadRequest(new { mesaj = "Arşivlenmiş dönem silinemez." });
        var ders = await db.Dersler.CountAsync(x => x.AkademikYil == d.AkademikYil && x.Donem == d.Donem);
        if (ders > 0) return BadRequest(new { mesaj = $"Bu dönemde {ders} ders var; dönem silinemez." });
        db.AkademikDonemler.Remove(d);
        await db.SaveChangesAsync();
        HttpContext.IslemHedefAdi(DonemAdi(d));
        return Ok(new { mesaj = $"{DonemAdi(d)} dönemi silindi." });
    }

    public static string DonemAdi(AkademikDonem d) => $"{d.AkademikYil} {(d.Donem == Donem.Guz ? "Güz" : "Bahar")}";

    /// <summary>Formdan gelen bölüm; seçilmediyse kullanıcının bölümü, o da yoksa tek bölüm varsa o bölüm.</summary>
    public static async Task<(int? BolumId, string? Hata)> BolumSec(SdsDbContext db, int? istenen, int? varsayilan)
    {
        if (istenen is { } id)
            return await db.Bolumler.AnyAsync(b => b.Id == id) ? (id, null) : (null, "Seçilen bölüm bulunamadı.");
        if (varsayilan is { } v) return (v, null);
        var bolumler = await db.Bolumler.Select(b => b.Id).Take(2).ToListAsync();
        return bolumler.Count == 1 ? (bolumler[0], null) : (null, "Bölüm seçilmelidir.");
    }
}
