using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Degerlendirme;

/// <summary>
/// Dönem sonu notu ve Dönem Analiz Raporu. Kurallar (Selçuk Üniversitesi Önlisans ve Lisans Eğitim-Öğretim Yönetmeliği):
/// dönem notu = vize × vize ağırlığı + etkin sınav × final ağırlığı; bütünlemeye giren öğrencide etkin sınav bütünlemedir.
/// Dersin değerlendirme planı varsa dönem notu bileşenlerin ağırlıklı toplamıdır (final yerine yine etkin sınav).
/// Etkin sınavdan final alt sınırının altında puan alan veya final/bütünlemeye girmeyen öğrenci FF alır.
/// </summary>
public static class DonemAnalizServisi
{
    public const string AgirlikHatasi = "Notlandırma yönetmeliğinde vize ve final ağırlıklarının toplamı %100 olmalıdır.";

    public static async Task<DonemAnaliziYaniti> HesaplaAsync(SdsDbContext db, Ders ders)
    {
        var ayar = await KuralServisi.DersIcinAsync(db, ders);
        if (ayar.VizeAgirligi + ayar.FinalAgirligi != 100 && !await db.DegerlendirmeBilesenleri.AnyAsync(b => b.DersId == ders.Id))
            throw new InvalidOperationException(AgirlikHatasi);
        var harfler = ayar.Harfler;
        var sinavlar = await db.Sinavlar.AsNoTracking().Where(s => s.DersId == ders.Id && s.TamamlananAdim >= 4)
            .OrderBy(s => s.Tur).ThenBy(s => s.BilesenAdi).ToListAsync();
        var ogretimUyeleri = (await db.DersEgitmenleri.AsNoTracking().Include(e => e.Kullanici).Where(e => e.DersId == ders.Id).ToListAsync())
            .Select(e => e.Kullanici.TamAd).Order().ToList();

        // Öğrencinin her sınavdaki 100'lük puanı (girmediyse null)
        // Vize, final ve bütünleme türe göre; bileşen sınavları (kısa sınav, ödev, proje…) bileşene göre tutulur
        var puanlar = new Dictionary<SinavTuru, Dictionary<int, decimal?>>();
        var bilesenSinavPuanlari = new Dictionary<int, Dictionary<int, decimal?>>();
        var ogrenciler = new Dictionary<int, Ogrenci>();
        foreach (var sinav in sinavlar)
        {
            var sonuclar = await db.SinavSonuclari.AsNoTracking().Include(s => s.Ogrenci).Include(s => s.Eklemeler)
                .Where(s => s.SinavId == sinav.Id).ToListAsync();
            var sinavPuanlari = sonuclar.ToDictionary(s => s.OgrenciId,
                s => s.SinavaGirdi ? Math.Round(s.DuzeltilmisPuan(sinav.MaksimumPuan) * 100 / sinav.MaksimumPuan, 2) : (decimal?)null);
            if (sinav.Tur == SinavTuru.Bilesen) { if (sinav.BilesenId is { } bid) bilesenSinavPuanlari[bid] = sinavPuanlari; }
            else puanlar[sinav.Tur] = sinavPuanlari;
            foreach (var s in sonuclar) ogrenciler.TryAdd(s.OgrenciId, s.Ogrenci);
        }
        decimal? Puan(SinavTuru tur, int ogrenciId) => puanlar.GetValueOrDefault(tur)?.GetValueOrDefault(ogrenciId);
        bool Listede(SinavTuru tur, int ogrenciId) => puanlar.GetValueOrDefault(tur)?.ContainsKey(ogrenciId) == true;

        // Değerlendirme planı: yoksa yönetmelikteki vize/final ağırlıkları; varsa bileşenler (sınav dışı notlar ayrıca girilir)
        var plan = await db.DegerlendirmeBilesenleri.AsNoTracking().Where(b => b.DersId == ders.Id).OrderBy(b => b.SiraNo).ToListAsync();
        var ozelPlan = plan.Count > 0;
        if (!ozelPlan)
            plan =
            [
                new DegerlendirmeBileseni { Tur = BilesenTuru.Vize, Ad = "Vize", Agirlik = 100, SiraNo = 1, Grup = DegerlendirmeGrubu.AraSinav },
                new DegerlendirmeBileseni { Tur = BilesenTuru.Final, Ad = "Final", Agirlik = 100, SiraNo = 2, Grup = DegerlendirmeGrubu.DonemSonu },
            ];
        // Gruplu plan: ara sınav grubu ve dönem sonu grubu (grup içi ağırlıklar) + ayrı bonus
        var cozulmus = PlanHesabi.Coz(plan, ozelPlan ? ders.AraGrupAgirligi : ayar.VizeAgirligi);
        var digerIdler = plan.Where(b => !b.SinavBileseni).Select(b => b.Id).ToList();
        var bilesenNotlari = await db.BilesenNotlari.AsNoTracking().Include(n => n.Ogrenci).Where(n => digerIdler.Contains(n.BilesenId)).ToListAsync();
        foreach (var n in bilesenNotlari) ogrenciler.TryAdd(n.OgrenciId, n.Ogrenci);
        // Bileşenin sınavı girildiyse (not düzenleme adımına kadar) not sınavdan, girilmediyse Excel'den girilen nottan gelir
        decimal? BilesenPuani(int bilesenId, int ogrenciId) => bilesenSinavPuanlari.TryGetValue(bilesenId, out var sp)
            ? sp.GetValueOrDefault(ogrenciId)
            : bilesenNotlari.FirstOrDefault(n => n.BilesenId == bilesenId && n.OgrenciId == ogrenciId)?.Puan;
        var vizeVar = plan.Any(b => b.Tur == BilesenTuru.Vize);

        var ff = harfler.Last();
        var satirlar = ogrenciler.Values.OrderBy(o => o.OgrenciNo).Select(o =>
        {
            var vize = Puan(SinavTuru.Vize, o.Id);
            var final = Puan(SinavTuru.Final, o.Id);
            var but = Puan(SinavTuru.Butunleme, o.Id);
            var (etkinAd, etkin) = but is not null ? ("Bütünleme", but) : final is not null ? ("Final", final) : ((string?)null, (decimal?)null);

            // Bileşenlerin puanı: vize ve final (etkin sınav) sınavdan, diğerleri girilen nottan; eksik olan 0 sayılır
            var bilesenPuanlari = plan.Select(b => new BilesenPuani(b.Ad, b.Tur switch
            {
                BilesenTuru.Vize => vize,
                BilesenTuru.Final => etkin,
                _ => BilesenPuani(b.Id, o.Id),
            })).ToList();
            var puanTablosu = plan.Zip(bilesenPuanlari).ToDictionary(x => x.First, x => x.Second.Puan);
            decimal? PuanOf(DegerlendirmeBileseni b) => puanTablosu.GetValueOrDefault(b);
            var agirlikli = PlanHesabi.DonemNotu(cozulmus, PuanOf);
            decimal? Yuvarla(decimal? v) => v is null ? null : Math.Round(v.Value, 2, MidpointRounding.AwayFromZero);
            var araGrup = Yuvarla(PlanHesabi.GrupPuani(cozulmus.Ara, PuanOf));
            var sonGrup = Yuvarla(PlanHesabi.GrupPuani(cozulmus.DonemSonu, PuanOf));
            decimal? bonus = cozulmus.Bonuslar.Count == 0 ? null : PlanHesabi.BonusPuani(cozulmus, PuanOf);
            // Bonus girilmemişse 0 sayılır, eksik not değildir
            var eksikler = plan.Zip(bilesenPuanlari).Where(x => !x.First.SinavBileseni && x.First.EtkinGrup != DegerlendirmeGrubu.Bonus && x.Second.Puan is null)
                .Select(x => x.First).ToList();
            // Bileşen sınavına girmeyen öğrenci "girmedi", notu hiç girilmeyen bileşen "notu girilmemiş" olarak yazılır
            var girmedi = eksikler.Where(b => bilesenSinavPuanlari.TryGetValue(b.Id, out var sp) && sp.ContainsKey(o.Id)).Select(b => b.Ad).ToList();
            var eksik = eksikler.Select(b => b.Ad).Except(girmedi).ToList();

            HarfNotuAraligi harf;
            string? aciklama = null;
            if (etkin is null)
            {
                harf = ff;
                aciklama = Listede(SinavTuru.Butunleme, o.Id) ? "Final ve bütünlemeye girmedi" : "Finale girmedi";
            }
            else if (etkin < ayar.FinalAltSiniri)
            {
                harf = ff;
                aciklama = $"{etkinAd} puanı alt sınırın ({ayar.FinalAltSiniri}) altında";
            }
            else harf = HarfNotu.Bul(agirlikli, harfler) ?? ff;
            if (vize is null && vizeVar) aciklama = aciklama is null ? "Vizeye girmedi" : $"Vizeye girmedi; {char.ToLower(aciklama[0])}{aciklama[1..]}";
            if (girmedi.Count > 0)
            {
                var metin = $"Girmedi: {string.Join(", ", girmedi)}";
                aciklama = aciklama is null ? metin : $"{aciklama}; {metin}";
            }
            if (eksik.Count > 0)
            {
                var notYok = $"Notu girilmemiş: {string.Join(", ", eksik)}";
                aciklama = aciklama is null ? notYok : $"{aciklama}; {notYok}";
            }

            return new DonemOgrencisi(o.OgrenciNo, o.AdSoyad, vize, final, but, Listede(SinavTuru.Butunleme, o.Id), etkinAd,
                agirlikli, harf.Harf, harf.Durum, aciklama, ozelPlan ? bilesenPuanlari : null,
                ozelPlan ? araGrup : null, ozelPlan ? sonGrup : null, bonus);
        }).ToList();

        var agirliklar = satirlar.Select(s => s.Agirlikli).ToList();
        var istatistik = Istatistik.Hesapla(satirlar.Count, agirliklar);
        int Say(string durum) => satirlar.Count(s => s.Durum == durum);
        var basarisiz = satirlar.Count(s => s.Harf == ff.Harf);
        var ozet = new DonemOzeti(satirlar.Count, istatistik.Ortalama, istatistik.Medyan, istatistik.StandartSapma,
            istatistik.EnDusuk, istatistik.EnYuksek,
            satirlar.Count == 0 ? null : SinavAnalizServisi.Yuzde(satirlar.Count - basarisiz, satirlar.Count),
            Say("Başarılı"), Say("Şartlı Geçer"), basarisiz,
            harfler.Count == 0 ? null : Math.Round(satirlar.Average(s => harfler.First(h => h.Harf == s.Harf).Katsayi), 2));

        // Sınav istatistikleri ve öğrenme çıktıları: her sınavın kendi analizinden
        var sinavIstatistikleri = new List<DonemSinavIstatistigi>();
        var ciktiBasarilari = new Dictionary<int, (string Aciklama, List<CiktiSinavBasarisi> Basarilar)>();
        foreach (var sinav in sinavlar)
        {
            var a = await SinavAnalizServisi.HesaplaAsync(db, sinav);
            var ad = SinavAdi(sinav);
            sinavIstatistikleri.Add(new DonemSinavIstatistigi(ad, a.Genel.Format, sinav.Tarih, sinav.SoruSayisi, a.Ozet.Toplam, a.Ozet.Giren,
                a.Ozet.Ortalama, a.Ozet.Medyan, a.Ozet.StandartSapma, a.Ozet.EnDusuk, a.Ozet.EnYuksek, a.BasariOrani, SinavAnahtari.Yol(sinav)));
            // Bu sınavda ölçülmeyen çıktı dönem tablosuna girmez; yetersiz veriyle ölçülen çıktının başarısı yorumlanmaz
            foreach (var c in a.Ciktilar.Where(c => c.Durum != CiktiHesabi.Olculmedi))
            {
                if (!ciktiBasarilari.TryGetValue(c.SiraNo, out var k)) ciktiBasarilari[c.SiraNo] = k = (c.Aciklama, []);
                k.Basarilar.Add(new CiktiSinavBasarisi(ad, c.Sorular.Count, c.Durum == CiktiHesabi.YetersizVeri ? null : c.BasariOrani));
            }
        }
        var ciktilar = await db.OgrenmeCiktilari.AsNoTracking().Where(c => c.DersId == ders.Id).OrderBy(c => c.SiraNo).ToListAsync();
        var donemCiktilari = ciktilar.Select(c =>
        {
            var b = ciktiBasarilari.TryGetValue(c.SiraNo, out var k) ? k.Basarilar : [];
            var olculen = b.Where(x => x.Basari.HasValue).ToList();
            return new DonemCiktisi(c.SiraNo, c.Aciklama, b, olculen.Count == 0 ? null : Math.Round(olculen.Average(x => x.Basari!.Value), 1));
        }).ToList();

        var harfDagilimi = harfler.Select(h => new HarfSayisi(h.Harf, h.Durum, satirlar.Count(s => s.Harf == h.Harf))).ToList();
        var puanDagilimi = Enumerable.Range(0, 10).Select(i =>
        {
            var alt = i * 10;
            var ust = i == 9 ? 100 : alt + 10;
            return new DagilimAraligi($"{alt}-{ust}", alt, ust, agirliklar.Count(p => p >= alt && (i == 9 ? p <= 100 : p < ust)));
        }).ToList();

        var genel = new DonemGenelBilgi(ders.Kod, ders.Ad, ders.AkademikYil, ders.Donem.ToString(), ders.OgretimTuru.ToString(), ders.Sinif,
            ogretimUyeleri, cozulmus.Ara.Agirlik, cozulmus.DonemSonu.Agirlik,
            ayar.FinalAltSiniri, KuralServisi.GecmeSiniri(ayar),
            cozulmus.Ara.Bilesenler.Concat(cozulmus.DonemSonu.Bilesenler)
                .Select(x => new PlanBileseni(x.Bilesen.Ad, x.Bilesen.Tur.ToString(), x.Bilesen.Agirlik, x.Bilesen.EtkinGrup.ToString(),
                    Math.Round(x.GrupIci, 2), Math.Round(x.Etkin, 2)))
                .Concat(cozulmus.Bonuslar.Select(b => new PlanBileseni(b.Ad, b.Tur.ToString(), b.Agirlik, nameof(DegerlendirmeGrubu.Bonus), 0, 0)))
                .ToList(), ozelPlan,
            ayar.SurumNo, KuralServisi.DonemAdi(ayar.YururlukAkademikYil, ayar.YururlukDonem));
        var programCiktilari = await ProgramCiktisiHesabi.HesaplaAsync(db, ders.Id,
            donemCiktilari.ToDictionary(c => c.SiraNo, c => c.DonemBasarisi), ayar.ProgramCiktisiEsigi);

        return new DonemAnaliziYaniti(genel, ozet, sinavIstatistikleri, harfDagilimi, puanDagilimi, satirlar, donemCiktilari, programCiktilari);
    }

    public static string SinavAdi(Sinav sinav) => SinavAnahtari.Ad(sinav);
}
