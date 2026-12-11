using System.Globalization;
using Sds.Api.Domain;

namespace Sds.Api.Degerlendirme;

/// <summary>Bir grubun bileşeni: GrupIci = grup içindeki yüzdesi, Etkin = dönem notuna yansıyan yüzdesi.</summary>
public record PlanGrupBileseni(DegerlendirmeBileseni Bilesen, decimal GrupIci, decimal Etkin);
public record PlanGrubu(DegerlendirmeGrubu Grup, string Ad, int Agirlik, List<PlanGrupBileseni> Bilesenler);
public record CozulmusPlan(PlanGrubu Ara, PlanGrubu DonemSonu, List<DegerlendirmeBileseni> Bonuslar);

/// <summary>
/// Gruplu değerlendirme planının hesabı. Dönem notu = Σ grup ağırlığı × grup puanı + bonus (en fazla bonus sınırı), 0-100.
/// Grup puanı = Σ bileşen puanı × grup içi ağırlık / Σ grup içi ağırlık. Ağırlıklar grup içinde oranlandığı için eski (grupsuz,
/// doğrudan dönem notuna yüzde verilmiş) planlar da aynı sonucu verir: ara grubun ağırlığı ara bileşenlerin toplamı olur.
/// </summary>
public static class PlanHesabi
{
    public const string AraGrupAdi = "Ara Sınav Grubu";
    public const string DonemSonuGrupAdi = "Dönem Sonu Grubu";
    private static readonly CultureInfo Tr = new("tr-TR");

    public static CozulmusPlan Coz(IReadOnlyList<DegerlendirmeBileseni> plan, int? araGrupAgirligi)
    {
        var ara = plan.Where(b => b.EtkinGrup == DegerlendirmeGrubu.AraSinav).OrderBy(b => b.SiraNo).ToList();
        var son = plan.Where(b => b.EtkinGrup == DegerlendirmeGrubu.DonemSonu).OrderBy(b => b.SiraNo).ToList();
        var bonus = plan.Where(b => b.EtkinGrup == DegerlendirmeGrubu.Bonus).OrderBy(b => b.SiraNo).ToList();
        var araAgirlik = araGrupAgirligi ?? (ara.Count == 0 ? 0 : ara.Sum(b => b.Agirlik));
        return new CozulmusPlan(Grup(DegerlendirmeGrubu.AraSinav, AraGrupAdi, araAgirlik, ara),
            Grup(DegerlendirmeGrubu.DonemSonu, DonemSonuGrupAdi, 100 - araAgirlik, son), bonus);
    }

    private static PlanGrubu Grup(DegerlendirmeGrubu grup, string ad, int agirlik, List<DegerlendirmeBileseni> bilesenler)
    {
        var toplam = bilesenler.Sum(b => b.Agirlik);
        return new PlanGrubu(grup, ad, agirlik, bilesenler.Select(b =>
        {
            // Oranlar yuvarlanmadan tutulur (eski planlarla birebir aynı not); gösterimde yuvarlanır
            var ici = toplam == 0 ? 0 : b.Agirlik * 100m / toplam;
            return new PlanGrupBileseni(b, ici, ici * agirlik / 100m);
        }).ToList());
    }

    /// <summary>Grup puanı (100 üzerinden, yuvarlanmamış): eksik bileşen 0 sayılır. Grubun bileşeni yoksa null.</summary>
    public static decimal? GrupPuani(PlanGrubu g, Func<DegerlendirmeBileseni, decimal?> puan)
    {
        var toplam = g.Bilesenler.Sum(x => x.Bilesen.Agirlik);
        return toplam == 0 ? null : g.Bilesenler.Sum(x => (puan(x.Bilesen) ?? 0) * x.Bilesen.Agirlik) / toplam;
    }

    /// <summary>Öğrencinin bonus puanı: her bonus bileşeninde girilen puan, o bileşenin sınırını aşamaz.</summary>
    public static decimal BonusPuani(CozulmusPlan p, Func<DegerlendirmeBileseni, decimal?> puan) =>
        p.Bonuslar.Sum(b => Math.Clamp(puan(b) ?? 0, 0, b.Agirlik));

    /// <summary>Dönem notu: grupların ağırlıklı toplamı ve bonus; 0 ile 100 arasında.</summary>
    public static decimal DonemNotu(CozulmusPlan p, Func<DegerlendirmeBileseni, decimal?> puan)
    {
        // Eski planlarla aynı sonuç için: grup puanı × grup ağırlığı = Σ puan × ağırlık × (grup ağırlığı / grup içi toplam)
        var ham = Katki(p.Ara, puan) + Katki(p.DonemSonu, puan);
        return Math.Round(Math.Clamp(ham + BonusPuani(p, puan), 0, 100), 2, MidpointRounding.AwayFromZero);
    }

    private static decimal Katki(PlanGrubu g, Func<DegerlendirmeBileseni, decimal?> puan)
    {
        var toplam = g.Bilesenler.Sum(x => x.Bilesen.Agirlik);
        return toplam == 0 ? 0 : g.Bilesenler.Sum(x => (puan(x.Bilesen) ?? 0) * x.Bilesen.Agirlik) * g.Agirlik / (toplam * 100m);
    }

    private static string Yuzde(decimal v) => "%" + v.ToString("0.##", Tr);

    /// <summary>Planın tek satırlık açıklaması (raporlar ve karşılaştırma için)</summary>
    public static string Aciklama(CozulmusPlan p)
    {
        string GrupMetni(PlanGrubu g) => $"{g.Ad} %{g.Agirlik} ({string.Join(", ", g.Bilesenler.Select(b => $"{b.Bilesen.Ad} {Yuzde(b.GrupIci)}"))})";
        var parcalar = new List<string>();
        if (p.Ara.Bilesenler.Count > 0) parcalar.Add(GrupMetni(p.Ara));
        if (p.DonemSonu.Bilesenler.Count > 0) parcalar.Add(GrupMetni(p.DonemSonu));
        parcalar.AddRange(p.Bonuslar.Select(b => $"{b.Ad}: dönem notuna en fazla +{b.Agirlik} puan (not 100'ü geçemez)"));
        return string.Join("; ", parcalar);
    }
}
