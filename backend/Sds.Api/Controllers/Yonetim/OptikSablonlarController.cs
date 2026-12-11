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
    int? FakulteId = null, string? FakulteAdi = null);

/// <summary>FakulteId: boşsa ortak şablon (yalnızca yönetici); dekanlık yalnızca kendi fakültesine şablon ekler.</summary>
public record OptikSablonKaydi(string Ad, string? Aciklama, List<OptikAlanBilgisi> Alanlar, int? FakulteId = null);

/// <summary>
/// Adlandırılmış optik form şablonları. Listeyi tüm kullanıcılar görür (sınav girişinde şablon seçilir);
/// ekleme, düzenleme ve silme yöneticiye aittir.
/// </summary>
[ApiController]
[Route("api/ayarlar/optik-sablonlar")]
[Authorize]
public class OptikSablonlarController(SdsDbContext db) : ControllerBase
{
    private static readonly OptikAlan[] Sira =
        [OptikAlan.OgrenciNo, OptikAlan.AdSoyad, OptikAlan.KitapcikTuru, OptikAlan.SinavTuru, OptikAlan.Cevaplar];

    /// <summary>
    /// Şablonlar: yönetici hepsini, diğer kullanıcılar ortak şablonları ve kendi fakültesinin şablonlarını görür (çok fakülteli kullanım).
    /// </summary>
    [HttpGet]
    public async Task<List<OptikSablonBilgisi>> Listele()
    {
        int? fakulte = null;
        var tum = User.HasClaim(Yetki.ClaimYonetici, "true");
        if (!tum) fakulte = await KullaniciFakultesiAsync(db, User.KullaniciId());
        var sablonlar = await db.OptikSablonlari.AsNoTracking().Include(s => s.Alanlar).Include(s => s.Fakulte)
            .Where(s => tum || s.FakulteId == null || s.FakulteId == fakulte)
            .OrderBy(s => s.FakulteId != null).ThenByDescending(s => s.Varsayilan).ThenBy(s => s.Ad).ToListAsync();
        var kullanim = await db.Sinavlar.Where(s => s.OptikSablonId != null)
            .GroupBy(s => s.OptikSablonId!.Value).Select(g => new { g.Key, Sayi = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Sayi);
        var surumler = await db.OptikSablonSurumleri.Where(s => s.SablonId != null).GroupBy(s => s.SablonId!.Value)
            .Select(g => new { g.Key, Son = g.Max(x => x.SurumNo) }).ToDictionaryAsync(x => x.Key, x => x.Son);
        return sablonlar.Select(s => Bilgi(s, kullanim.GetValueOrDefault(s.Id)) with { SurumNo = surumler.GetValueOrDefault(s.Id) }).ToList();
    }

    [HttpPost]
    [Authorize(Policy = Yetki.DekanlikYonetimi)]
    [Islem(IslemKategorisi.Ayar, "Optik şablon eklendi")]
    public async Task<ActionResult<OptikSablonBilgisi>> Ekle(OptikSablonKaydi istek)
    {
        if (await Dogrula(istek, null) is { } hata) return BadRequest(new { mesaj = hata });
        var kapsam = (await YonetimKapsami.AlAsync(db, User))!;
        if (!kapsam.Tum && istek.FakulteId is { } f && f != kapsam.FakulteId) return StatusCode(403, new { mesaj = YonetimKapsami.FakulteDisiHatasi });
        var fakulteId = kapsam.Tum ? istek.FakulteId : kapsam.FakulteId;
        if (fakulteId is { } fid && !await db.Fakulteler.AnyAsync(x => x.Id == fid)) return BadRequest(new { mesaj = "Fakülte bulunamadı." });

        // İlk ortak şablon sistemin varsayılanı olur; fakülte şablonu fakülte varsayılanı ayrıca seçilir
        var sablon = new OptikSablon { FakulteId = fakulteId, Varsayilan = fakulteId == null && !await db.OptikSablonlari.AnyAsync(s => s.FakulteId == null) };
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
    [Authorize(Policy = Yetki.DekanlikYonetimi)]
    [Islem(IslemKategorisi.Ayar, "Optik şablon güncellendi")]
    public async Task<ActionResult<OptikSablonBilgisi>> Guncelle(int id, OptikSablonKaydi istek)
    {
        var sablon = await db.OptikSablonlari.Include(s => s.Alanlar).Include(s => s.Fakulte).FirstOrDefaultAsync(s => s.Id == id);
        if (sablon is null) return NotFound(new { mesaj = "Optik şablon bulunamadı." });
        if (await KapsamHatasiAsync(sablon) is { } yetki) return yetki;
        if (await Dogrula(istek, id) is { } hata) return BadRequest(new { mesaj = hata });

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

    /// <summary>Dekanlık yalnızca kendi fakültesinin şablonlarını düzenler; ortak şablonlar yöneticiye aittir.</summary>
    private async Task<ActionResult?> KapsamHatasiAsync(OptikSablon sablon)
    {
        var kapsam = (await YonetimKapsami.AlAsync(db, User))!;
        return kapsam.Tum || sablon.FakulteId == kapsam.FakulteId ? null
            : StatusCode(403, new { mesaj = sablon.FakulteId == null ? "Ortak şablonları yalnızca sistem yöneticisi düzenleyebilir; fakülteniz için yeni şablon ekleyebilirsiniz." : YonetimKapsami.FakulteDisiHatasi });
    }

    /// <summary>Kullanıcının fakültesi: bölümünün fakültesi veya dekanlık hesabının fakültesi.</summary>
    public static async Task<int?> KullaniciFakultesiAsync(SdsDbContext db, int kullaniciId) =>
        await db.Kullanicilar.AsNoTracking().Where(k => k.Id == kullaniciId)
            .Select(k => k.FakulteId ?? (k.Bolum != null ? (int?)k.Bolum.FakulteId : null)).FirstOrDefaultAsync();

    private async Task<string> KullaniciAdiAsync() => (await db.Kullanicilar.FindAsync(User.KullaniciId()))?.TamAd ?? "";

    /// <summary>Optik dosya yüklenirken öğretim üyesine önce bu şablon seçili gelir.</summary>
    [HttpPost("{id:int}/varsayilan")]
    [Authorize(Policy = Yetki.DekanlikYonetimi)]
    [Islem(IslemKategorisi.Ayar, "Varsayılan optik şablon değiştirildi")]
    public async Task<IActionResult> VarsayilanYap(int id)
    {
        var sablonlar = await db.OptikSablonlari.ToListAsync();
        var secilen = sablonlar.FirstOrDefault(s => s.Id == id);
        if (secilen is null) return NotFound(new { mesaj = "Optik şablon bulunamadı." });
        if (await KapsamHatasiAsync(secilen) is { } yetki) return yetki;
        // Varsayılan kendi kapsamında tektir: ortak şablonlar arasında veya fakültenin şablonları arasında
        foreach (var s in sablonlar.Where(s => s.FakulteId == secilen.FakulteId)) s.Varsayilan = s.Id == id;
        await db.SaveChangesAsync();
        HttpContext.IslemHedefAdi(secilen.Ad);
        return Ok(new { mesaj = $"\"{secilen.Ad}\" varsayılan optik şablon yapıldı." });
    }

    /// <summary>
    /// Şablonu siler. Daha önce bu şablonla okunmuş sınavların kayıtları etkilenmez; sınav şablonun adını saklar.
    /// Varsayılan şablon silinemez.
    /// </summary>
    [HttpDelete("{id:int}")]
    [Authorize(Policy = Yetki.DekanlikYonetimi)]
    [Islem(IslemKategorisi.Ayar, "Optik şablon silindi")]
    public async Task<IActionResult> Sil(int id)
    {
        var sablon = await db.OptikSablonlari.FindAsync(id);
        if (sablon is null) return NotFound(new { mesaj = "Optik şablon bulunamadı." });
        if (await KapsamHatasiAsync(sablon) is { } yetki) return yetki;
        if (sablon.Varsayilan && sablon.FakulteId == null)
            return BadRequest(new { mesaj = "Varsayılan şablon silinemez. Önce başka bir şablonu varsayılan yapın." });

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

    private async Task<string?> Dogrula(OptikSablonKaydi? istek, int? id)
    {
        if (istek is null) return "Şablon bilgileri gönderilmedi.";
        var ad = (istek.Ad ?? "").Trim();
        if (ad.Length == 0) return "Şablon adı boş bırakılamaz.";
        if (ad.Length > 100) return "Şablon adı en fazla 100 karakter olabilir.";
        if (istek.Aciklama?.Trim().Length > 300) return "Açıklama en fazla 300 karakter olabilir.";
        var adAnahtari = ad.ToLower();
        if (await db.OptikSablonlari.AnyAsync(s => s.Id != id && s.Ad.ToLower() == adAnahtari))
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
            .Select(a => new OptikAlanBilgisi(a.Alan.ToString(), a.Baslangic + 1, a.Bitis + 1)).ToList(), 0, s.FakulteId, s.Fakulte?.Ad);

    /// <summary>
    /// Optik dosyanın okunacağı şablon: id verilmezse varsayılan şablon. Dosya önizleme ve sınav yükleme bunu kullanır.
    /// </summary>
    /// <summary>
    /// Seçilen şablon (ortak veya verilen fakültenin şablonu olmalı); seçilmediyse fakültenin varsayılanı, o da yoksa ortak varsayılan.
    /// </summary>
    public static async Task<OptikSablon?> SablonGetir(SdsDbContext db, int? id, int? fakulteId = null)
    {
        var q = db.OptikSablonlari.AsNoTracking().Include(s => s.Alanlar);
        if (id is { } sid) return await q.FirstOrDefaultAsync(s => s.Id == sid && (s.FakulteId == null || fakulteId == null || s.FakulteId == fakulteId));
        return await q.Where(s => s.Varsayilan && (s.FakulteId == fakulteId || s.FakulteId == null))
            .OrderBy(s => s.FakulteId == null).ThenBy(s => s.Id).FirstOrDefaultAsync();
    }
}
