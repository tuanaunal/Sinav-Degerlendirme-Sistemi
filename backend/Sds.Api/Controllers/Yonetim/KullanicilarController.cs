using System.Net.Mail;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Api.Controllers.Yonetim;

public record DersOzeti(int Id, string Kod, string Ad, string AkademikYil, string Donem);

public record KullaniciSatiri(
    int Id, string Unvan, string Ad, string Soyad, string TamAd, string Eposta, string PersonelNo,
    string Rol, bool Aktif, bool SifreDegistirmeli, List<DersOzeti> Dersler,
    int? BolumId = null, string? Bolum = null, int? FakulteId = null, string? Fakulte = null);

/// <summary>Yeni hesap ve yöneticiye bir kez gösterilecek geçici şifresi.</summary>
public record KullaniciEklendi(KullaniciSatiri Kullanici, string GeciciSifre);

/// <summary>
/// Açılan hesabın rolü, açan kişinin kademesinden gelir (<see cref="HesapKapsami"/>); Rol yazılırsa bununla aynı olmalıdır. Dekanlık
/// hesabında FakulteId, bölüm başkanı hesabında BolumId zorunludur; öğretim elemanı, açan bölüm başkanının bölümüne eklenir.
/// </summary>
public record KullaniciKaydi(string Unvan, string Ad, string Soyad, string Eposta, string PersonelNo,
    int? BolumId = null, string? Rol = null, int? FakulteId = null);
/// <summary>BolumId veya FakulteId verilmezse mevcut değer korunur; hesabın rolü bu yolla değişmez.</summary>
public record KullaniciGuncelleme(string Unvan, string Ad, string Soyad, string PersonelNo, bool Aktif,
    int? BolumId = null, string? Rol = null, int? FakulteId = null);

/// <summary>Gorev: "Sorumlu" veya "Yardimci".</summary>
public record EgitmenOzeti(int Id, string TamAd, string Gorev = "Sorumlu");
/// <summary>SorumluId verilmezse mevcut sorumlu listede kalıyorsa korunur, yoksa listenin ilki sorumlu olur; diğerleri yardımcıdır.</summary>
public record EgitmenAtama(List<int> KullaniciIdleri, int? SorumluId = null);

public record BaskanAdayi(int Id, string TamAd);
/// <summary>Bölüm, varsa başkanı ve başkan yapılabilecek öğretim elemanları (bölümün aktif öğretim elemanları).</summary>
public record BolumBaskaniBilgisi(int BolumId, string Bolum, BaskanAdayi? Baskan, List<BaskanAdayi> Adaylar);
/// <summary>KullaniciId boşsa bölümün başkanlık görevi boşaltılır.</summary>
public record BaskanAtama(int? KullaniciId);

/// <summary>Yeni geçici şifre: kullanıcıya bir kez iletilir, ilk girişte değiştirilir.</summary>
public record SifreSifirlamaSonucu(string Mesaj, string AdSoyad, string Eposta, string GeciciSifre);

/// <summary>
/// Hesap açma, düzenleme, pasif yapma ve şifre sıfırlama; merdiven kuralıyla (<see cref="HesapKapsami"/>): bilgi işlem dekanlık
/// hesaplarını, dekanlık fakültesinin bölüm başkanlarını, bölüm başkanı bölümünün öğretim elemanlarını yönetir. Dekanlık ayrıca bölümün
/// öğretim elemanlarından birini bölüm başkanı yapar. Derslere öğretim elemanı atama Bölüm Panosu'ndadır.
/// </summary>
[ApiController]
[Route("api/yonetim")]
[Authorize(Policy = Yetki.HesapYonetimi)]
public class KullanicilarController(SdsDbContext db, IKurumsalKimlik kurumsal) : ControllerBase
{
    [HttpGet("kullanicilar")]
    public async Task<List<KullaniciSatiri>> Listele()
    {
        var kapsam = await HesapKapsami.AlAsync(db, User);
        var kullanicilar = await kapsam.Filtrele(db.Kullanicilar)
            .Include(k => k.Bolum).ThenInclude(b => b!.Fakulte)
            .Include(k => k.Fakulte)
            .Include(k => k.Dersleri).ThenInclude(de => de.Ders)
            .OrderBy(k => k.Rol).ThenBy(k => k.Ad).ThenBy(k => k.Soyad)
            .ToListAsync();
        return kullanicilar.Select(Satir).ToList();
    }

    /// <summary>
    /// Bir alt kademeye yeni hesap. Rastgele geçici şifre üretilir ve yalnızca bu yanıtta döner (veritabanında özeti tutulur);
    /// kullanıcı ilk girişte kendi şifresini belirlemek zorundadır.
    /// </summary>
    [HttpPost("kullanicilar")]
    [Islem(IslemKategorisi.Kullanici, "Kullanıcı eklendi")]
    public async Task<ActionResult<KullaniciEklendi>> Ekle(KullaniciKaydi istek)
    {
        var eposta = (istek.Eposta ?? "").Trim().ToLowerInvariant();
        if (Dogrula(istek.Ad, istek.Soyad, istek.PersonelNo) is { } hata) return BadRequest(new { mesaj = hata });
        if (!MailAddress.TryCreate(eposta, out var adres) || adres.Address != eposta)
            return BadRequest(new { mesaj = "Geçerli bir e-posta adresi girin." });
        if (await db.Kullanicilar.AnyAsync(k => k.Eposta == eposta))
            return Conflict(new { mesaj = "Bu e-posta adresiyle kayıtlı bir kullanıcı zaten var." });
        var kapsam = await HesapKapsami.AlAsync(db, User);
        var (bolumId, fakulteId, birimHatasi) = await BirimAsync(istek.Rol, istek.BolumId, istek.FakulteId, null, true, kapsam);
        if (birimHatasi is not null) return birimHatasi;

        var k = new Kullanici
        {
            Unvan = (istek.Unvan ?? "").Trim(),
            Ad = istek.Ad.Trim(),
            Soyad = istek.Soyad.Trim(),
            Eposta = eposta,
            PersonelNo = istek.PersonelNo.Trim(),
            Rol = kapsam.Hedef,
            SifreDegistirmeli = true,
            BolumId = bolumId,
            FakulteId = fakulteId,
        };
        var geciciSifre = GeciciSifre.Uret();
        k.SifreHash = BCrypt.Net.BCrypt.HashPassword(geciciSifre);
        db.Kullanicilar.Add(k);
        await db.SaveChangesAsync();
        await BirimleriYukle(k);
        HttpContext.IslemHedefAdi(k.TamAd);
        HttpContext.IslemAyrintisi($"{k.Eposta}; Rol: {RolAdi(k.Rol)}; Birim: {k.Fakulte?.Ad ?? k.Bolum?.Ad ?? "-"}");

        return new KullaniciEklendi(Satir(k), geciciSifre);
    }

    [HttpPut("kullanicilar/{id:int}")]
    [Islem(IslemKategorisi.Kullanici, "Kullanıcı güncellendi")]
    public async Task<ActionResult<KullaniciSatiri>> Guncelle(int id, KullaniciGuncelleme istek)
    {
        var kapsam = await HesapKapsami.AlAsync(db, User);
        var k = await kapsam.Filtrele(db.Kullanicilar).Include(x => x.Dersleri).ThenInclude(de => de.Ders).FirstOrDefaultAsync(x => x.Id == id);
        if (k is null) return NotFound(new { mesaj = "Kullanıcı bulunamadı." });
        if (Dogrula(istek.Ad, istek.Soyad, istek.PersonelNo) is { } hata) return BadRequest(new { mesaj = hata });
        var (bolumId, fakulteId, birimHatasi) = await BirimAsync(istek.Rol, istek.BolumId, istek.FakulteId, k, istek.Aktif, kapsam);
        if (birimHatasi is not null) return birimHatasi;

        // Kayıt için önceki hâl: yalnızca değişen alanlar "önce → sonra" olarak yazılır
        await BirimleriYukle(k);
        var once = (k.TamAd, k.PersonelNo, Birim: k.Fakulte?.Ad ?? k.Bolum?.Ad ?? "-", k.Aktif);

        k.Unvan = (istek.Unvan ?? "").Trim();
        k.Ad = istek.Ad.Trim();
        k.Soyad = istek.Soyad.Trim();
        k.PersonelNo = istek.PersonelNo.Trim();
        k.Aktif = istek.Aktif;
        k.BolumId = bolumId;
        k.FakulteId = fakulteId;
        await db.SaveChangesAsync();
        await BirimleriYukle(k);

        string EH(bool b) => b ? "Evet" : "Hayır";
        var farklar = new List<string>();
        var oncekiler = new List<string>();
        var yeniler = new List<string>();
        void Fark(string ad, string a, string b)
        {
            if (a == b) return;
            farklar.Add($"{ad}: {a} → {b}");
            oncekiler.Add($"{ad}: {a}");
            yeniler.Add($"{ad}: {b}");
        }
        Fark("Ad", once.TamAd, k.TamAd);
        Fark("Personel no", once.PersonelNo, k.PersonelNo);
        Fark("Birim", once.Birim, k.Fakulte?.Ad ?? k.Bolum?.Ad ?? "-");
        Fark("Aktif", EH(once.Aktif), EH(k.Aktif));
        HttpContext.IslemHedefAdi(k.TamAd);
        HttpContext.IslemAyrintisi(farklar.Count == 0 ? "Değişiklik yok" : string.Join("; ", farklar));
        HttpContext.IslemDegisimi(string.Join("; ", oncekiler), string.Join("; ", yeniler));

        return Satir(k);
    }

    /// <summary>
    /// Kullanıcının şifresini doğrudan sıfırlar (talep beklemeden): rastgele geçici şifre üretilir, yalnızca bu yanıtta döner ve
    /// kullanıcı ilk girişte yeni şifre belirlemek zorundadır. Bekleyen şifre talebi varsa onaylanmış sayılır.
    /// </summary>
    [HttpPost("kullanicilar/{id:int}/sifre-sifirla")]
    [Islem(IslemKategorisi.Kullanici, "Şifre sıfırlandı")]
    public async Task<ActionResult<SifreSifirlamaSonucu>> SifreSifirla(int id)
    {
        var k = await (await HesapKapsami.AlAsync(db, User)).Filtrele(db.Kullanicilar).FirstOrDefaultAsync(x => x.Id == id);
        if (k is null) return NotFound(new { mesaj = "Kullanıcı bulunamadı." });
        if (kurumsal.Kapsar(k.Eposta))
            return BadRequest(new { mesaj = "Bu hesap kurumsal kimlikle giriş yapıyor; şifresi üniversitenin bilgi işlem sistemi üzerinden yenilenir." });
        if (!k.Aktif) return BadRequest(new { mesaj = "Pasif hesabın şifresi sıfırlanamaz; önce hesabı aktif yapın." });
        var gecici = GeciciSifre.Uret();
        k.SifreHash = BCrypt.Net.BCrypt.HashPassword(gecici);
        k.SifreDegistirmeli = true;
        foreach (var t in await db.SifreSifirlamaTalepleri.Where(t => t.KullaniciId == k.Id && t.Durum == TalepDurumu.Bekliyor).ToListAsync())
        {
            t.Durum = TalepDurumu.Onaylandi;
            t.IslemTarihi = DateTime.UtcNow;
            t.IsleyenKullaniciId = User.KullaniciId();
        }
        await db.SaveChangesAsync();
        HttpContext.IslemHedefAdi(k.TamAd);
        HttpContext.IslemAyrintisi("Geçici şifre üretildi (şifre kayda yazılmaz).");
        return new SifreSifirlamaSonucu($"{k.TamAd} kullanıcısının şifresi sıfırlandı.", k.TamAd, k.Eposta, gecici);
    }

    /// <summary>Fakültenin bölümleri, başkanları ve başkan yapılabilecek öğretim elemanları.</summary>
    [HttpGet("bolum-baskanlari")]
    [Authorize(Policy = Yetki.DekanlikYonetimi)]
    public async Task<List<BolumBaskaniBilgisi>> BolumBaskanlari()
    {
        var fakulteId = (await YonetimKapsami.AlAsync(db, User)).FakulteId;
        var bolumler = await db.Bolumler.AsNoTracking().Where(b => b.FakulteId == fakulteId).OrderBy(b => b.Ad).ToListAsync();
        var kisiler = await db.Kullanicilar.AsNoTracking()
            .Where(k => k.Aktif && k.Bolum != null && k.Bolum.FakulteId == fakulteId
                        && (k.Rol == KullaniciRolu.BolumBaskani || k.Rol == KullaniciRolu.OgretimUyesi))
            .OrderBy(k => k.Ad).ThenBy(k => k.Soyad).ToListAsync();
        return bolumler.Select(b =>
        {
            var baskan = kisiler.FirstOrDefault(k => k.BolumId == b.Id && k.Rol == KullaniciRolu.BolumBaskani);
            return new BolumBaskaniBilgisi(b.Id, b.Ad, baskan is null ? null : new BaskanAdayi(baskan.Id, baskan.TamAd),
                kisiler.Where(k => k.BolumId == b.Id && k.Rol == KullaniciRolu.OgretimUyesi).Select(k => new BaskanAdayi(k.Id, k.TamAd)).ToList());
        }).ToList();
    }

    /// <summary>
    /// Bölümün başkanlığını bölümün bir öğretim elemanına verir (veya boşaltır). Önceki başkan öğretim elemanı olarak kalır; dersleri
    /// etkilenmez. Yeni rol, kişi bir sonraki girişinde geçerli olur.
    /// </summary>
    [HttpPut("bolumler/{id:int}/baskan")]
    [Authorize(Policy = Yetki.DekanlikYonetimi)]
    [Islem(IslemKategorisi.Kullanici, "Bölüm başkanı değiştirildi")]
    public async Task<IActionResult> BaskanAta(int id, BaskanAtama istek)
    {
        var fakulteId = (await YonetimKapsami.AlAsync(db, User)).FakulteId;
        var bolum = await db.Bolumler.FirstOrDefaultAsync(b => b.Id == id && b.FakulteId == fakulteId);
        if (bolum is null) return NotFound(new { mesaj = "Bölüm bulunamadı." });
        var eskiler = await db.Kullanicilar.Where(k => k.BolumId == id && k.Rol == KullaniciRolu.BolumBaskani).ToListAsync();
        Kullanici? yeni = null;
        if (istek.KullaniciId is { } kid)
        {
            yeni = await db.Kullanicilar.FirstOrDefaultAsync(k => k.Id == kid && k.BolumId == id && k.Aktif
                && (k.Rol == KullaniciRolu.OgretimUyesi || k.Rol == KullaniciRolu.BolumBaskani));
            if (yeni is null) return BadRequest(new { mesaj = "Bölüm başkanı, bölümün aktif öğretim elemanlarından seçilmelidir." });
        }
        var onceki = eskiler.FirstOrDefault(k => k.Aktif)?.TamAd ?? "Başkan yok";
        foreach (var e in eskiler) e.Rol = KullaniciRolu.OgretimUyesi;
        if (yeni is not null) yeni.Rol = KullaniciRolu.BolumBaskani;
        await db.SaveChangesAsync();
        var sonraki = yeni?.TamAd ?? "Başkan yok";
        HttpContext.IslemHedefAdi(bolum.Ad);
        HttpContext.IslemAyrintisi($"{onceki} → {sonraki}");
        HttpContext.IslemDegisimi(onceki, sonraki);
        return Ok(new { mesaj = yeni is null ? $"{bolum.Ad} bölümünün başkanlık görevi boşaltıldı."
            : $"{bolum.Ad} bölümünün başkanı: {yeni.TamAd}. Yetkisi bir sonraki girişinde geçerli olur." });
    }

    /// <summary>
    /// Hesabın bağlanacağı birimi doğrular. Rol, açan veya düzenleyen kişinin yönettiği kademeye aittir; başka rol istenirse reddedilir.
    /// Bir bölümün tek bir aktif başkanı olur.
    /// </summary>
    private async Task<(int? BolumId, int? FakulteId, ActionResult? Hata)> BirimAsync(
        string? rol, int? bolumId, int? fakulteId, Kullanici? mevcut, bool aktif, HesapKapsami kapsam)
    {
        (int?, int?, ActionResult?) Hata(string m) => (null, null, BadRequest(new { mesaj = m }));
        (int?, int?, ActionResult?) Yetkisiz(string m) => (null, null, StatusCode(403, new { mesaj = m }));
        if (!string.IsNullOrWhiteSpace(rol) && !rol.Equals(kapsam.Hedef.ToString(), StringComparison.OrdinalIgnoreCase))
            return Yetkisiz($"Yalnızca {RolAdi(kapsam.Hedef)} hesaplarını yönetebilirsiniz; herkes bir alt kademenin hesaplarından sorumludur.");

        switch (kapsam.Hedef)
        {
            case KullaniciRolu.Dekanlik:
                var fakulte = fakulteId ?? mevcut?.FakulteId;
                return fakulte is null || !await db.Fakulteler.AnyAsync(f => f.Id == fakulte)
                    ? Hata("Dekanlık hesabı için fakülte seçilmelidir.") : (null, fakulte, null);

            case KullaniciRolu.BolumBaskani:
                var bolum = await db.Bolumler.FirstOrDefaultAsync(b => b.Id == (bolumId ?? (mevcut == null ? null : mevcut.BolumId)));
                if (bolum is null) return Hata("Bölüm başkanının bölümü seçilmelidir.");
                if (bolum.FakulteId != kapsam.BirimId) return Yetkisiz(YonetimKapsami.FakulteDisiHatasi);
                var baskan = !aktif ? null : await db.Kullanicilar.FirstOrDefaultAsync(x => x.Rol == KullaniciRolu.BolumBaskani && x.Aktif
                    && x.BolumId == bolum.Id && x.Id != (mevcut == null ? 0 : mevcut.Id));
                return baskan is null ? (bolum.Id, null, null)
                    : Hata($"{bolum.Ad} bölümünün başkanı zaten {baskan.TamAd}. Görevi devretmek için Bölüm Başkanları bölümünü kullanın.");

            default:
                if (bolumId is { } b && b != kapsam.BirimId) return Yetkisiz("Yalnızca kendi bölümünüzün hesaplarını yönetebilirsiniz.");
                return await db.Bolumler.AnyAsync(x => x.Id == kapsam.BirimId) ? (kapsam.BirimId, null, null)
                    : Yetkisiz("Hesap yönetme yetkiniz yok.");
        }
    }

    private async Task BirimleriYukle(Kullanici k)
    {
        await db.Entry(k).Reference(x => x.Bolum).Query().Include(b => b.Fakulte).LoadAsync();
        await db.Entry(k).Reference(x => x.Fakulte).LoadAsync();
    }

    private static string RolAdi(KullaniciRolu r) => r switch
    {
        KullaniciRolu.Admin => "Bilgi İşlem",
        KullaniciRolu.BolumBaskani => "Bölüm Başkanı",
        KullaniciRolu.Dekanlik => "Dekanlık",
        _ => "Öğretim Elemanı",
    };

    private static string? Dogrula(string ad, string soyad, string personelNo)
    {
        if (string.IsNullOrWhiteSpace(ad) || string.IsNullOrWhiteSpace(soyad)) return "Ad ve soyad zorunludur.";
        if (string.IsNullOrWhiteSpace(personelNo) || !personelNo.Trim().All(char.IsDigit))
            return "Personel numarası yalnızca rakamlardan oluşmalıdır.";
        return null;
    }

    private static KullaniciSatiri Satir(Kullanici k) => new(
        k.Id, k.Unvan, k.Ad, k.Soyad, k.TamAd, k.Eposta, k.PersonelNo, k.Rol.ToString(), k.Aktif,
        k.SifreDegistirmeli,
        k.Dersleri.Select(de => new DersOzeti(de.Ders.Id, de.Ders.Kod, de.Ders.Ad, de.Ders.AkademikYil, de.Ders.Donem.ToString()))
            .OrderBy(d => d.Kod).ToList(),
        k.BolumId, k.Bolum?.Ad, k.FakulteId ?? k.Bolum?.FakulteId, k.Fakulte?.Ad ?? k.Bolum?.Fakulte?.Ad);
}
