using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Controllers;

public record GirisIstegi(string Eposta, string Sifre);
public record SifreDegistirIstegi(string MevcutSifre, string YeniSifre, string YeniSifreTekrar);
public record SifremiUnuttumIstegi(string Eposta);

public record KullaniciBilgisi(
    int Id, string TamAd, string Unvan, string Ad, string Soyad, string Eposta,
    string Rol, bool SifreDegistirmeli, string? Birim = null, bool BolumIzleme = true, int? BolumId = null);
/// <summary>Dekanlığın ekran tercihi: yalnızca Dekanlık İşlemleri (false) veya Bölümleri İzleme ile birlikte (true).</summary>
public record EkranTercihi(bool BolumIzleme);

public record OturumYaniti(string Token, DateTime GecerlilikSonu, KullaniciBilgisi Kullanici);
/// <summary>Giriş ekranı bilgisi: kurumsal kimlik doğrulama açıksa kullanıcılar üniversite şifresiyle girer.</summary>
public record GirisAyarlari(bool KurumsalKimlik, string? AlanAdi);

[ApiController]
[Route("api/auth")]
public class AuthController(SdsDbContext db, TokenServisi tokenServisi, IslemGunlugu gunluk, IKurumsalKimlik kurumsal, KurumsalKimlikAyarlari kurumsalAyar) : ControllerBase
{
    /// <summary>
    /// Kurumsal kimlik açıkken sistem yöneticisi dışındaki kurumsal e-postalı hesaplar şifrelerini kurumun dizin servisinde doğrular.
    /// Sistem yöneticisi, dizin servisine ulaşılamadığında da girebilmek için yerel şifresini kullanır.
    /// </summary>
    private bool KurumsalMi(Kullanici k) => k.Rol != KullaniciRolu.Admin && kurumsal.Kapsar(k.Eposta);

    [HttpGet("giris-ayarlari")]
    [AllowAnonymous]
    public GirisAyarlari GirisAyarlariniAl() => new(kurumsal.Etkin, kurumsal.Etkin ? kurumsalAyar.AlanAdi : null);

    /// <summary>E-posta ve şifre ile giriş. Rolüne göre arayüz farklı sayfaya yönlendirir.</summary>
    [HttpPost("giris")]
    [AllowAnonymous]
    public async Task<ActionResult<OturumYaniti>> Giris(GirisIstegi istek)
    {
        var eposta = (istek.Eposta ?? "").Trim().ToLowerInvariant();
        var k = await db.Kullanicilar.FirstOrDefaultAsync(x => x.Eposta == eposta);
        // Kurumsal hesap: şifre dizin servisinde doğrulanır; hesap (rol, bölüm) yine sistemde tanımlı olmalıdır
        if (k is not null && KurumsalMi(k))
        {
            var sonuc = await kurumsal.DogrulaAsync(k.Eposta, istek.Sifre ?? "", HttpContext.RequestAborted);
            if (sonuc == KurumsalSonuc.Ulasilamadi)
            {
                await gunluk.YazAsync(IslemKategorisi.Oturum, "Kurumsal kimlik servisine ulaşılamadı", k.Eposta, basarili: false, kullanici: k);
                return StatusCode(503, new { mesaj = "Kurumsal kimlik servisine şu anda ulaşılamıyor. Lütfen daha sonra tekrar deneyin." });
            }
            if (sonuc == KurumsalSonuc.Gecersiz)
            {
                await gunluk.YazAsync(IslemKategorisi.Oturum, "Başarısız giriş denemesi", Kisalt(eposta), "Kurumsal şifre hatalı", basarili: false, kullanici: k);
                return Unauthorized(new { mesaj = "E-posta adresi veya şifre hatalı." });
            }
            if (!k.Aktif)
            {
                await gunluk.YazAsync(IslemKategorisi.Oturum, "Pasif hesapla giriş denemesi", k.Eposta, basarili: false, kullanici: k);
                return StatusCode(403, new { mesaj = "Hesabınız pasif durumdadır. Lütfen bağlı olduğunuz birimle (bölüm başkanlığı, dekanlık veya bilgi işlem) görüşün." });
            }
            // Şifre kurumundur; sistemde şifre değiştirme istenmez
            if (k.SifreDegistirmeli) { k.SifreDegistirmeli = false; await db.SaveChangesAsync(); }
            await gunluk.YazAsync(IslemKategorisi.Oturum, "Giriş yapıldı", "Kurumsal kimlik", kullanici: k);
            return await Oturum(k);
        }
        // Başarısız denemeler de kaydedilir (yalnızca yönetici görür); girilen şifre asla kayda yazılmaz
        if (k is null || !BCrypt.Net.BCrypt.Verify(istek.Sifre ?? "", k.SifreHash))
        {
            await gunluk.YazAsync(IslemKategorisi.Oturum, "Başarısız giriş denemesi", Kisalt(eposta),
                k is null ? "Bu e-postayla kayıtlı hesap yok" : "Hatalı şifre", basarili: false, kullanici: k);
            return Unauthorized(new { mesaj = "E-posta adresi veya şifre hatalı." });
        }
        if (!k.Aktif)
        {
            await gunluk.YazAsync(IslemKategorisi.Oturum, "Pasif hesapla giriş denemesi", k.Eposta, basarili: false, kullanici: k);
            return StatusCode(403, new { mesaj = "Hesabınız pasif durumdadır. Lütfen bağlı olduğunuz birimle (bölüm başkanlığı, dekanlık veya bilgi işlem) görüşün." });
        }

        await gunluk.YazAsync(IslemKategorisi.Oturum, "Giriş yapıldı", kullanici: k);
        return await Oturum(k);
    }

    /// <summary>Oturumdaki kullanıcının güncel bilgileri.</summary>
    [HttpGet("ben")]
    [Authorize(Policy = Yetki.GirisYapmis)]
    public async Task<ActionResult<KullaniciBilgisi>> Ben()
    {
        var k = await db.Kullanicilar.FindAsync(User.KullaniciId());
        return k is null ? Unauthorized() : await Bilgi(k);
    }

    /// <summary>Dekanlık, "Bölümleri İzleme" bölümünü kullanıp kullanmayacağını seçer; yalnızca menüyü etkiler, yetkiyi değiştirmez.</summary>
    [HttpPut("ekran-tercihi")]
    [Authorize(Policy = Yetki.DekanlikYonetimi)]
    public async Task<ActionResult<KullaniciBilgisi>> EkranTercihiKaydet(EkranTercihi istek)
    {
        var k = await db.Kullanicilar.FindAsync(User.KullaniciId());
        if (k is null) return Unauthorized();
        k.BolumIzleme = istek.BolumIzleme;
        await db.SaveChangesAsync();
        return await Bilgi(k);
    }

    /// <summary>
    /// Şifre değiştirme. İlk girişte veya şifre sıfırlandıktan sonra zorunludur;
    /// başarılı olunca yeni token döner ve kullanıcı sisteme devam eder.
    /// </summary>
    [HttpPost("sifre-degistir")]
    [Authorize(Policy = Yetki.GirisYapmis)]
    [Islem(IslemKategorisi.Oturum, "Şifre değiştirildi")]
    public async Task<ActionResult<OturumYaniti>> SifreDegistir(SifreDegistirIstegi istek)
    {
        var k = await db.Kullanicilar.FindAsync(User.KullaniciId());
        if (k is null) return Unauthorized();

        if (KurumsalMi(k))
            return BadRequest(new { mesaj = "Şifreniz kurumsal hesabınızın şifresidir; üniversitenin bilgi işlem sistemi üzerinden değiştirin." });
        if (!BCrypt.Net.BCrypt.Verify(istek.MevcutSifre ?? "", k.SifreHash))
            return BadRequest(new { mesaj = "Mevcut şifrenizi yanlış girdiniz." });
        if (istek.YeniSifre != istek.YeniSifreTekrar)
            return BadRequest(new { mesaj = "Yeni şifreler birbiriyle uyuşmuyor." });
        if (SifreKurali.Dogrula(istek.YeniSifre) is { } hata)
            return BadRequest(new { mesaj = hata });
        if (BCrypt.Net.BCrypt.Verify(istek.YeniSifre, k.SifreHash))
            return BadRequest(new { mesaj = "Yeni şifre mevcut şifrenizle aynı olamaz." });

        k.SifreHash = BCrypt.Net.BCrypt.HashPassword(istek.YeniSifre);
        k.SifreDegistirmeli = false;
        await db.SaveChangesAsync();

        return await Oturum(k);
    }

    /// <summary>
    /// Şifre sıfırlama talebi oluşturur; yönetici onaylayınca kullanıcıya yeni bir geçici şifre üretilir.
    /// Hesabın var olup olmadığını belli etmemek için her durumda aynı mesaj döner.
    /// </summary>
    [HttpPost("sifremi-unuttum")]
    [AllowAnonymous]
    public async Task<IActionResult> SifremiUnuttum(SifremiUnuttumIstegi istek)
    {
        var eposta = (istek.Eposta ?? "").Trim().ToLowerInvariant();
        // Kurumsal hesapların şifresi sistemde sıfırlanmaz (hesabın varlığını belli etmeden yönlendirilir)
        if (kurumsal.Kapsar(eposta))
            return Ok(new { mesaj = "Kurumsal hesabınızın şifresini üniversitenin bilgi işlem sistemi üzerinden yenileyin; bu sistem aynı şifreyi kullanır." });
        var k = await db.Kullanicilar.FirstOrDefaultAsync(x => x.Eposta == eposta && x.Aktif);
        if (k is not null && !await db.SifreSifirlamaTalepleri
                .AnyAsync(t => t.KullaniciId == k.Id && t.Durum == TalepDurumu.Bekliyor))
        {
            db.SifreSifirlamaTalepleri.Add(new SifreSifirlamaTalebi { KullaniciId = k.Id });
            await db.SaveChangesAsync();
            await gunluk.YazAsync(IslemKategorisi.Oturum, "Şifre sıfırlama talebi oluşturuldu", k.Eposta, kullanici: k);
        }

        return Ok(new
        {
            mesaj = "Talebiniz bağlı olduğunuz üst birime iletildi (öğretim elemanı: bölüm başkanlığı, bölüm başkanı: dekanlık, " +
                    "dekanlık: bilgi işlem). Onaylanınca size geçici bir şifre iletilecek; " +
                    "bu şifreyle girişte yeni şifre belirlemeniz istenecektir."
        });
    }

    private static string Kisalt(string s) => s.Length <= 150 ? s : s[..150];

    private async Task<OturumYaniti> Oturum(Kullanici k)
    {
        var (token, bitis) = tokenServisi.Olustur(k);
        return new OturumYaniti(token, bitis, await Bilgi(k));
    }

    /// <summary>Birim: bölüm başkanı için bölümü, dekanlık için fakültesi, öğretim elemanı için bölümü (üst bilgide gösterilir).</summary>
    private async Task<KullaniciBilgisi> Bilgi(Kullanici k)
    {
        await db.Entry(k).Reference(x => x.Bolum).LoadAsync();
        await db.Entry(k).Reference(x => x.Fakulte).LoadAsync();
        return new(k.Id, k.TamAd, k.Unvan, k.Ad, k.Soyad, k.Eposta, k.Rol.ToString(), k.SifreDegistirmeli,
            k.Fakulte?.Ad ?? k.Bolum?.Ad, k.BolumIzleme, k.BolumId);
    }
}
