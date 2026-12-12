using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Degerlendirme;

public record SinavOrtalamasi(string Sinav, decimal? Ortalama, decimal? BasariOrani);

/// <summary>
/// Bir dönemdeki ders kaydının özeti. Degerlendirildi: dönem değerlendirmesi açık (harf notları oluştu). Fark alanları, bir önceki
/// değerlendirilmiş döneme göre yüzde puanı / puan farkıdır. PlanFarkli: değerlendirme planı seçili dönemdekinden farklı.
/// </summary>
public record KarsilastirmaDonemi(
    int DersId, string AkademikYil, string Donem, string DonemAdi, string DonemDurumu, List<string> Egitmenler, bool Secili, bool Degerlendirildi,
    bool Erisilebilir, int? OgrenciSayisi, decimal? Ortalama, decimal? Medyan, decimal? BasariOrani, decimal? OrtalamaKatsayi,
    List<SinavOrtalamasi> Sinavlar, List<HarfSayisi> Harfler, string Plan, bool PlanFarkli, int? KuralSurumNo,
    decimal? OrtalamaFarki, decimal? BasariFarki, bool RaporGonderilmedi = false);

/// <summary>Bir öğrenme çıktısının bir dönemdeki değeri. Tanimsiz: o dönemde bu sıra numaralı çıktı yoktu.</summary>
public record CiktiDegeri(int DersId, decimal? Basari, string? Aciklama, bool TanimDegisti, bool Tanimsiz);

public record CiktiKarsilastirmasi(int SiraNo, string Aciklama, List<CiktiDegeri> Degerler);

public record KarsilastirmaYaniti(
    string DersKodu, string DersAdi, string OgretimTuru, int SeciliDersId, List<KarsilastirmaDonemi> Donemler, List<CiktiKarsilastirmasi> Ciktilar,
    List<string> Notlar);

/// <summary>
/// Önceki dönemlerle karşılaştırma. Yönerge: "önceki dönemlerle karşılaştırma; değişen çıktı tanımları belirtilir". Aynı kodlu ve
/// aynı öğretim türündeki derslerin her dönemi, kendi dönem değerlendirmesinden (ekrandakiyle aynı) özetlenir. Öğrenme çıktıları sıra
/// numarasıyla eşlenir; açıklaması seçili dönemdekinden farklıysa "tanım değişti" olarak işaretlenir. Öğrenci kimliği içermez.
/// </summary>
public static class KarsilastirmaServisi
{
    private static string Normal(string s) => string.Join(' ', s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToLower(ResmiFormUretici.Tr);

    /// <param name="gonderilmeyeniGizle">Bölüm başkanlığı ve dekanlık için: raporu gönderilmemiş dönemin sonuçları hesaplanmaz, yanıta girmez</param>
    public static async Task<KarsilastirmaYaniti> HesaplaAsync(SdsDbContext db, Ders secili, ISet<int> erisilebilir, bool gonderilmeyeniGizle = false)
    {
        var dersler = await db.Dersler.AsNoTracking()
            .Where(d => d.Kod == secili.Kod && d.OgretimTuru == secili.OgretimTuru)
            .Include(d => d.Egitmenler).ThenInclude(e => e.Kullanici).Include(d => d.Sinavlar).Include(d => d.Bilesenler)
            .Include(d => d.OgrenmeCiktilari).Include(d => d.AkademikDonem)
            .AsSplitQuery().ToListAsync();
        dersler = dersler.OrderBy(d => KuralServisi.DonemAnahtari(d.AkademikYil, d.Donem)).ToList();

        var analizler = new Dictionary<int, DonemAnaliziYaniti?>();
        var planlar = new Dictionary<int, string>();
        var gizlenen = new HashSet<int>();
        foreach (var d in dersler)
        {
            DonemAnaliziYaniti? a = null;
            if (DerslerController.DonemDegerlendirmeAcikMi(d.Sinavlar, d.Bilesenler))
            {
                if (gonderilmeyeniGizle && !erisilebilir.Contains(d.Id)) gizlenen.Add(d.Id);
                else
                try { a = await DonemAnalizServisi.HesaplaAsync(db, d); }
                catch (InvalidOperationException) { }
            }
            analizler[d.Id] = a;
            if (d.Bilesenler.Count > 0) planlar[d.Id] = d.AraGrupAgirligi is null
                ? string.Join(", ", d.Bilesenler.OrderBy(b => b.SiraNo).Select(b => $"{b.Ad} %{b.Agirlik}")) // eski (grupsuz) plan
                : PlanHesabi.Aciklama(PlanHesabi.Coz(d.Bilesenler, d.AraGrupAgirligi));
            else
            {
                var k = await KuralServisi.DersIcinAsync(db, d);
                planlar[d.Id] = $"Vize %{k.VizeAgirligi}, Final %{k.FinalAgirligi}";
            }
        }

        var donemler = new List<KarsilastirmaDonemi>();
        DonemAnaliziYaniti? onceki = null;
        foreach (var d in dersler)
        {
            var a = analizler[d.Id];
            decimal? Fark(decimal? simdi, decimal? once) => simdi is { } s && once is { } o ? Math.Round(s - o, 2) : null;
            donemler.Add(new KarsilastirmaDonemi(d.Id, d.AkademikYil, d.Donem.ToString(), KuralServisi.DonemAdi(d.AkademikYil, d.Donem),
                (d.AkademikDonem?.Durum ?? DonemDurumu.Acik).ToString(), d.Egitmenler.OrderBy(e => e.Gorev).Select(e => e.Kullanici.TamAd).ToList(), d.Id == secili.Id, a is not null,
                erisilebilir.Contains(d.Id), a?.Ozet.Toplam, a?.Ozet.AgirlikliOrtalama, a?.Ozet.Medyan, a?.Ozet.BasariOrani, a?.Ozet.OrtalamaKatsayi,
                a?.Sinavlar.Select(s => new SinavOrtalamasi(s.Sinav, s.Ortalama, s.BasariOrani)).ToList() ?? [], a?.HarfDagilimi ?? [],
                planlar[d.Id], planlar[d.Id] != planlar[secili.Id], a?.Genel.KuralSurumNo,
                a is null ? null : Fark(a.Ozet.AgirlikliOrtalama, onceki?.Ozet.AgirlikliOrtalama), a is null ? null : Fark(a.Ozet.BasariOrani, onceki?.Ozet.BasariOrani),
                gizlenen.Contains(d.Id)));
            if (a is not null) onceki = a;
        }

        // Öğrenme çıktıları: seçili dönemin çıktıları esas; diğer dönemlerde olup seçili dönemde olmayanlar da listelenir
        var seciliDers = dersler.First(d => d.Id == secili.Id);
        var siraNolar = dersler.SelectMany(d => d.OgrenmeCiktilari.Select(c => c.SiraNo)).Distinct().Order().ToList();
        var ciktilar = new List<CiktiKarsilastirmasi>();
        var notlar = new List<string>();
        foreach (var no in siraNolar)
        {
            var esas = seciliDers.OgrenmeCiktilari.FirstOrDefault(c => c.SiraNo == no);
            var degerler = new List<CiktiDegeri>();
            foreach (var d in dersler)
            {
                var c = d.OgrenmeCiktilari.FirstOrDefault(x => x.SiraNo == no);
                var degisti = c is not null && esas is not null && d.Id != secili.Id && Normal(c.Aciklama) != Normal(esas.Aciklama);
                degerler.Add(new CiktiDegeri(d.Id, analizler[d.Id]?.Ciktilar.FirstOrDefault(x => x.SiraNo == no)?.DonemBasarisi, c?.Aciklama, degisti, c is null));
                var donemAdi = KuralServisi.DonemAdi(d.AkademikYil, d.Donem);
                if (degisti) notlar.Add($"ÖÇ{no} tanımı {donemAdi} döneminde farklıydı: \"{c!.Aciklama}\".");
                else if (c is null && d.OgrenmeCiktilari.Count > 0) notlar.Add($"ÖÇ{no} {donemAdi} döneminde tanımlı değildi.");
            }
            if (esas is null) notlar.Add($"ÖÇ{no} seçili dönemde ({KuralServisi.DonemAdi(secili.AkademikYil, secili.Donem)}) tanımlı değil; önceki dönemlerde vardı.");
            ciktilar.Add(new CiktiKarsilastirmasi(no, esas?.Aciklama ?? degerler.Last(x => x.Aciklama is not null).Aciklama!, degerler));
        }
        foreach (var d in donemler.Where(x => x.PlanFarkli))
            notlar.Add($"Değerlendirme planı {d.DonemAdi} döneminde farklıydı: {d.Plan}.");

        foreach (var d in donemler.Where(x => x.RaporGonderilmedi))
            notlar.Insert(0, $"{d.DonemAdi} döneminin raporu henüz bölüm başkanlığına gönderilmedi; sonuçları gösterilmiyor.");

        return new KarsilastirmaYaniti(secili.Kod, secili.Ad, secili.OgretimTuru.ToString(), secili.Id, donemler, ciktilar, notlar);
    }
}
