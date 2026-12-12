using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Api.Controllers.Yonetim;

public record OgrenciKvkkBilgisi(int Id, string OgrenciNo, string AdSoyad, bool Anonim, int SinavSayisi, int BilesenNotuSayisi, int NotDegisikligiSayisi,
    List<string> Dersler);

public record AnonimlestirmeIstegi(string Teyit, string Gerekce);

public record TopluAnonimlestirme(int Yil, string Teyit, string Gerekce);

public record AnonimlestirmeOnizleme(int Yil, int OgrenciSayisi, List<string> ArsivDonemleri);

/// <summary>
/// KVKK araçları (dekanlık, kendi fakültesinin öğrencileri): öğrenci kişisel veri dökümü ve kimlik anonimleştirme. Anonimleştirme geri alınamaz; numara ve
/// ad kopyalandığı tüm kayıtlarda (optik kayıt, sonuç, not geçmişi) değiştirilir, puanlar istatistikler için kalır. Her işlem işlem
/// kaydına yazılır; kayda öğrencinin açık kimliği değil maskeli numarası yazılır.
/// </summary>
[ApiController]
[Route("api/yonetim/kvkk")]
[Authorize(Policy = Yetki.DekanlikYonetimi)]
public class KvkkController(SdsDbContext db, IslemGunlugu gunluk) : ControllerBase
{
    public const string TopluTeyit = "ANONİMLEŞTİR";

    /// <summary>Numarası verilen öğrenci; fakültenin hiçbir dersinde kaydı yoksa bulunamaz.</summary>
    private async Task<Ogrenci?> OgrenciAsync(string ogrenciNo)
    {
        var dersler = (await YonetimKapsami.AlAsync(db, User)).Dersler(db);
        var no = ogrenciNo.Trim();
        return await db.Ogrenciler.AsNoTracking().FirstOrDefaultAsync(x => x.OgrenciNo == no
            && (db.SinavSonuclari.IgnoreQueryFilters().Any(s => s.OgrenciId == x.Id && dersler.Contains(s.Sinav.DersId))
                || db.BilesenNotlari.Any(n => n.OgrenciId == x.Id && dersler.Contains(n.Bilesen.DersId))));
    }

    [HttpGet("ogrenciler/{ogrenciNo}")]
    public async Task<ActionResult<OgrenciKvkkBilgisi>> Ogrenci(string ogrenciNo)
    {
        var o = await OgrenciAsync(ogrenciNo);
        if (o is null) return NotFound(new { mesaj = "Bu numarada öğrenci kaydı yok." });
        var dersler = await db.SinavSonuclari.IgnoreQueryFilters().Where(s => s.OgrenciId == o.Id)
            .Select(s => s.Sinav.Ders.Kod + " " + s.Sinav.Ders.Ad + " (" + s.Sinav.Ders.AkademikYil + ")").Distinct().ToListAsync();
        return new OgrenciKvkkBilgisi(o.Id, o.OgrenciNo, o.AdSoyad, o.AnonimlestirmeTarihi is not null,
            await db.SinavSonuclari.IgnoreQueryFilters().CountAsync(s => s.OgrenciId == o.Id), await db.BilesenNotlari.CountAsync(n => n.OgrenciId == o.Id),
            await db.NotDegisiklikleri.CountAsync(n => n.OgrenciId == o.Id), dersler.Order().ToList());
    }

    /// <summary>Öğrencinin kişisel verilerinin dökümü (Excel); indirme işlem kaydına yazılır.</summary>
    [HttpGet("ogrenciler/{ogrenciNo}/dokum")]
    public async Task<IActionResult> Dokum(string ogrenciNo)
    {
        var o = await OgrenciAsync(ogrenciNo);
        if (o is null) return NotFound(new { mesaj = "Bu numarada öğrenci kaydı yok." });
        var icerik = await KvkkServisi.DokumAsync(db, o);
        await gunluk.YazAsync(IslemKategorisi.Sistem, "Kişisel veri dökümü alındı", KimlikGizleyici.MaskeliNo(o.OgrenciNo));
        return File(icerik, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Kisisel_Veri_Dokumu_{o.OgrenciNo}.xlsx");
    }

    /// <summary>Tek öğrencinin kimliğini anonimleştirir (ör. silme talebi). Teyit olarak öğrenci numarası yeniden yazılmalıdır.</summary>
    [HttpPost("ogrenciler/{ogrenciNo}/anonimlestir")]
    public async Task<IActionResult> Anonimlestir(string ogrenciNo, AnonimlestirmeIstegi istek)
    {
        var o = await OgrenciAsync(ogrenciNo);
        if (o is null) return NotFound(new { mesaj = "Bu numarada öğrenci kaydı yok." });
        if (o.AnonimlestirmeTarihi is not null) return BadRequest(new { mesaj = "Öğrenci zaten anonimleştirilmiş." });
        if (istek.Teyit?.Trim() != o.OgrenciNo) return BadRequest(new { mesaj = "Onaylamak için öğrenci numarasını yeniden yazın." });
        if ((istek.Gerekce?.Trim().Length ?? 0) < 10) return BadRequest(new { mesaj = "Gerekçeyi yazın (en az 10 karakter)." });
        await KvkkServisi.AnonimlestirAsync(db, [o.Id]);
        await gunluk.YazAsync(IslemKategorisi.Sistem, "Öğrenci kimliği anonimleştirildi", KimlikGizleyici.MaskeliNo(o.OgrenciNo),
            $"Gerekçe: {istek.Gerekce!.Trim()}. Yeni kimlik: {KvkkServisi.AnonimNo(o.Id)}");
        return Ok(new { mesaj = $"Öğrenci kimliği anonimleştirildi ({KvkkServisi.AnonimNo(o.Id)}).", yeniNo = KvkkServisi.AnonimNo(o.Id) });
    }

    /// <summary>Saklama süresi dolan öğrenciler: tüm kayıtları arşivlenmiş ve en az <paramref name="yil"/> yıl önceki dönemlerde olanlar.</summary>
    [HttpGet("anonimlestirme-onizleme")]
    public async Task<ActionResult<AnonimlestirmeOnizleme>> Onizleme([FromQuery] int yil = 4)
    {
        if (yil is < 1 or > 50) return BadRequest(new { mesaj = "Saklama süresi 1–50 yıl olmalıdır." });
        var uygun = await KvkkServisi.UygunOgrencilerAsync(db, yil, (await YonetimKapsami.AlAsync(db, User)).FakulteId);
        var donemler = await db.AkademikDonemler.Where(d => d.Durum == DonemDurumu.Arsiv).OrderBy(d => d.AkademikYil).ThenBy(d => d.Donem).ToListAsync();
        return new AnonimlestirmeOnizleme(yil, uygun.Count, donemler.Select(TanimlarController.DonemAdi).ToList());
    }

    [HttpPost("toplu-anonimlestir")]
    public async Task<IActionResult> TopluAnonimlestir(TopluAnonimlestirme istek)
    {
        if (istek.Yil is < 1 or > 50) return BadRequest(new { mesaj = "Saklama süresi 1–50 yıl olmalıdır." });
        if (istek.Teyit?.Trim() != TopluTeyit) return BadRequest(new { mesaj = $"Onaylamak için \"{TopluTeyit}\" yazın." });
        if ((istek.Gerekce?.Trim().Length ?? 0) < 10) return BadRequest(new { mesaj = "Gerekçeyi yazın (en az 10 karakter)." });
        var uygun = await KvkkServisi.UygunOgrencilerAsync(db, istek.Yil, (await YonetimKapsami.AlAsync(db, User)).FakulteId);
        await KvkkServisi.AnonimlestirAsync(db, uygun);
        await gunluk.YazAsync(IslemKategorisi.Sistem, "Toplu öğrenci anonimleştirme", $"{uygun.Count} öğrenci",
            $"Saklama süresi {istek.Yil} yıl. Gerekçe: {istek.Gerekce!.Trim()}");
        return Ok(new { mesaj = $"{uygun.Count} öğrencinin kimliği anonimleştirildi.", sayi = uygun.Count });
    }
}
