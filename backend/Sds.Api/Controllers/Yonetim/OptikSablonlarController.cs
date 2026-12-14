using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Api.Controllers.Yonetim;

/// <summary>
/// Bir optik alanın konumu. Ekrandaki gibi 1'den başlar ve bitiş dahildir (ör. ilk 9 karakter: 1–9).
/// Bitis null ise alan satırın sonuna kadar okunur; bu yalnızca Cevaplar alanında seçilebilir.
/// </summary>
public record OptikAlanBilgisi(string Alan, int Baslangic, int? Bitis);

/// <summary>SurumNo: şablonun güncel sürümü (alan konumları her değiştiğinde artar).</summary>
public record OptikSablonBilgisi(
    int Id, string Ad, string? Aciklama, bool Varsayilan, int KullananSinavSayisi, List<OptikAlanBilgisi> Alanlar, int SurumNo = 0,
    int? FakulteId = null, string? FakulteAdi = null, int? BolumId = null, string? BolumAdi = null);

/// <summary>BolumId: verilmezse bölüm başkanının kendi bölümü; başka bölüme şablon eklenemez.</summary>
public record OptikSablonKaydi(string Ad, string? Aciklama, List<OptikAlanBilgisi> Alanlar, int? BolumId = null);

/// <summary>
/// Adlandırılmış optik form şablonları. Listeyi tüm kullanıcılar görür (sınav girişinde şablon seçilir);
/// ekleme, düzenleme ve silme bölüm başkanına aittir ve yalnızca kendi bölümünün derslerini etkiler.
/// </summary>
[ApiController]
[Route("api/ayarlar/optik-sablonlar")]
[Authorize]
public class OptikSablonlarController(SdsDbContext db) : ControllerBase
{
    private static readonly OptikAlan[] Sira =
        [OptikAlan.OgrenciNo, OptikAlan.AdSoyad, OptikAlan.KitapcikTuru, OptikAlan.SinavTuru, OptikAlan.Cevaplar];

    /// <summary>
    /// Ortak şablonlar ve kullanıcının bölümünün şablonları. dersId verilirse (sınav girişi) kullanıcının değil dersin bölümü esas alınır:
    /// başka bölümün dersini veren öğretim elemanı o bölümün formlarını görür.
    /// </summary>
    [HttpGet]
    public async Task<List<OptikSablonBilgisi>> Listele([FromQuery] int? dersId = null)
    {
        var (bolum, fakulte) = await BirimAsync(db, User.KullaniciId(), dersId);
        var sablonlar = await Kapsamdakiler(db, bolum, fakulte).AsNoTracking().Include(s => s.Alanlar).Include(s => s.Fakulte).Include(s => s.Bolum)
            .OrderBy(s => s.FakulteId != null).ThenBy(s => s.BolumId != null).ThenByDescending(s => s.Varsayilan).ThenBy(s => s.Ad).ToListAsync();
        var kullanim = await db.Sinavlar.Where(s => s.OptikSablonId != null)
            .GroupBy(s => s.OptikSablonId!.Value).Select(g => new { g.Key, Sayi = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Sayi);
        var surumler = await db.OptikSablonSurumleri.Where(s => s.SablonId != null).GroupBy(s => s.SablonId!.Value)
            .Select(g => new { g.Key, Son = g.Max(x => x.SurumNo) }).ToDictionaryAsync(x => x.Key, x => x.Son);
        return sablonlar.Select(s => Bilgi(s, kullanim.GetValueOrDefault(s.Id)) with { SurumNo = surumler.GetValueOrDefault(s.Id) }).ToList();
    }

    [HttpPost]
    [Authorize(Policy = Yetki.BolumYonetimi)]
    [Islem(IslemKategorisi.Ayar, "Optik şablon eklendi")]
    public async Task<ActionResult<OptikSablonBilgisi>> Ekle(OptikSablonKaydi istek)
    {
        var kapsam = await BolumKapsami.AlAsync(db, User);
        if (kapsam.BolumId == 0) return BadRequest(new { mesaj = BolumKapsami.BolumYokHatasi });
        if (istek.BolumId is { } b && b != kapsam.BolumId) return StatusCode(403, new { mesaj = BolumKapsami.BolumDisiHatasi });
        if (await Dogrula(istek, null, kapsam) is { } hata) return BadRequest(new { mesaj = hata });

        // Yeni şablon bölüme aittir; bölümün varsayılanı ayrıca seçilir
        var sablon = new OptikSablon { FakulteId = kapsam.FakulteId, BolumId = kapsam.BolumId };
        Uygula(sablon, istek);
        db.OptikSablonlari.Add(sablon);
        await db.SaveChangesAsync();
        await SurumKaydi.OptikSablonAsync(db, sablon, await KullaniciAdiAsync());
        await db.SaveChangesAsync();
        HttpContext.IslemHedefAdi(sablon.Ad);
        HttpContext.IslemAyrintisi(AlanOzeti(istek.Alanlar));
        return Bilgi(sablon, 0);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = Yetki.BolumYonetimi)]
    [Islem(IslemKategorisi.Ayar, "Optik şablon güncellendi")]
    public async Task<ActionResult<OptikSablonBilgisi>> Guncelle(int id, OptikSablonKaydi istek)
    {
        var sablon = await db.OptikSablonlari.Include(s => s.Alanlar).Include(s => s.Fakulte).Include(s => s.Bolum).FirstOrDefaultAsync(s => s.Id == id);
        if (sablon is null) return NotFound(new { mesaj = "Optik şablon bulunamadı." });
        if (await KapsamHatasiAsync(sablon) is { } yetki) return yetki;
        if (await Dogrula(istek, id, await BolumKapsami.AlAsync(db, User)) is { } hata) return BadRequest(new { mesaj = hata });

        var onceki = AlanOzeti(Bilgi(sablon, 0).Alanlar);
        // Düzenlemeden önceki hâl de sürüm olarak saklanır (sürümü hiç yazılmamış eski şablonlar için)
        await SurumKaydi.OptikSablonAsync(db, sablon, await KullaniciAdiAsync());
        await db.SaveChangesAsync();
        Uygula(sablon, istek);
        await db.SaveChangesAsync();
        var surum = await SurumKaydi.OptikSablonAsync(db, sablon, await KullaniciAdiAsync());
        await db.SaveChangesAsync();
        HttpContext.IslemAyrintisiEkle($"Şablon sürümü {surum.SurumNo}");
        HttpContext.IslemHedefAdi(sablon.Ad);
        var sonraki = AlanOzeti(istek.Alanlar);
        HttpContext.IslemAyrintisi(onceki == sonraki ? "Alan konumları değişmedi" : $"{onceki} → {sonraki}");
        HttpContext.IslemDegisimi(onceki, sonraki);
        return Bilgi(sablon, await db.Sinavlar.CountAsync(s => s.OptikSablonId == id));
    }

    /// <summary>Şablonun sürüm geçmişi (en yeni önce). Sınav, optik dosyanın okunduğu sürümün numarasını saklar.</summary>
    [HttpGet("{id:int}/surumler")]
    public async Task<ActionResult<List<OptikSablonSurumBilgisi>>> Surumler(int id)
    {
        if (!await db.OptikSablonlari.AnyAsync(s => s.Id == id)) return NotFound(new { mesaj = "Optik şablon bulunamadı." });
        return (await db.OptikSablonSurumleri.AsNoTracking().Where(s => s.SablonId == id).OrderByDescending(s => s.SurumNo).ToListAsync())
            .Select(s => new OptikSablonSurumBilgisi(s.SurumNo, DateTime.SpecifyKind(s.Tarih, DateTimeKind.Utc), s.DegistirenAdi, s.SablonAdi, s.Ozet)).ToList();
    }

    /// <summary>Bölüm başkanı yalnızca kendi bölümünün şablonlarını düzenler; ortak şablonlar değiştirilemez.</summary>
    private async Task<ActionResult?> KapsamHatasiAsync(OptikSablon sablon)
    {
        var kapsam = await BolumKapsami.AlAsync(db, User);
        return sablon.BolumId != null && sablon.BolumId == kapsam.BolumId ? null
            : StatusCode(403, new { mesaj = sablon.BolumId == null ? "Ortak şablon değiştirilemez; bölümünüz için yeni şablon ekleyebilirsiniz." : BolumKapsami.BolumDisiHatasi });
    }

    /// <summary>Şablonların seçileceği bölüm ve fakülte: ders verilmişse (ve kullanıcı dersi görebiliyorsa) dersin, yoksa kullanıcının birimi.</summary>
    public static async Task<(int? Bolum, int? Fakulte)> BirimAsync(SdsDbContext db, int kullaniciId, int? dersId = null)
    {
        if (dersId is { } id && await (await db.GorulebilirDerslerAsync(kullaniciId)).Where(d => d.Id == id)
                .Select(d => new { d.BolumId, d.Bolum.FakulteId }).FirstOrDefaultAsync() is { } ders)
            return (ders.BolumId, ders.FakulteId);
        var k = await db.Kullanicilar.AsNoTracking().Where(x => x.Id == kullaniciId)
            .Select(x => new { x.BolumId, Fakulte = x.FakulteId ?? (x.Bolum != null ? (int?)x.Bolum.FakulteId : null) }).FirstOrDefaultAsync();
        return (k?.BolumId, k?.Fakulte);
    }

    /// <summary>Bölümün kullanabileceği şablonlar: ortak, fakültenin (önceki uygulamadan kalan) ve bölümün kendi şablonları.</summary>
    private static IQueryable<OptikSablon> Kapsamdakiler(SdsDbContext db, int? bolumId, int? fakulteId) => db.OptikSablonlari
        .Where(s => (s.FakulteId == null && s.BolumId == null) || (s.BolumId == null && s.FakulteId == fakulteId) || (s.BolumId != null && s.BolumId == bolumId));

    private async Task<string> KullaniciAdiAsync() => (await db.Kullanicilar.FindAsync(User.KullaniciId()))?.TamAd ?? "";

    /// <summary>Optik dosya yüklenirken öğretim üyesine önce bu şablon seçili gelir.</summary>
    [HttpPost("{id:int}/varsayilan")]
    [Authorize(Policy = Yetki.BolumYonetimi)]
    [Islem(IslemKategorisi.Ayar, "Varsayılan optik şablon değiştirildi")]
    public async Task<IActionResult> VarsayilanYap(int id)
    {
        var sablonlar = await db.OptikSablonlari.ToListAsync();
        var secilen = sablonlar.FirstOrDefault(s => s.Id == id);
        if (secilen is null) return NotFound(new { mesaj = "Optik şablon bulunamadı." });
        if (await KapsamHatasiAsync(secilen) is { } yetki) return yetki;
        // Varsayılan kendi kapsamında tektir: yalnızca bölümün şablonları arasında
        foreach (var s in sablonlar.Where(s => s.BolumId == secilen.BolumId)) s.Varsayilan = s.Id == id;
        await db.SaveChangesAsync();
        HttpContext.IslemHedefAdi(secilen.Ad);
        return Ok(new { mesaj = $"\"{secilen.Ad}\" varsayılan optik şablon yapıldı." });
    }

    /// <summary>
    /// Şablonu siler. Daha önce bu şablonla okunmuş sınavların kayıtları etkilenmez; sınav şablonun adını saklar.
    /// Bölümün varsayılanı silinirse ortak varsayılan geçerli olur.
    /// </summary>
    [HttpDelete("{id:int}")]
    [Authorize(Policy = Yetki.BolumYonetimi)]
    [Islem(IslemKategorisi.Ayar, "Optik şablon silindi")]
    public async Task<IActionResult> Sil(int id)
    {
        var sablon = await db.OptikSablonlari.FindAsync(id);
        if (sablon is null) return NotFound(new { mesaj = "Optik şablon bulunamadı." });
        if (await KapsamHatasiAsync(sablon) is { } yetki) return yetki;

        db.OptikSablonlari.Remove(sablon);
        await db.SaveChangesAsync();
        HttpContext.IslemHedefAdi(sablon.Ad);
        return Ok(new { mesaj = $"\"{sablon.Ad}\" şablonu silindi." });
    }

    private static void Uygula(OptikSablon sablon, OptikSablonKaydi istek)
    {
        sablon.Ad = istek.Ad.Trim();
        sablon.Aciklama = string.IsNullOrWhiteSpace(istek.Aciklama) ? null : istek.Aciklama.Trim();
        sablon.GuncellemeTarihi = DateTime.UtcNow;
        foreach (var gelen in istek.Alanlar)
        {
            var alan = Enum.Parse<OptikAlan>(gelen.Alan);
            var kayit = sablon.Alanlar.FirstOrDefault(a => a.Alan == alan);
            if (kayit is null) sablon.Alanlar.Add(kayit = new OptikFormAlani { Alan = alan });
            // Ekrandaki 1 tabanlı konum, okuyucunun kullandığı 0 tabanlı indise çevrilir
            kayit.Baslangic = gelen.Baslangic - 1;
            kayit.Bitis = gelen.Bitis - 1;
        }
    }

    private async Task<string?> Dogrula(OptikSablonKaydi? istek, int? id, BolumKapsami kapsam)
    {
        if (istek is null) return "Şablon bilgileri gönderilmedi.";
        var ad = (istek.Ad ?? "").Trim();
        if (ad.Length == 0) return "Şablon adı boş bırakılamaz.";
        if (ad.Length > 100) return "Şablon adı en fazla 100 karakter olabilir.";
        if (istek.Aciklama?.Trim().Length > 300) return "Açıklama en fazla 300 karakter olabilir.";
        var adAnahtari = ad.ToLower();
        if (await Kapsamdakiler(db, kapsam.BolumId, kapsam.FakulteId).AnyAsync(s => s.Id != id && s.Ad.ToLower() == adAnahtari))
            return $"\"{ad}\" adında bir şablon zaten var.";
        return AlanlariDogrula(istek.Alanlar);
    }

    /// <summary>Konumlar 1 tabanlıdır. Cevaplar diğer tüm alanlardan sonra gelir ve satır sonuna kadar uzanabilir.</summary>
    public static string? AlanlariDogrula(List<OptikAlanBilgisi>? alanlar)
    {
        var tumu = Enum.GetNames<OptikAlan>();
        if (alanlar is null || alanlar.Count != tumu.Length || tumu.Any(t => alanlar.Count(a => a.Alan == t) != 1))
            return "Tüm optik alanlar birer kez gönderilmelidir.";

        foreach (var a in alanlar)
        {
            var ad = AlanAdi(a.Alan);
            if (a.Baslangic < 1) return $"{ad} alanının başlangıç konumu 1 veya daha büyük olmalıdır.";
            if (a.Bitis is null && a.Alan != nameof(OptikAlan.Cevaplar))
                return $"{ad} alanının bitiş konumu girilmelidir; yalnızca Cevaplar satır sonuna kadar okunabilir.";
            if (a.Bitis < a.Baslangic) return $"{ad} alanının bitiş konumu başlangıcından küçük olamaz.";
        }

        var sabit = alanlar.Where(a => a.Alan != nameof(OptikAlan.Cevaplar)).OrderBy(a => a.Baslangic).ToList();
        for (var i = 1; i < sabit.Count; i++)
            if (sabit[i].Baslangic <= sabit[i - 1].Bitis)
                return $"{AlanAdi(sabit[i - 1].Alan)} ile {AlanAdi(sabit[i].Alan)} alanları çakışıyor.";
        var cevaplar = alanlar.Single(a => a.Alan == nameof(OptikAlan.Cevaplar));
        if (sabit.Any(a => a.Bitis >= cevaplar.Baslangic))
            return "Cevaplar alanı diğer tüm alanlardan sonra başlamalıdır.";
        return null;
    }

    /// <summary>İşlem kaydı için kısa özet: "No 1-9, Ad 11-31, …, Cevaplar 33-son".</summary>
    private static string AlanOzeti(IEnumerable<OptikAlanBilgisi> alanlar) => string.Join(", ",
        alanlar.OrderBy(a => a.Baslangic).Select(a => $"{AlanAdi(a.Alan)} {a.Baslangic}-{(a.Bitis?.ToString() ?? "son")}"));

    private static string AlanAdi(string alan) => alan switch
    {
        nameof(OptikAlan.OgrenciNo) => "Öğrenci Numarası",
        nameof(OptikAlan.AdSoyad) => "Ad Soyad",
        nameof(OptikAlan.KitapcikTuru) => "Kitapçık Türü",
        nameof(OptikAlan.SinavTuru) => "Sınav Türü",
        _ => "Cevaplar",
    };

    private static OptikSablonBilgisi Bilgi(OptikSablon s, int kullanan) => new(
        s.Id, s.Ad, s.Aciklama, s.Varsayilan, kullanan,
        s.Alanlar.OrderBy(a => Array.IndexOf(Sira, a.Alan))
            .Select(a => new OptikAlanBilgisi(a.Alan.ToString(), a.Baslangic + 1, a.Bitis + 1)).ToList(), 0, s.FakulteId, s.Fakulte?.Ad, s.BolumId, s.Bolum?.Ad);

    /// <summary>
    /// Optik dosyanın okunacağı şablon (dosya önizleme ve sınav yükleme kullanır): seçilen şablon bölümün kullanabildiklerinden olmalı;
    /// seçilmediyse bölümün varsayılanı, yoksa fakültenin, o da yoksa ortak varsayılan.
    /// </summary>
    public static async Task<OptikSablon?> SablonGetir(SdsDbContext db, int? id, int? bolumId, int? fakulteId)
    {
        var q = Kapsamdakiler(db, bolumId, fakulteId).AsNoTracking().Include(s => s.Alanlar);
        if (id is { } sid) return await q.FirstOrDefaultAsync(s => s.Id == sid);
        return await q.Where(s => s.Varsayilan).OrderBy(s => s.BolumId == null).ThenBy(s => s.FakulteId == null).ThenBy(s => s.Id).FirstOrDefaultAsync();
    }
}
