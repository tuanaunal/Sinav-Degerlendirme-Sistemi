using Sds.Api.Domain;

namespace Sds.Api.Degerlendirme;

/// <summary>Bir öğrencinin soru puanlarındaki değişiklik (ekranda onaya sunulur).</summary>
public record SoruPuanFarkiSatiri(int SonucId, string OgrenciNo, string AdSoyad, decimal? EskiToplam, decimal? YeniToplam, List<string> Sorular);

/// <summary>Notlar girildikten sonra yeniden yüklenen not dosyası puan değiştiriyorsa döner: gerekçe yazılıp yeniden gönderilmelidir.</summary>
public record NotDosyasiOnayi(string Mesaj, bool GerekceGerekli, List<SoruPuanFarkiSatiri> Degisiklikler);

/// <summary>
/// Soru puanı değişikliklerinin tespiti ve not geçmişine yazılması. Yönerge (öğretim elemanı): "Açık uçlu sorularda her öğrenciye
/// soru soru puan girer; sonradan değiştirdiği bir not için değişikliğin nedenini yazar." Değişiklikten önce puanların anlık görüntüsü
/// alınır, değişiklikten sonra karşılaştırılır; her değişen soru geçmişe ayrı kayıt olarak yazılır (boş soru: puan yok).
/// </summary>
public static class SoruPuanDegisikligi
{
    /// <summary>Ham puanı veya sınava girme durumu değişen öğrenciler (eski/yeni null: sınava girmedi).</summary>
    public static List<SoruPuanFarkiSatiri> ToplamFarklari(IEnumerable<(SinavSonucu Sonuc, decimal? Eski, decimal? Yeni, List<string> Ayrinti)> satirlar) => satirlar
        .Where(x => x.Eski != x.Yeni)
        .OrderBy(x => x.Sonuc.Ogrenci.OgrenciNo)
        .Select(x => new SoruPuanFarkiSatiri(x.Sonuc.Id, x.Sonuc.Ogrenci.OgrenciNo, x.Sonuc.Ogrenci.AdSoyad, x.Eski, x.Yeni,
            x.Eski is null ? ["Sınava girmedi → girdi", .. x.Ayrinti] : x.Yeni is null ? ["Sınava girdi → girmedi"] : x.Ayrinti))
        .ToList();

    public record Goruntu(bool Girdi, decimal Ham, Dictionary<int, decimal?> Puanlar);

    public record SoruFarki(int SoruNo, decimal? Eski, decimal? Yeni);

    public record OgrenciFarki(SinavSonucu Sonuc, Goruntu Eski, List<SoruFarki> Sorular);

    private static decimal? Deger(SoruCevabi c) => c.DogruMu is null && c.Puan == 0 ? null : c.Puan;

    public static Dictionary<int, Goruntu> Al(IEnumerable<SinavSonucu> sonuclar, ICollection<int> soruNolar) =>
        sonuclar.ToDictionary(s => s.Id, s => new Goruntu(s.SinavaGirdi, s.HamPuan,
            soruNolar.ToDictionary(no => no, no => s.SoruCevaplari.FirstOrDefault(c => c.SoruNo == no) is { } c ? Deger(c) : (decimal?)null)));

    /// <summary>Puanı değişen öğrenciler (sınava girme durumu değişenler dahil).</summary>
    public static List<OgrenciFarki> Farklar(Dictionary<int, Goruntu> once, IEnumerable<SinavSonucu> sonuclar, ICollection<int> soruNolar)
    {
        var liste = new List<OgrenciFarki>();
        foreach (var s in sonuclar)
        {
            if (!once.TryGetValue(s.Id, out var e)) continue;
            var sorular = soruNolar.Order().Select(no =>
            {
                var y = s.SinavaGirdi && s.SoruCevaplari.FirstOrDefault(c => c.SoruNo == no) is { } c ? Deger(c) : null;
                var x = e.Girdi ? e.Puanlar[no] : null;
                return new SoruFarki(no, x, y);
            }).Where(f => f.Eski != f.Yeni).ToList();
            if (sorular.Count > 0 || e.Girdi != s.SinavaGirdi) liste.Add(new OgrenciFarki(s, e, sorular));
        }
        return liste;
    }

    private static string P(decimal? d) => d is { } v ? v.ToString("0.##", ResmiFormUretici.Tr) : "boş";

    public static List<SoruPuanFarkiSatiri> Satirlar(IEnumerable<OgrenciFarki> farklar) => farklar
        .OrderBy(f => f.Sonuc.Ogrenci.OgrenciNo)
        .Select(f => new SoruPuanFarkiSatiri(f.Sonuc.Id, f.Sonuc.Ogrenci.OgrenciNo, f.Sonuc.Ogrenci.AdSoyad,
            f.Eski.Girdi ? f.Eski.Ham : null, f.Sonuc.SinavaGirdi ? f.Sonuc.HamPuan : null,
            [.. f.Eski.Girdi != f.Sonuc.SinavaGirdi ? [f.Sonuc.SinavaGirdi ? "Sınava girmedi → girdi" : "Sınava girdi → girmedi"] : Array.Empty<string>(),
             .. f.Sorular.Select(q => $"S{q.SoruNo}: {P(q.Eski)} → {P(q.Yeni)}")]))
        .ToList();

    /// <summary>Her değişen soruyu (ve girme durumu değişikliğini) geçmişe yazar.</summary>
    public static void GecmiseYaz(NotGecmisi gecmis, IEnumerable<OgrenciFarki> farklar, NotDegisiklikTuru tur)
    {
        foreach (var f in farklar)
        {
            if (f.Eski.Girdi != f.Sonuc.SinavaGirdi)
                gecmis.Ekle(f.Sonuc.Ogrenci, tur, f.Eski.Girdi ? f.Eski.Ham : null, f.Sonuc.SinavaGirdi ? f.Sonuc.HamPuan : null, "(toplam)");
            foreach (var q in f.Sorular) gecmis.Ekle(f.Sonuc.Ogrenci, tur, q.Eski, q.Yeni, $"S{q.SoruNo}");
        }
    }
}
