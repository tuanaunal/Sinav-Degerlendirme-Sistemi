namespace Sds.Api.Degerlendirme;

/// <summary>
/// Toplu raporlarda öğrenci kimliğini gizler. Yönerge: "Toplu raporlarda öğrenci kimlikleri gizlenir."
/// Öğrenci numarası ilk 3 ve son 2 hanesi dışında yıldızlanır (213301026 → 213****26); ad soyad yerine raporda ilk
/// görülme sırasına göre takma ad verilir ("Öğrenci 001"). Aynı öğrenci aynı raporda hep aynı takma adı alır.
/// </summary>
public class KimlikGizleyici
{
    private readonly Dictionary<string, string> takmaAdlar = new(StringComparer.Ordinal);

    /// <summary>Gizleme kapalıysa (dersin eğitmeninin kendi arşivi için) değerler olduğu gibi döner.</summary>
    public bool Etkin { get; }

    public KimlikGizleyici(bool etkin = true) => Etkin = etkin;

    public string No(string ogrenciNo) => Etkin ? MaskeliNo(ogrenciNo) : ogrenciNo;

    public string Ad(string ogrenciNo, string adSoyad)
    {
        if (!Etkin) return adSoyad;
        if (!takmaAdlar.TryGetValue(ogrenciNo, out var ad))
            takmaAdlar[ogrenciNo] = ad = $"Öğrenci {takmaAdlar.Count + 1:000}";
        return ad;
    }

    public List<Controllers.OgrenciSecenegi> Gizle(List<Controllers.OgrenciSecenegi> l) =>
        l.Select(o => o with { OgrenciNo = No(o.OgrenciNo), AdSoyad = Ad(o.OgrenciNo, o.AdSoyad) }).ToList();

    public List<Controllers.DonemOgrencisi> Gizle(List<Controllers.DonemOgrencisi> l) =>
        l.Select(o => o with { OgrenciNo = No(o.OgrenciNo), AdSoyad = Ad(o.OgrenciNo, o.AdSoyad) }).ToList();

    public static string MaskeliNo(string no) =>
        no.Length <= 5 ? new string('*', no.Length) : no[..3] + new string('*', no.Length - 5) + no[^2..];

    /// <summary>Rapor altına eklenecek not.</summary>
    public string? Aciklama => Etkin
        ? "Öğrenci kimlikleri gizlenmiştir (numara kısmen, ad soyad takma adla). Kimlikli liste yalnızca dersin öğretim elemanınca indirilebilir."
        : null;
}
