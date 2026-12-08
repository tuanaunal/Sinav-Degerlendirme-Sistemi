using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;
using Sds.Api.YapayZeka;

namespace Sds.Api.Controllers;

public record OneriBilgisi(int Id, int Sira, string Tur, string Baslik, string Metin, List<OneriDayanagi> Dayanaklar, bool OgretimElemaniYazdi,
    string? Model, bool Tutarli, string? TutarlilikNotu, string Durum, string? DuzenlenmisMetin, string? KararVeren, DateTime? KararTarihi);

/// <summary>Durum: Kabul, Duzenlendi (Metin ile) veya Reddedildi.</summary>
public record OneriKarari(string Durum, string? Metin);

public record YeniOneri(string Tur, string Baslik, string Metin);

/// <summary>
/// İyileştirme önerileri. Yönerge: yapay zekâ başarı verilerine dayanarak öneri üretir; her öneri ilgili soru, oran ve çıktıyla
/// gerekçelendirilir; öğretim elemanı öneriyi kabul eder, düzenler veya kendi değerlendirmesini yazar; yapay zekâ önerileri
/// gerçek sayısal analizlerle tutarlıdır. Okuma bölüm başkanı ve dekanlığa da açıktır (yalnızca kabul edilmiş öneriler).
/// </summary>
[ApiController]
[Route("api/sinavlar/{id:int}/oneriler")]
[Authorize(Policy = Yetki.Okuyucu)]
public class IyilestirmeController(SdsDbContext db, YzServisi yz) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<OneriBilgisi>>> Listele(int id)
    {
        var sinav = await db.GorulebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        var egitmen = await db.EgitmenMiAsync(sinav.DersId, User.KullaniciId());
        var liste = await db.IyilestirmeOnerileri.AsNoTracking().Where(o => o.SinavId == id)
            .Where(o => egitmen || o.Durum == OneriDurumu.Kabul || o.Durum == OneriDurumu.Duzenlendi)
            .OrderBy(o => o.Sira).ToListAsync();
        return liste.Select(Bilgi).ToList();
    }

    /// <summary>
    /// Yeni öneriler üretir. Karar verilmiş (kabul / düzenlenmiş / reddedilmiş) öneriler korunur; bekleyenlerin yerini yenileri alır.
    /// Yapay zekâya öğrenci kimliği gönderilmez (yalnızca soru ve çıktı istatistikleri).
    /// </summary>
    [HttpPost("uret")]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    [Islem(IslemKategorisi.Sinav, "İyileştirme önerileri üretildi", IslemHedefi.Sinav)]
    public async Task<ActionResult<List<OneriBilgisi>>> Uret(int id, CancellationToken iptal)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        if (sinav.TamamlananAdim < 4) return BadRequest(new { mesaj = "Öneri için sınav girişinin en az not düzenleme adımına kadar tamamlanması gerekir." });

        var analiz = await SinavAnalizServisi.HesaplaAsync(db, sinav);
        var ders = await db.Dersler.AsNoTracking().FirstAsync(d => d.Id == sinav.DersId, iptal);
        var ozet = OneriUretici.VeriOzeti($"Ders: {ders.Kod} {ders.Ad}. Sınav: {SinavAnahtari.Ad(sinav)} ({sinav.Format}).", analiz);
        YzSonucu sonuc;
        try
        {
            sonuc = await yz.CalistirAsync("İyileştirme önerileri", OneriUretici.Talimat, ozet, await KimlikHazirlayici.SinavIcinAsync(db, sinav, iptal), OneriUretici.Sema(),
                ders.Id, sinav.Id, iptal, denemeYaniti: OneriUretici.KuralTabanli(analiz));
        }
        catch (YzHatasi e)
        {
            return BadRequest(new { mesaj = e.Message });
        }
        var taslaklar = OneriUretici.Dogrula(sonuc.Metin, analiz);

        db.IyilestirmeOnerileri.RemoveRange(await db.IyilestirmeOnerileri.Where(o => o.SinavId == id && o.Durum == OneriDurumu.Bekliyor).ToListAsync(iptal));
        var sira = await db.IyilestirmeOnerileri.Where(o => o.SinavId == id && o.Durum != OneriDurumu.Bekliyor).MaxAsync(o => (int?)o.Sira, iptal) ?? 0;
        foreach (var t in taslaklar)
            db.IyilestirmeOnerileri.Add(new IyilestirmeOnerisi
            {
                SinavId = id, Sira = ++sira, Tur = t.Tur, Baslik = t.Baslik, Metin = t.Metin, DayanaklarJson = OneriUretici.JsonDayanaklar(t.Dayanaklar),
                YzCagriId = sonuc.CagriId, Model = sonuc.Model, Tutarli = t.Tutarli, TutarlilikNotu = t.TutarlilikNotu,
            });
        await db.SaveChangesAsync(CancellationToken.None);
        HttpContext.IslemAyrintisi($"{taslaklar.Count} öneri ({taslaklar.Count(t => !t.Tutarli)} tutarsız/gerekçesiz); model {sonuc.Model}, çağrı #{sonuc.CagriId}");
        return await Listele(id);
    }

    /// <summary>Öğretim elemanının kararı: kabul, düzenleyerek kabul (yeni metinle) veya ret.</summary>
    [HttpPut("{oneriId:int}")]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    [Islem(IslemKategorisi.Sinav, "İyileştirme önerisi hakkında karar verildi", IslemHedefi.Sinav)]
    public async Task<ActionResult<OneriBilgisi>> Karar(int id, int oneriId, OneriKarari istek)
    {
        if (await db.ErisilebilirSinavAsync(id, User.KullaniciId()) is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        var o = await db.IyilestirmeOnerileri.FirstOrDefaultAsync(x => x.Id == oneriId && x.SinavId == id);
        if (o is null) return NotFound(new { mesaj = "Öneri bulunamadı." });
        if (!Enum.TryParse<OneriDurumu>(istek.Durum, out var durum) || durum == OneriDurumu.Bekliyor)
            return BadRequest(new { mesaj = "Karar Kabul, Duzenlendi veya Reddedildi olmalıdır." });
        var metin = istek.Metin?.Trim();
        if (durum == OneriDurumu.Duzenlendi && (metin is null || metin.Length < 5))
            return BadRequest(new { mesaj = "Düzenlenmiş öneri metnini yazın (en az 5 karakter)." });
        if (metin is { Length: > 2000 }) return BadRequest(new { mesaj = "Öneri metni en fazla 2000 karakter olabilir." });

        var kullanici = await db.Kullanicilar.AsNoTracking().FirstOrDefaultAsync(k => k.Id == User.KullaniciId());
        o.Durum = durum;
        o.DuzenlenmisMetin = durum == OneriDurumu.Duzenlendi ? metin : null;
        o.KararVeren = kullanici?.TamAd;
        o.KararTarihi = DateTime.UtcNow;
        await db.SaveChangesAsync();
        HttpContext.IslemAyrintisi($"\"{o.Baslik}\": {durum}" + (o.Tutarli ? "" : " (tutarsız işaretli öneri)"));
        return Bilgi(o);
    }

    /// <summary>Öğretim elemanının kendi değerlendirmesi / önerisi (kabul edilmiş sayılır).</summary>
    [HttpPost]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    [Islem(IslemKategorisi.Sinav, "Öğretim elemanı iyileştirme önerisi ekledi", IslemHedefi.Sinav)]
    public async Task<ActionResult<OneriBilgisi>> Ekle(int id, YeniOneri istek)
    {
        if (await db.ErisilebilirSinavAsync(id, User.KullaniciId()) is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        var baslik = istek.Baslik?.Trim() ?? "";
        var metin = istek.Metin?.Trim() ?? "";
        if (baslik.Length is < 3 or > 200 || metin.Length is < 5 or > 2000)
            return BadRequest(new { mesaj = "Başlık 3-200, metin 5-2000 karakter olmalıdır." });
        var kullanici = await db.Kullanicilar.AsNoTracking().FirstOrDefaultAsync(k => k.Id == User.KullaniciId());
        var o = new IyilestirmeOnerisi
        {
            SinavId = id,
            Sira = (await db.IyilestirmeOnerileri.Where(x => x.SinavId == id).MaxAsync(x => (int?)x.Sira) ?? 0) + 1,
            Tur = Enum.TryParse<OneriTuru>(istek.Tur, out var t) ? t : OneriTuru.Genel,
            Baslik = baslik, Metin = metin, OgretimElemaniYazdi = true, Durum = OneriDurumu.Kabul,
            KararVeren = kullanici?.TamAd, KararTarihi = DateTime.UtcNow,
        };
        db.IyilestirmeOnerileri.Add(o);
        await db.SaveChangesAsync();
        HttpContext.IslemAyrintisi(baslik);
        return Bilgi(o);
    }

    [HttpDelete("{oneriId:int}")]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    [Islem(IslemKategorisi.Sinav, "İyileştirme önerisi silindi", IslemHedefi.Sinav)]
    public async Task<IActionResult> Sil(int id, int oneriId)
    {
        if (await db.ErisilebilirSinavAsync(id, User.KullaniciId()) is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        var o = await db.IyilestirmeOnerileri.FirstOrDefaultAsync(x => x.Id == oneriId && x.SinavId == id && x.OgretimElemaniYazdi);
        if (o is null) return NotFound(new { mesaj = "Yalnızca öğretim elemanının kendi eklediği öneri silinebilir; yapay zekâ önerisini reddedebilirsiniz." });
        HttpContext.IslemAyrintisi(o.Baslik);
        db.IyilestirmeOnerileri.Remove(o);
        await db.SaveChangesAsync();
        return NoContent();
    }

    internal static OneriBilgisi Bilgi(IyilestirmeOnerisi o) => new(o.Id, o.Sira, o.Tur.ToString(), o.Baslik, o.Metin, OneriUretici.Dayanaklar(o.DayanaklarJson),
        o.OgretimElemaniYazdi, o.Model, o.Tutarli, o.TutarlilikNotu, o.Durum.ToString(), o.DuzenlenmisMetin, o.KararVeren, o.KararTarihi);
}
