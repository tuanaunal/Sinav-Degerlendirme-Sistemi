using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Controllers;
using Sds.Api.Data;
using Sds.Api.YapayZeka;

namespace Sds.Api.Degerlendirme;

/// <summary>Kayıtlı dönem yorumunun okunması ve güncel dönem analiziyle yeniden denetlenmesi (ekran, rapor ve gönderim kontrolü aynısını kullanır).</summary>
public static class DonemYorumServisi
{
    /// <summary>Dersin son başarılı dönem yorumu, güncel dönem analiziyle yeniden denetlenmiş; yoksa null.</summary>
    public static async Task<DonemYorumuYaniti?> SonAsync(SdsDbContext db, Domain.Ders ders, int kullaniciId)
    {
        var cagrilar = await db.YzCagrilari.AsNoTracking().Where(c => c.DersId == ders.Id && c.Amac == DonemYorumu.Amac && c.Basarili && c.YanitMetni != null)
            .OrderByDescending(c => c.Id).Take(5).ToListAsync();
        if (cagrilar.Count == 0) return null;
        var (a, onceki, _) = await VeriAsync(db, ders, kullaniciId);
        foreach (var cagri in cagrilar)
        {
            try
            {
                var y = DonemYorumu.Denetle(cagri.YanitMetni!, a, onceki);
                // Yarım kalmış yanıt gösterilmez; ondan önceki tamamlanmış yorum geçerlidir
                if (DegerlendirmeTaslagi.MetinTamMi(y.Yorum))
                    return Yanit(y, cagri.YanitModeli ?? cagri.IstenenModel, cagri.Id, cagri.Tarih, cagri.KullaniciAdi, onceki);
            }
            catch (YzHatasi) { }
        }
        return null;
    }

    public static DonemYorumuYaniti Yanit(DenetlenmisDonemYorumu y, string model, long cagriId, DateTime tarih, string? yazan, OncekiDonemVerisi? onceki) =>
        new(y.Yorum, y.Oneriler, model, cagriId, DateTime.SpecifyKind(tarih, DateTimeKind.Utc), yazan, y.Tutarsizliklar.Count == 0 && y.Oneriler.All(o => o.Tutarli),
            y.Tutarsizliklar, y.DenetlenenSayi, onceki?.DonemAdi);

    /// <summary>Dönem analizi (ekrandakiyle aynı), önceki değerlendirilmiş dönem ve çıktı başarı eşiği.</summary>
    public static async Task<(DonemAnaliziYaniti, OncekiDonemVerisi?, int)> VeriAsync(SdsDbContext db, Domain.Ders ders, int kullaniciId)
    {
        var a = await DonemAnalizServisi.HesaplaAsync(db, ders);
        var gorulebilir = await db.GorulebilirDerslerAsync(kullaniciId);
        var erisilebilir = (await BirimErisimi.RaporuAcikDersler(gorulebilir.Where(d => d.Kod == ders.Kod), kullaniciId).Select(d => d.Id).ToListAsync()).ToHashSet();
        var onceki = DonemYorumu.OncekiDonem(await KarsilastirmaServisi.HesaplaAsync(db, ders, erisilebilir));
        var esik = (await KuralServisi.DersIcinAsync(db, ders)).CiktiBasariEsigi;
        return (a, onceki, esik);
    }
}
