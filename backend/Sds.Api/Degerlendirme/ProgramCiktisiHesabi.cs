using Microsoft.EntityFrameworkCore;
using Sds.Api.Data;

namespace Sds.Api.Degerlendirme;

/// <summary>Bir öğrenme çıktısının program çıktısına katkısı ve o çıktının ölçülen başarısı.</summary>
public record PcKatkisi(int OgrenmeCiktisiNo, int Duzey, decimal? Basari);

/// <summary>
/// Program çıktısı başarısı: katkı veren öğrenme çıktılarının başarılarının katkı düzeyiyle ağırlıklı ortalaması.
/// HedefAltinda: başarı, kural sürümündeki program çıktısı eşiğinin (Esik) altında.
/// </summary>
public record ProgramCiktisiAnalizi(int SiraNo, string Aciklama, decimal? BasariOrani, bool HedefAltinda, List<PcKatkisi> Katkilar, decimal Esik = 50);

public static class ProgramCiktisiHesabi
{
    /// <summary>Kural sürümünde aksi belirtilmedikçe program çıktısı eşiği (%).</summary>
    public const decimal VarsayilanHedef = 50;

    /// <summary>
    /// Dersin Bologna katkı matrisine göre program çıktısı başarılarını hesaplar. Yalnızca bu dersten katkı alan program
    /// çıktıları döner; katkı veren çıktıların hiçbiri ölçülmediyse başarı boştur.
    /// </summary>
    /// <param name="ciktiBasarilari">Öğrenme çıktısı sıra no → ölçülen başarı oranı (%)</param>
    public static async Task<List<ProgramCiktisiAnalizi>> HesaplaAsync(SdsDbContext db, int dersId, IReadOnlyDictionary<int, decimal?> ciktiBasarilari,
        decimal esik = VarsayilanHedef)
    {
        var bolumId = await db.Dersler.Where(d => d.Id == dersId).Select(d => d.BolumId).FirstAsync();
        var programCiktilari = await db.ProgramCiktilari.AsNoTracking().Where(p => p.BolumId == bolumId).OrderBy(p => p.SiraNo).ToListAsync();
        var katkilar = await db.CiktiKatkilari.AsNoTracking().Where(k => k.OgrenmeCiktisi.DersId == dersId)
            .Select(k => new { k.ProgramCiktisiId, OcNo = k.OgrenmeCiktisi.SiraNo, k.Duzey }).ToListAsync();

        var sonuc = new List<ProgramCiktisiAnalizi>();
        foreach (var p in programCiktilari)
        {
            var pk = katkilar.Where(k => k.ProgramCiktisiId == p.Id).OrderBy(k => k.OcNo)
                .Select(k => new PcKatkisi(k.OcNo, k.Duzey, ciktiBasarilari.GetValueOrDefault(k.OcNo))).ToList();
            if (pk.Count == 0) continue;
            var olculen = pk.Where(k => k.Basari.HasValue).ToList();
            decimal? basari = olculen.Count == 0
                ? null
                : Math.Round(olculen.Sum(k => k.Duzey * k.Basari!.Value) / olculen.Sum(k => k.Duzey), 1);
            sonuc.Add(new ProgramCiktisiAnalizi(p.SiraNo, p.Aciklama, basari, basari < esik, pk, esik));
        }
        return sonuc;
    }

    /// <summary>Otomatik değerlendirme metnine eklenecek program çıktısı cümlesi (ölçülen çıktı yoksa null).</summary>
    public static string? Ozet(IReadOnlyCollection<ProgramCiktisiAnalizi> pcler)
    {
        var olculen = pcler.Where(p => p.BasariOrani.HasValue).ToList();
        if (olculen.Count == 0) return null;
        static string Y(decimal d) => d.ToString("0.#", new System.Globalization.CultureInfo("tr-TR"));
        var yuksek = olculen.MaxBy(p => p.BasariOrani)!;
        var dusuk = olculen.MinBy(p => p.BasariOrani)!;
        var metin = olculen.Count == 1
            ? $"Ders, ölçülen tek program çıktısı olan PÇ{yuksek.SiraNo} için %{Y(yuksek.BasariOrani!.Value)} başarı sağlamıştır."
            : $"Program çıktıları açısından en yüksek başarı PÇ{yuksek.SiraNo} (%{Y(yuksek.BasariOrani!.Value)}), en düşük başarı PÇ{dusuk.SiraNo} (%{Y(dusuk.BasariOrani!.Value)}) çıktısındadır.";
        var altinda = olculen.Where(p => p.HedefAltinda).Select(p => $"PÇ{p.SiraNo}").ToList();
        var Hedef = olculen[0].Esik;
        metin += altinda.Count == 0
            ? $" Ölçülen tüm program çıktılarında %{Y(Hedef)} hedefine ulaşılmıştır."
            : $" {string.Join(", ", altinda)} %{Y(Hedef)} hedefinin altında kalmıştır; bu çıktılara katkı veren konuların pekiştirilmesi önerilir.";
        return metin;
    }
}
