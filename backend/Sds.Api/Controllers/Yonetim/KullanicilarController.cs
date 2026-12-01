using System.Net.Mail;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Controllers.Yonetim;

public record DersOzeti(int Id, string Kod, string Ad, string AkademikYil, string Donem);

public record KullaniciSatiri(
    int Id, string Unvan, string Ad, string Soyad, string TamAd, string Eposta, string PersonelNo,
    string Rol, bool YoneticiYetkisi, bool Aktif, bool SifreDegistirmeli, List<DersOzeti> Dersler,
    int? BolumId = null, string? Bolum = null, int? FakulteId = null, string? Fakulte = null);

/// <summary>Yeni hesap ve yöneticiye bir kez gösterilecek geçici şifresi.</summary>
public record KullaniciEklendi(KullaniciSatiri Kullanici, string GeciciSifre);

/// <summary>
/// Rol: OgretimUyesi (varsayılan, öğretim elemanı), BolumBaskani veya Dekanlik. Öğretim elemanı ve bölüm başkanının
/// bölümü (verilmezse ve tek bölüm varsa o bölüm), dekanlığın fakültesi zorunludur.
/// </summary>
public record KullaniciKaydi(string Unvan, string Ad, string Soyad, string Eposta, string PersonelNo, bool YoneticiYetkisi,
    int? BolumId = null, string? Rol = null, int? FakulteId = null);
/// <summary>Rol, BolumId veya FakulteId verilmezse mevcut değer korunur.</summary>
public record KullaniciGuncelleme(string Unvan, string Ad, string Soyad, string PersonelNo, bool YoneticiYetkisi, bool Aktif,
    int? BolumId = null, string? Rol = null, int? FakulteId = null);

public record DersSatiri(
    int Id, string Kod, string Ad, string AkademikYil, string Donem, string OgretimTuru, int Sinif,
    List<EgitmenOzeti> Egitmenler, string Bolum = "");
/// <summary>Gorev: "Sorumlu" veya "Yardimci".</summary>
public record EgitmenOzeti(int Id, string TamAd, string Gorev = "Sorumlu");
/// <summary>SorumluId verilmezse mevcut sorumlu listede kalıyorsa korunur, yoksa listenin ilki sorumlu olur; diğerleri yardımcıdır.</summary>
public record EgitmenAtama(List<int> KullaniciIdleri, int? SorumluId = null);

/// <summary>Kullanıcı ekleme (öğretim elemanı, bölüm başkanı, dekanlık), yetki verme ve derslere eğitmen atama.</summary>
[ApiController]
[Route("api/yonetim")]
[Authorize(Policy = Yetki.Yonetici)]
public class KullanicilarController(SdsDbContext db) : ControllerBase
{
    /// <summary>Yönetici yetkisi verme/alma yalnızca Admin rolündedir.</summary>
    private bool AdminMi => User.IsInRole(nameof(KullaniciRolu.Admin));

    [HttpGet("kullanicilar")]
    public async Task<List<KullaniciSatiri>> Listele()
    {
        var kullanicilar = await db.Kullanicilar
            .Include(k => k.Bolum).ThenInclude(b => b!.Fakulte)
            .Include(k => k.Fakulte)
            .Include(k => k.Dersleri).ThenInclude(de => de.Ders)
            .OrderBy(k => k.Rol).ThenBy(k => k.Ad).ThenBy(k => k.Soyad)
            .ToListAsync();
        return kullanicilar.Select(Satir).ToList();
    }

    /// <summary>
    /// Yeni öğretim üyesi. Rastgele geçici şifre üretilir ve yalnızca bu yanıtta döner (veritabanında özeti tutulur);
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
        if (istek.YoneticiYetkisi && !AdminMi)
            return StatusCode(403, new { mesaj = "Yönetici yetkisini yalnızca sistem yöneticisi (Admin) verebilir." });
        var (rol, bolumId, fakulteId, rolHatasi) = await RolVeBirim(istek.Rol, istek.BolumId, istek.FakulteId, null);
        if (rolHatasi is not null) return rolHatasi;

        var k = new Kullanici
        {
            Unvan = (istek.Unvan ?? "").Trim(),
            Ad = istek.Ad.Trim(),
            Soyad = istek.Soyad.Trim(),
            Eposta = eposta,
            PersonelNo = istek.PersonelNo.Trim(),
            Rol = rol,
            YoneticiYetkisi = istek.YoneticiYetkisi,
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
        HttpContext.IslemAyrintisi($"{k.Eposta}; Rol: {RolAdi(k.Rol)}; Birim: {k.Fakulte?.Ad ?? k.Bolum?.Ad ?? "-"}" +
                                   (k.YoneticiYetkisi ? "; Yönetici yetkisi" : ""));

        return new KullaniciEklendi(Satir(k), geciciSifre);
    }

    [HttpPut("kullanicilar/{id:int}")]
    [Islem(IslemKategorisi.Kullanici, "Kullanıcı güncellendi")]
    public async Task<ActionResult<KullaniciSatiri>> Guncelle(int id, KullaniciGuncelleme istek)
    {
        var k = await db.Kullanicilar.Include(x => x.Dersleri).ThenInclude(de => de.Ders).FirstOrDefaultAsync(x => x.Id == id);
        if (k is null) return NotFound(new { mesaj = "Kullanıcı bulunamadı." });
        if (k.Rol == KullaniciRolu.Admin)
            return BadRequest(new { mesaj = "Sistem yöneticisi hesabı bu ekrandan düzenlenemez." });
        if (Dogrula(istek.Ad, istek.Soyad, istek.PersonelNo) is { } hata) return BadRequest(new { mesaj = hata });
        if (istek.YoneticiYetkisi != k.YoneticiYetkisi && !AdminMi)
            return StatusCode(403, new { mesaj = "Yönetici yetkisini yalnızca sistem yöneticisi (Admin) verebilir veya alabilir." });
        if (k.Id == User.KullaniciId() && !istek.Aktif)
            return BadRequest(new { mesaj = "Kendi hesabınızı pasif yapamazsınız." });
        var (rol, bolumId, fakulteId, rolHatasi) = await RolVeBirim(istek.Rol, istek.BolumId, istek.FakulteId, k);
        if (rolHatasi is not null) return rolHatasi;

        // Kayıt için önceki hâl: yalnızca değişen alanlar "önce → sonra" olarak yazılır
        await BirimleriYukle(k);
        var once = (k.TamAd, k.PersonelNo, Rol: RolAdi(k.Rol), Birim: k.Fakulte?.Ad ?? k.Bolum?.Ad ?? "-", k.YoneticiYetkisi, k.Aktif);

        k.Unvan = (istek.Unvan ?? "").Trim();
        k.Ad = istek.Ad.Trim();
        k.Soyad = istek.Soyad.Trim();
        k.PersonelNo = istek.PersonelNo.Trim();
        k.YoneticiYetkisi = istek.YoneticiYetkisi;
        k.Aktif = istek.Aktif;
        k.Rol = rol;
        k.BolumId = bolumId;
        k.FakulteId = fakulteId;
        await db.SaveChangesAsync();
        await BirimleriYukle(k);

        string EH(bool b) => b ? "Evet" : "Hayır";
        var farklar = new List<string>();
        void Fark(string ad, string a, string b) { if (a != b) farklar.Add($"{ad}: {a} → {b}"); }
        Fark("Ad", once.TamAd, k.TamAd);
        Fark("Personel no", once.PersonelNo, k.PersonelNo);
        Fark("Rol", once.Rol, RolAdi(k.Rol));
        Fark("Birim", once.Birim, k.Fakulte?.Ad ?? k.Bolum?.Ad ?? "-");
        Fark("Yönetici yetkisi", EH(once.YoneticiYetkisi), EH(k.YoneticiYetkisi));
        Fark("Aktif", EH(once.Aktif), EH(k.Aktif));
        HttpContext.IslemHedefAdi(k.TamAd);
        HttpContext.IslemAyrintisi(farklar.Count == 0 ? "Değişiklik yok" : string.Join("; ", farklar));

        return Satir(k);
    }

    /// <summary>Tüm dersler ve eğitmenleri (eğitmen atama tablosu için).</summary>
    [HttpGet("dersler")]
    public async Task<List<DersSatiri>> Dersler()
    {
        var dersler = await db.Dersler
            .Include(d => d.Bolum)
            .Include(d => d.Egitmenler).ThenInclude(e => e.Kullanici)
            .OrderByDescending(d => d.AkademikYil).ThenBy(d => d.Donem).ThenBy(d => d.Sinif).ThenBy(d => d.Kod)
            .ToListAsync();

        return dersler.Select(d => new DersSatiri(
            d.Id, d.Kod, d.Ad, d.AkademikYil, d.Donem.ToString(), d.OgretimTuru.ToString(), d.Sinif,
            d.Egitmenler.OrderBy(e => e.Gorev).ThenBy(e => e.Kullanici.Ad)
                .Select(e => new EgitmenOzeti(e.KullaniciId, e.Kullanici.TamAd, e.Gorev.ToString())).ToList(),
            d.Bolum.Ad)).ToList();
    }

    /// <summary>Dersin eğitmen listesini verilen öğretim üyeleriyle değiştirir.</summary>
    [HttpPut("dersler/{id:int}/egitmenler")]
    [Islem(IslemKategorisi.Ders, "Eğitmen ataması değiştirildi", IslemHedefi.Ders)]
    public async Task<IActionResult> EgitmenAta(int id, EgitmenAtama istek)
    {
        var ders = await db.Dersler.Include(d => d.Egitmenler).FirstOrDefaultAsync(d => d.Id == id);
        if (ders is null) return NotFound(new { mesaj = "Ders bulunamadı." });

        var idler = (istek.KullaniciIdleri ?? []).Distinct().ToList();
        if (idler.Count == 0) return BadRequest(new { mesaj = "Derse en az bir eğitmen atanmalıdır." });

        var gecerli = await db.Kullanicilar
            .Where(k => idler.Contains(k.Id) && (k.Rol == KullaniciRolu.OgretimUyesi || k.Rol == KullaniciRolu.BolumBaskani))
            .Select(k => k.Id).ToListAsync();
        if (gecerli.Count != idler.Count)
            return BadRequest(new { mesaj = "Derslere yalnızca öğretim elemanları ve bölüm başkanları eğitmen olarak atanabilir." });

        if (istek.SorumluId is { } s && !idler.Contains(s))
            return BadRequest(new { mesaj = "Sorumlu öğretim elemanı eğitmenler arasında olmalıdır." });
        var eskiSorumlu = ders.Egitmenler.FirstOrDefault(e => e.Gorev == EgitmenGorevi.Sorumlu)?.KullaniciId;
        var sorumlu = istek.SorumluId ?? (eskiSorumlu is { } es && idler.Contains(es) ? es : idler[0]);

        ders.Egitmenler.RemoveAll(e => !idler.Contains(e.KullaniciId));
        foreach (var kid in idler.Where(kid => ders.Egitmenler.All(e => e.KullaniciId != kid)))
            ders.Egitmenler.Add(new DersEgitmen { DersId = ders.Id, KullaniciId = kid, Gorev = EgitmenGorevi.Yardimci });
        // Önce herkes yardımcı yapılır, sonra tek sorumlu atanır: veritabanındaki "tek sorumlu" kuralı ara adımda bozulmasın
        // diye iki kayıt, ikisi tek işlemde (transaction)
        await using var islem = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync() : null;
        foreach (var e in ders.Egitmenler) e.Gorev = EgitmenGorevi.Yardimci;
        await db.SaveChangesAsync();
        ders.Egitmenler.Single(e => e.KullaniciId == sorumlu).Gorev = EgitmenGorevi.Sorumlu;
        await db.SaveChangesAsync();
        if (islem is not null) await islem.CommitAsync();

        var adlar = await db.Kullanicilar.Where(k => idler.Contains(k.Id)).ToDictionaryAsync(k => k.Id, k => k.TamAd);
        HttpContext.IslemAyrintisi($"Sorumlu: {adlar[sorumlu]}" +
            (idler.Count > 1 ? $"; Yardımcı: {string.Join(", ", idler.Where(x => x != sorumlu).Select(x => adlar[x]))}" : ""));

        return Ok(new { mesaj = "Eğitmen ataması kaydedildi." });
    }

    /// <summary>
    /// İstenen rolü ve birimini doğrular. Bölüm başkanı ve dekanlık rollerini yalnızca sistem yöneticisi verir veya alır.
    /// Bir bölümün tek bir aktif başkanı olur; dekanlık hesabı ders vermez, fakülteye bağlıdır.
    /// </summary>
    private async Task<(KullaniciRolu Rol, int? BolumId, int? FakulteId, ActionResult? Hata)> RolVeBirim(
        string? rolMetni, int? bolumId, int? fakulteId, Kullanici? mevcut)
    {
        ActionResult Hata(string m) => BadRequest(new { mesaj = m });
        var rol = mevcut?.Rol ?? KullaniciRolu.OgretimUyesi;
        if (!string.IsNullOrWhiteSpace(rolMetni) && (!Enum.TryParse(rolMetni, true, out rol) || !Enum.IsDefined(rol)))
            return (rol, null, null, Hata("Geçersiz rol."));
        if (rol == KullaniciRolu.Admin) return (rol, null, null, Hata("Sistem yöneticisi hesabı bu ekrandan oluşturulamaz."));
        var degisti = mevcut is null ? rol != KullaniciRolu.OgretimUyesi : rol != mevcut.Rol;
        if (degisti && !AdminMi)
            return (rol, null, null, StatusCode(403, new { mesaj = "Bölüm başkanı ve dekanlık rollerini yalnızca sistem yöneticisi (Admin) verebilir veya alabilir." }));

        if (rol == KullaniciRolu.Dekanlik)
        {
            var fakulte = fakulteId ?? mevcut?.FakulteId;
            if (fakulte is null || !await db.Fakulteler.AnyAsync(f => f.Id == fakulte))
                return (rol, null, null, Hata("Dekanlık hesabı için fakülte seçilmelidir."));
            if (mevcut is not null && mevcut.Dersleri.Count > 0)
                return (rol, null, null, Hata("Eğitmeni olduğu dersler varken hesap dekanlık yapılamaz. Önce eğitmen atamalarını değiştirin."));
            return (rol, null, fakulte, null);
        }

        var (bolum, bolumHatasi) = await TanimlarController.BolumSec(db, bolumId, mevcut?.BolumId);
        if (bolumHatasi is not null) return (rol, null, null, Hata(bolumHatasi));
        if (rol == KullaniciRolu.BolumBaskani)
        {
            var mevcutId = mevcut?.Id ?? 0;
            var baskan = await db.Kullanicilar.Include(x => x.Bolum)
                .FirstOrDefaultAsync(x => x.Rol == KullaniciRolu.BolumBaskani && x.Aktif && x.BolumId == bolum && x.Id != mevcutId);
            if (baskan is not null)
                return (rol, null, null, Hata($"{baskan.Bolum!.Ad} bölümünün başkanı zaten {baskan.TamAd}. Önce onun rolünü değiştirin."));
        }
        return (rol, bolum, null, null);
    }

    private async Task BirimleriYukle(Kullanici k)
    {
        await db.Entry(k).Reference(x => x.Bolum).Query().Include(b => b.Fakulte).LoadAsync();
        await db.Entry(k).Reference(x => x.Fakulte).LoadAsync();
    }

    private static string RolAdi(KullaniciRolu r) => r switch
    {
        KullaniciRolu.Admin => "Sistem Yöneticisi",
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
        k.Id, k.Unvan, k.Ad, k.Soyad, k.TamAd, k.Eposta, k.PersonelNo, k.Rol.ToString(), k.YoneticiYetkisi, k.Aktif,
        k.SifreDegistirmeli,
        k.Dersleri.Select(de => new DersOzeti(de.Ders.Id, de.Ders.Kod, de.Ders.Ad, de.Ders.AkademikYil, de.Ders.Donem.ToString()))
            .OrderBy(d => d.Kod).ToList(),
        k.BolumId, k.Bolum?.Ad, k.FakulteId ?? k.Bolum?.FakulteId, k.Fakulte?.Ad ?? k.Bolum?.Fakulte?.Ad);
}
