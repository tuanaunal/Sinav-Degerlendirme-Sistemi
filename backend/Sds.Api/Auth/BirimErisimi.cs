using Microsoft.EntityFrameworkCore;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Auth;

/// <summary>
/// Hangi kullanıcının hangi dersi görebileceği. Öğretim elemanı yalnızca eğitmeni olduğu dersleri; bölüm başkanı ayrıca
/// bölümündeki tüm dersleri; dekanlık fakültesindeki tüm dersleri görür. Görmek yalnızca okumadır: not girme ve
/// değiştirme her zaman dersin eğitmenine aittir (<see cref="Degerlendirme.SinavErisimi.ErisilebilirSinavAsync"/>).
/// </summary>
public static class BirimErisimi
{
    public static async Task<IQueryable<Ders>> GorulebilirDerslerAsync(this SdsDbContext db, int kullaniciId)
    {
        var k = await db.Kullanicilar.AsNoTracking().Where(x => x.Id == kullaniciId && x.Aktif)
            .Select(x => new { x.Rol, x.BolumId, x.FakulteId }).FirstOrDefaultAsync();
        if (k is null) return db.Dersler.Where(_ => false);

        int? bolum = k.Rol == KullaniciRolu.BolumBaskani ? k.BolumId : null;
        int? fakulte = k.Rol == KullaniciRolu.Dekanlik ? k.FakulteId : null;
        return db.Dersler.Where(d => d.Egitmenler.Any(e => e.KullaniciId == kullaniciId)
                                     || (bolum != null && d.BolumId == bolum)
                                     || (fakulte != null && d.Bolum.FakulteId == fakulte));
    }

    /// <summary>
    /// Kullanıcının görebildiği sınav; değilse null. Dersin ekibi sınavı her zaman görür; bölüm başkanlığı ve dekanlık
    /// (ekipte değilse) sınavın raporunu ancak öğretim elemanı bölüm başkanlığına gönderdikten sonra görür.
    /// </summary>
    public static async Task<Sinav?> GorulebilirSinavAsync(this SdsDbContext db, int sinavId, int kullaniciId)
    {
        var dersler = await db.GorulebilirDerslerAsync(kullaniciId);
        return await db.Sinavlar.FirstOrDefaultAsync(s => s.Id == sinavId && dersler.Any(d => d.Id == s.DersId)
            && (s.Ders.Egitmenler.Any(e => e.KullaniciId == kullaniciId)
                || s.RaporDurumu == RaporDurumu.Gonderildi || s.RaporDurumu == RaporDurumu.Onaylandi));
    }

    /// <summary>Dönem değerlendirme raporu kullanıcıya açık mı: ekip her zaman, birim yöneticileri gönderildikten sonra.</summary>
    public static bool DonemRaporuAcik(Ders ders, int kullaniciId) =>
        ders.Egitmenler.Any(e => e.KullaniciId == kullaniciId) || RaporDurumlari.BirimeAcik(ders.DonemRaporDurumu);

    /// <summary>Dönem raporu kullanıcıya açık dersler (ekipte olduğu veya bölüm başkanlığına gönderilmiş)</summary>
    public static IQueryable<Ders> RaporuAcikDersler(IQueryable<Ders> dersler, int kullaniciId) =>
        dersler.Where(d => d.Egitmenler.Any(e => e.KullaniciId == kullaniciId)
                           || d.DonemRaporDurumu == RaporDurumu.Gonderildi || d.DonemRaporDurumu == RaporDurumu.Onaylandi);

    public const string GonderilmediHatasi = "Bu rapor henüz bölüm başkanlığına gönderilmedi.";

    /// <summary>Kullanıcı bu dersin eğitmeni mi (not girip değiştirebilir mi)?</summary>
    public static Task<bool> EgitmenMiAsync(this SdsDbContext db, int dersId, int kullaniciId) =>
        db.DersEgitmenleri.AnyAsync(e => e.DersId == dersId && e.KullaniciId == kullaniciId);

    /// <summary>Kullanıcı dersin sorumlu öğretim elemanı mı? Ders/sınav silme ve yardımcı yönetimi ona aittir.</summary>
    public static Task<bool> SorumluMuAsync(this SdsDbContext db, int dersId, int kullaniciId) =>
        db.DersEgitmenleri.AnyAsync(e => e.DersId == dersId && e.KullaniciId == kullaniciId && e.Gorev == EgitmenGorevi.Sorumlu);

    public const string SorumluHatasi = "Bu işlem yalnızca dersin sorumlu öğretim elemanı tarafından yapılabilir.";
}
