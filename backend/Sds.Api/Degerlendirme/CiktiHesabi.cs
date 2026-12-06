using Sds.Api.Controllers;
using Sds.Api.Domain;

namespace Sds.Api.Degerlendirme;

/// <summary>Çıktı başarısına bir sorunun katkısı: soru puanının çıktıya düşen payı ve öğrencilerin bu paydan ortalama aldığı puan.</summary>
public record CiktiSoruKatkisi(int SoruNo, string Duzey, decimal Pay, decimal SoruPuani, decimal AgirlikliPuan, decimal OrtalamaPuan, decimal? Basari);

/// <summary>Öğrenme çıktısı ve program çıktısı eşikleri (sınavın dersine ait kural sürümünden).</summary>
public record CiktiEsikleri(int CiktiBasariEsigi, int ProgramCiktisiEsigi, int MinimumOgrenci);

/// <summary>Bir öğrencinin bir öğrenme çıktısındaki başarısı.</summary>
public record OgrenciCiktiBasarisi(int SiraNo, string Aciklama, decimal AlinanPuan, decimal ToplamPuan, decimal? Basari, bool Basarili);

/// <summary>
/// Öğrenme çıktısı başarısı. Yönerge: ölçen soru sayısı, toplam puan, başarı oranı, ilişkili öğrenci sayısı; başarının hangi
/// sorulardan nasıl hesaplandığı görülebilir; başarı eşikleri ayarlanabilir; ölçülmeyen çıktılar "Ölçülmedi / Yetersiz veri".
/// Başarı = Σ(öğrencilerin sorudan aldığı puan × pay) / Σ(soru puanı × pay × öğrenci sayısı); pay, sorunun bu çıktıya düşen
/// yüzdesidir (bir sorunun payları toplamı %100), böylece aynı puan iki kez sayılmaz.
/// </summary>
public static class CiktiHesabi
{
    public const string Olculmedi = "Olculmedi";
    public const string YetersizVeri = "YetersizVeri";
    public const string Basarili = "Basarili";
    public const string HedefAltinda = "HedefAltinda";

    public static CiktiEsikleri Esikler(KuralSurumu k) => new(k.CiktiBasariEsigi, k.ProgramCiktisiEsigi, k.CiktiMinimumOgrenci);

    /// <summary>Tüm çıktılar (ölçülmeyenler dâhil) için sınav düzeyinde analiz.</summary>
    public static List<CiktiAnalizi> Hesapla(IReadOnlyList<OgrenmeCiktisi> ciktilar, IReadOnlyList<SoruOgrenmeCiktisi> eslesme,
        IReadOnlyList<SinavSorusu> sorular, IReadOnlyList<SinavSonucu> girenler, CiktiEsikleri esik)
    {
        var soruPuani = sorular.ToDictionary(q => q.SoruNo, q => q.Puan);
        return ciktilar.Select(c =>
        {
            var iliskiler = eslesme.Where(e => e.OgrenmeCiktisiId == c.Id).OrderBy(e => e.SoruNo).ToList();
            var no = iliskiler.Select(e => e.SoruNo).ToList();
            if (iliskiler.Count == 0) return new CiktiAnalizi(c.SiraNo, c.Aciklama, no, null, Olculmedi, 0, 0, []);

            var katkilar = iliskiler.Select(e =>
            {
                var pay = e.Pay / 100;
                var tam = soruPuani.GetValueOrDefault(e.SoruNo);
                var ort = girenler.Count == 0 ? 0 : girenler.Average(g => g.SoruCevaplari.Where(x => x.SoruNo == e.SoruNo).Sum(x => x.Puan)) * pay;
                return new CiktiSoruKatkisi(e.SoruNo, e.Duzey == CiktiDuzeyi.Birincil ? CiktiOnerici.Birincil : CiktiOnerici.Ikincil, e.Pay, tam,
                    Math.Round(tam * pay, 2), Math.Round(ort, 2), tam * pay == 0 ? null : Math.Round(ort * 100 / (tam * pay), 1));
            }).ToList();
            var toplam = iliskiler.Sum(e => soruPuani.GetValueOrDefault(e.SoruNo) * e.Pay / 100);
            var ogrenci = girenler.Count(g => g.SoruCevaplari.Any(x => no.Contains(x.SoruNo)));
            decimal? basari = null;
            if (ogrenci > 0 && toplam > 0)
            {
                var alinan = girenler.Sum(g => iliskiler.Sum(e => g.SoruCevaplari.Where(x => x.SoruNo == e.SoruNo).Sum(x => x.Puan) * e.Pay / 100));
                basari = Math.Round(alinan * 100 / (toplam * girenler.Count), 1);
            }
            var durum = ogrenci == 0 ? Olculmedi : ogrenci < esik.MinimumOgrenci ? YetersizVeri : basari >= esik.CiktiBasariEsigi ? Basarili : HedefAltinda;
            return new CiktiAnalizi(c.SiraNo, c.Aciklama, no, basari, durum, Math.Round(toplam, 2), ogrenci, katkilar);
        }).ToList();
    }

    /// <summary>Program çıktısı hesabına girecek çıktı başarıları: yalnızca yorumlanabilir (yeterli veriyle ölçülmüş) çıktılar.</summary>
    public static Dictionary<int, decimal?> Yorumlanabilir(IEnumerable<CiktiAnalizi> analiz) =>
        analiz.ToDictionary(c => c.SiraNo, c => c.Durum is Basarili or HedefAltinda ? c.BasariOrani : null);

    /// <summary>Bir öğrencinin çıktı başarıları (yalnızca ölçülen çıktılar).</summary>
    public static List<OgrenciCiktiBasarisi> Ogrenci(IReadOnlyList<OgrenmeCiktisi> ciktilar, IReadOnlyList<SoruOgrenmeCiktisi> eslesme,
        IReadOnlyList<SinavSorusu> sorular, SinavSonucu sonuc, CiktiEsikleri esik)
    {
        var soruPuani = sorular.ToDictionary(q => q.SoruNo, q => q.Puan);
        return ciktilar.Select(c =>
        {
            var iliskiler = eslesme.Where(e => e.OgrenmeCiktisiId == c.Id).ToList();
            if (iliskiler.Count == 0) return null;
            var toplam = iliskiler.Sum(e => soruPuani.GetValueOrDefault(e.SoruNo) * e.Pay / 100);
            var alinan = iliskiler.Sum(e => sonuc.SoruCevaplari.Where(x => x.SoruNo == e.SoruNo).Sum(x => x.Puan) * e.Pay / 100);
            decimal? basari = toplam == 0 ? null : Math.Round(alinan * 100 / toplam, 1);
            return new OgrenciCiktiBasarisi(c.SiraNo, c.Aciklama, Math.Round(alinan, 2), Math.Round(toplam, 2), basari, basari >= esik.CiktiBasariEsigi);
        }).Where(x => x is not null).Select(x => x!).ToList();
    }
}
