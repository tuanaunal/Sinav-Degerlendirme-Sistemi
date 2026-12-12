using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Degerlendirme.Raporlama;

namespace Sds.Api.Controllers;

/// <summary>
/// Önceki dönemlerle karşılaştırma: aynı kodlu dersin dönemleri, dönem sonuçları, sınav ortalamaları, öğrenme çıktısı başarıları ve
/// değişen çıktı tanımları. Dersi görebilen herkes (eğitmen, bölüm başkanı, dekanlık) okur; yalnızca toplu sayılar içerir.
/// </summary>
[ApiController]
[Route("api/dersler/{id:int}/karsilastirma")]
[Authorize(Policy = Yetki.Okuyucu)]
public class KarsilastirmaController(SdsDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<KarsilastirmaYaniti>> Getir(int id)
    {
        var gorulebilir = await db.GorulebilirDerslerAsync(User.KullaniciId());
        var ders = await gorulebilir.AsNoTracking().FirstOrDefaultAsync(d => d.Id == id);
        if (ders is null) return NotFound(new { mesaj = "Ders bulunamadı veya bu derse erişim yetkiniz yok." });
        // Bölüm başkanlığı ve dekanlık yalnızca bölüm başkanlığına gönderilmiş dönem raporlarını karşılaştırır
        var erisilebilir = (await BirimErisimi.RaporuAcikDersler(gorulebilir.Where(d => d.Kod == ders.Kod), User.KullaniciId()).Select(d => d.Id).ToListAsync()).ToHashSet();
        var ekip = await db.EgitmenMiAsync(id, User.KullaniciId());
        return await KarsilastirmaServisi.HesaplaAsync(db, ders, erisilebilir, gonderilmeyeniGizle: !ekip);
    }

    /// <summary>Karşılaştırma raporu (PDF, Word veya Excel; varsayılan PDF).</summary>
    [HttpGet("rapor")]
    public async Task<IActionResult> Rapor(int id, string? bicim = null)
    {
        if (RaporBicimleri.Coz(bicim) is not { } b) return BadRequest(new { mesaj = RaporBicimleri.Hata });
        var sonuc = await Getir(id);
        if (sonuc.Value is not { } k) return sonuc.Result!;
        var ders = await db.Dersler.AsNoTracking().Include(d => d.Bolum).ThenInclude(x => x.Fakulte)
            .Include(d => d.Egitmenler).ThenInclude(e => e.Kullanici).FirstAsync(d => d.Id == id);
        var (icerik, mime, ad) = RaporCizici.Ciz(RaporIcerikleri.Karsilastirma(ders, k) with { Imzalar = await RaporImzalari.DersAsync(db, ders) }, b);
        return File(icerik, mime, ad);
    }
}
