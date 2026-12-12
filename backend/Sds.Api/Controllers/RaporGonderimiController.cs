using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Api.Controllers;

public record RaporHareketiBilgisi(string Durum, string DurumAdi, string? Not, string Kullanici, DateTime Tarih);
public record RaporGonderimBilgisi(
    string Durum, string DurumAdi, DateTime? Tarih, bool Hazir, string? HazirDegilNedeni,
    bool Gonderebilir, bool GeriCekebilir, bool KararVerebilir, string? SonRevizyonNotu, List<RaporHareketiBilgisi> Gecmis);
/// <summary>Incelendi: öğretim elemanının "Raporu inceledim, bu haliyle onaylıyorum" beyanı; göndermek için zorunludur.</summary>
public record RaporIslemIstegi(string? Not, bool Incelendi = false);

/// <summary>
/// Raporların bölüm başkanlığına gönderilmesi. Sınav analiz raporu (sınav başına) ve dönem değerlendirme raporu (ders başına)
/// oluşturulduğu anda bölüm başkanlığına açılmaz: dersin ekibi raporu inceler, onayladığını işaretleyip gönderir; bölüm başkanı onaylar veya gerekçeyle
/// revizyon ister. Gönderilmiş veya onaylanmış raporu etkileyen değişiklikler <see cref="RaporKilidi"/> ile engellenir;
/// ekip değişiklik için gönderimi geri çeker. Her durum değişikliği geçmişe ve işlem kaydına yazılır.
/// </summary>
[ApiController]
[Authorize]
public class RaporGonderimiController(SdsDbContext db) : ControllerBase
{
    // ---------------------------------------------------------------- Sınav analiz raporu
    [HttpGet("api/sinavlar/{id:int}/rapor-gonderimi")]
    public async Task<ActionResult<RaporGonderimBilgisi>> SinavRaporu(int id)
    {
        var sinav = await SinavAsync(id);
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        return await BilgiAsync(sinav.Ders, sinav);
    }

    [HttpPost("api/sinavlar/{id:int}/rapor-gonderimi/gonder")]
    [Islem(IslemKategorisi.Sinav, "Sınav raporu bölüm başkanlığına gönderildi", IslemHedefi.Sinav)]
    public Task<IActionResult> SinavGonder(int id, RaporIslemIstegi? istek) => SinavIslemiAsync(id, "gonder", istek);

    [HttpPost("api/sinavlar/{id:int}/rapor-gonderimi/geri-cek")]
    [Islem(IslemKategorisi.Sinav, "Sınav raporu gönderimi geri çekildi", IslemHedefi.Sinav)]
    public Task<IActionResult> SinavGeriCek(int id, RaporIslemIstegi? istek) => SinavIslemiAsync(id, "geri-cek", istek);

    [HttpPost("api/sinavlar/{id:int}/rapor-gonderimi/revizyon")]
    [Islem(IslemKategorisi.Sinav, "Sınav raporu için revizyon istendi", IslemHedefi.Sinav)]
    public Task<IActionResult> SinavRevizyon(int id, RaporIslemIstegi? istek) => SinavIslemiAsync(id, "revizyon", istek);

    [HttpPost("api/sinavlar/{id:int}/rapor-gonderimi/onayla")]
    [Islem(IslemKategorisi.Sinav, "Sınav raporu onaylandı", IslemHedefi.Sinav)]
    public Task<IActionResult> SinavOnayla(int id, RaporIslemIstegi? istek) => SinavIslemiAsync(id, "onayla", istek);

    // ---------------------------------------------------------------- Dönem değerlendirme raporu
    [HttpGet("api/dersler/{id:int}/donem-raporu-gonderimi")]
    public async Task<ActionResult<RaporGonderimBilgisi>> DonemRaporu(int id)
    {
        var ders = await DersAsync(id);
        if (ders is null) return NotFound(new { mesaj = "Ders bulunamadı." });
        return await BilgiAsync(ders, null);
    }

    [HttpPost("api/dersler/{id:int}/donem-raporu-gonderimi/gonder")]
    [Islem(IslemKategorisi.Ders, "Dönem raporu bölüm başkanlığına gönderildi", IslemHedefi.Ders)]
    public Task<IActionResult> DonemGonder(int id, RaporIslemIstegi? istek) => DonemIslemiAsync(id, "gonder", istek);

    [HttpPost("api/dersler/{id:int}/donem-raporu-gonderimi/geri-cek")]
    [Islem(IslemKategorisi.Ders, "Dönem raporu gönderimi geri çekildi", IslemHedefi.Ders)]
    public Task<IActionResult> DonemGeriCek(int id, RaporIslemIstegi? istek) => DonemIslemiAsync(id, "geri-cek", istek);

    [HttpPost("api/dersler/{id:int}/donem-raporu-gonderimi/revizyon")]
    [Islem(IslemKategorisi.Ders, "Dönem raporu için revizyon istendi", IslemHedefi.Ders)]
    public Task<IActionResult> DonemRevizyon(int id, RaporIslemIstegi? istek) => DonemIslemiAsync(id, "revizyon", istek);

    [HttpPost("api/dersler/{id:int}/donem-raporu-gonderimi/onayla")]
    [Islem(IslemKategorisi.Ders, "Dönem raporu onaylandı", IslemHedefi.Ders)]
    public Task<IActionResult> DonemOnayla(int id, RaporIslemIstegi? istek) => DonemIslemiAsync(id, "onayla", istek);

    // ---------------------------------------------------------------- Göndermeden önceki kontroller
    /// <summary>Sınav raporu gönderilmeden önceki otomatik kontroller; yalnızca dersin ekibi görür, göndermeyi engellemez.</summary>
    [HttpGet("api/sinavlar/{id:int}/rapor-gonderimi/kontrol")]
    public async Task<ActionResult<List<GonderimKontrolSatiri>>> SinavKontrolu(int id)
    {
        var sinav = await SinavAsync(id);
        if (sinav is null || !await db.EgitmenMiAsync(sinav.DersId, User.KullaniciId())) return NotFound(new { mesaj = "Sınav bulunamadı." });
        if (HazirDegilNedeni(sinav.Ders, sinav) is { } neden) return BadRequest(new { mesaj = neden });
        return await GonderimKontrolu.SinavAsync(db, sinav);
    }

    /// <summary>Dönem raporu gönderilmeden önceki otomatik kontroller; yalnızca dersin ekibi görür, göndermeyi engellemez.</summary>
    [HttpGet("api/dersler/{id:int}/donem-raporu-gonderimi/kontrol")]
    public async Task<ActionResult<List<GonderimKontrolSatiri>>> DonemKontrolu(int id)
    {
        var ders = await DersAsync(id);
        if (ders is null || !await db.EgitmenMiAsync(id, User.KullaniciId())) return NotFound(new { mesaj = "Ders bulunamadı." });
        if (HazirDegilNedeni(ders, null) is { } neden) return BadRequest(new { mesaj = neden });
        try { return await GonderimKontrolu.DonemAsync(db, ders, User.KullaniciId()); }
        catch (InvalidOperationException e) when (e.Message == DonemAnalizServisi.AgirlikHatasi) { return BadRequest(new { mesaj = e.Message }); }
    }

    // ---------------------------------------------------------------- Ortak
    public const string IncelemeHatasi = "Raporu göndermeden önce inceleyip onayladığınızı işaretleyin.";

    private async Task<IActionResult> SinavIslemiAsync(int id, string islem, RaporIslemIstegi? istek)
    {
        var sinav = await SinavAsync(id);
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        return await IslemAsync(sinav.Ders, sinav, islem, istek);
    }

    private async Task<IActionResult> DonemIslemiAsync(int id, string islem, RaporIslemIstegi? istek)
    {
        var ders = await DersAsync(id);
        if (ders is null) return NotFound(new { mesaj = "Ders bulunamadı." });
        return await IslemAsync(ders, null, islem, istek);
    }

    private async Task<IActionResult> IslemAsync(Ders ders, Sinav? sinav, string islem, RaporIslemIstegi? istek)
    {
        var yetki = await YetkiAsync(ders);
        var mevcut = sinav?.RaporDurumu ?? ders.DonemRaporDurumu;
        var not = string.IsNullOrWhiteSpace(istek?.Not) ? null : istek.Not.Trim();
        if (not?.Length > 1000) return BadRequest(new { mesaj = "Not en fazla 1000 karakter olabilir." });

        RaporDurumu yeni;
        switch (islem)
        {
            case "gonder":
                if (!yetki.Ekip) return StatusCode(403, new { mesaj = "Raporu yalnızca dersin öğretim elemanları gönderebilir." });
                if (HazirDegilNedeni(ders, sinav) is { } neden) return BadRequest(new { mesaj = neden });
                if (mevcut is not (RaporDurumu.Taslak or RaporDurumu.RevizyonIstendi))
                    return Conflict(new { mesaj = $"Rapor zaten \"{RaporDurumlari.Ad(mevcut)}\" durumunda." });
                if (istek?.Incelendi != true) return BadRequest(new { mesaj = IncelemeHatasi });
                yeni = RaporDurumu.Gonderildi;
                break;
            case "geri-cek":
                if (!yetki.Ekip) return StatusCode(403, new { mesaj = "Gönderimi yalnızca dersin öğretim elemanları geri çekebilir." });
                if (mevcut != RaporDurumu.Gonderildi)
                    return Conflict(new { mesaj = mevcut == RaporDurumu.Onaylandi
                        ? "Onaylanmış rapor geri çekilemez; değişiklik için bölüm başkanından revizyon isteyin."
                        : "Yalnızca gönderilmiş rapor geri çekilebilir." });
                yeni = RaporDurumu.Taslak;
                break;
            case "revizyon":
                if (!yetki.Baskan) return StatusCode(403, new { mesaj = "Revizyonu yalnızca dersin bölüm başkanı isteyebilir." });
                if (mevcut is not (RaporDurumu.Gonderildi or RaporDurumu.Onaylandi))
                    return Conflict(new { mesaj = "Revizyon yalnızca gönderilmiş veya onaylanmış rapor için istenebilir." });
                if (not is null || not.Length < 10) return BadRequest(new { mesaj = "Revizyon gerekçesi en az 10 karakter olmalıdır." });
                yeni = RaporDurumu.RevizyonIstendi;
                break;
            case "onayla":
                if (!yetki.Baskan) return StatusCode(403, new { mesaj = "Raporu yalnızca dersin bölüm başkanı onaylayabilir." });
                if (mevcut != RaporDurumu.Gonderildi) return Conflict(new { mesaj = "Yalnızca gönderilmiş rapor onaylanabilir." });
                yeni = RaporDurumu.Onaylandi;
                break;
            default:
                return NotFound();
        }

        var simdi = DateTime.UtcNow;
        var izlenenDers = await db.Dersler.FirstAsync(d => d.Id == ders.Id);
        if (sinav is not null)
        {
            var izlenen = await db.Sinavlar.FirstAsync(s => s.Id == sinav.Id);
            izlenen.RaporDurumu = yeni;
            izlenen.RaporDurumTarihi = simdi;
        }
        else
        {
            izlenenDers.DonemRaporDurumu = yeni;
            izlenenDers.DonemRaporDurumTarihi = simdi;
        }
        var kullanici = await db.Kullanicilar.AsNoTracking().FirstAsync(k => k.Id == User.KullaniciId());
        db.RaporHareketleri.Add(new RaporHareketi
        {
            DersId = ders.Id, SinavId = sinav?.Id, Durum = yeni, Not = not, KullaniciId = kullanici.Id, KullaniciAdi = kullanici.TamAd, Tarih = simdi,
        });
        await db.SaveChangesAsync();
        HttpContext.IslemAyrintisi($"{RaporDurumlari.Ad(mevcut)} → {RaporDurumlari.Ad(yeni)}{(islem == "gonder" ? "; öğretim elemanı raporu inceleyip onayladı" : "")}{(not is null ? "" : $"; not: {not}")}");
        HttpContext.IslemDegisimi(RaporDurumlari.Ad(mevcut), RaporDurumlari.Ad(yeni));
        if (sinav is null) HttpContext.IslemHedefAdi($"{ders.Kod} {ders.Ad} / Dönem raporu");

        db.ChangeTracker.Clear();
        if (sinav is null) return Ok(await BilgiAsync((await DersAsync(ders.Id))!, null));
        var guncelSinav = (await SinavAsync(sinav.Id))!;
        return Ok(await BilgiAsync(guncelSinav.Ders, guncelSinav));
    }

    private async Task<RaporGonderimBilgisi> BilgiAsync(Ders ders, Sinav? sinav)
    {
        var yetki = await YetkiAsync(ders);
        var durum = sinav?.RaporDurumu ?? ders.DonemRaporDurumu;
        var neden = HazirDegilNedeni(ders, sinav);
        var gecmis = await db.RaporHareketleri.AsNoTracking()
            .Where(h => h.DersId == ders.Id && h.SinavId == (sinav == null ? null : sinav.Id))
            .OrderByDescending(h => h.Tarih).Take(50).ToListAsync();
        var sonRevizyon = durum == RaporDurumu.RevizyonIstendi ? gecmis.FirstOrDefault(h => h.Durum == RaporDurumu.RevizyonIstendi)?.Not : null;
        return new RaporGonderimBilgisi(
            durum.ToString(), RaporDurumlari.Ad(durum), sinav?.RaporDurumTarihi ?? ders.DonemRaporDurumTarihi, neden is null, neden,
            yetki.Ekip && neden is null && (durum is RaporDurumu.Taslak or RaporDurumu.RevizyonIstendi),
            yetki.Ekip && durum == RaporDurumu.Gonderildi,
            yetki.Baskan && (durum is RaporDurumu.Gonderildi or RaporDurumu.Onaylandi),
            sonRevizyon,
            gecmis.Select(h => new RaporHareketiBilgisi(h.Durum.ToString(), RaporDurumlari.Ad(h.Durum), h.Not, h.KullaniciAdi, h.Tarih)).ToList());
    }

    /// <summary>Rapor gönderilmeye hazır değilse nedeni (sınav tamamlanmadı / dönem değerlendirmesi açılmadı).</summary>
    private static string? HazirDegilNedeni(Ders ders, Sinav? sinav)
    {
        if (sinav is not null)
            return sinav.Durum == SinavDurumu.Tamamlandi ? null : "Sınav girişi tamamlanmadan rapor gönderilemez.";
        return DerslerController.DonemDegerlendirmeAcikMi(ders.Sinavlar, ders.Bilesenler)
            ? null : "Dönem değerlendirmesi, vize ve final (veya bütünleme) girilince gönderilebilir.";
    }

    private async Task<(bool Ekip, bool Baskan)> YetkiAsync(Ders ders)
    {
        var id = User.KullaniciId();
        var ekip = await db.EgitmenMiAsync(ders.Id, id);
        var baskan = await db.Kullanicilar.AnyAsync(k => k.Id == id && k.Aktif && k.Rol == KullaniciRolu.BolumBaskani && k.BolumId == ders.BolumId);
        return (ekip, baskan);
    }

    private async Task<Ders?> DersAsync(int id)
    {
        var gorulebilir = await db.GorulebilirDerslerAsync(User.KullaniciId());
        return await gorulebilir.AsNoTracking().Include(d => d.Sinavlar).Include(d => d.Bilesenler).Include(d => d.Egitmenler)
            .FirstOrDefaultAsync(d => d.Id == id);
    }

    private async Task<Sinav?> SinavAsync(int id)
    {
        var gorulebilir = await db.GorulebilirDerslerAsync(User.KullaniciId());
        return await db.Sinavlar.AsNoTracking().Include(s => s.Ders)
            .FirstOrDefaultAsync(s => s.Id == id && gorulebilir.Any(d => d.Id == s.DersId));
    }
}
