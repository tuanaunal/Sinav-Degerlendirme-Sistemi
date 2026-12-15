using Sds.Api.Controllers;
using Sds.Api.Domain;
using static Sds.Api.Degerlendirme.ResmiFormUretici;

namespace Sds.Api.Degerlendirme.Raporlama;

/// <summary>
/// Raporların içeriği. Her rapor ekranın kullandığı analiz yanıtından (SinavAnaliziYaniti, DonemAnaliziYaniti, OnlemBilgisi…)
/// üretilir ve sayılar ekrandaki biçimle (Türkçe, en çok iki ondalık) yazılır.
/// </summary>
public static class RaporIcerikleri
{
    private static string Yuzde(decimal? d) => d is null ? "-" : $"%{Sayi(d)}";
    /// <summary>Katılım: giren / kayıtlı ve oranı, ör. "115 / 120 (%95,8)".</summary>
    public static string Katilim(int giren, int toplam) => toplam == 0 ? "-" : $"{giren} / {toplam} ({Yuzde(SinavAnalizServisi.Yuzde(giren, toplam))})";
    private static string BuyukBasla(string s) => s.Length == 0 ? s : char.ToUpper(s[0], Tr) + s[1..];
    private static string Isaretli(decimal? d) => d is null ? "-" : $"{(d > 0 ? "+" : "")}{Sayi(d)}";

    public static string SinavTuruAdi(string tur) => tur switch { "Vize" => SinavAnahtari.VizeAdi, "Final" => "Final", "Butunleme" => "Bütünleme", _ => tur };

    private static string FormatAdi(string f) => f switch { "CoktanSecmeli" => "Çoktan seçmeli", "AcikUclu" => "Açık uçlu", "Karma" => "Karma", _ => f };

    public static string CiktiDurumu(string durum, int esik) => durum switch
    {
        "Basarili" => $"Başarılı (eşik %{esik})",
        "HedefAltinda" => $"Hedefin altında (eşik %{esik})",
        "YetersizVeri" => "Yetersiz veri",
        "Olculmedi" => "Ölçülmedi",
        _ => durum,
    };

    /// <summary>Puan ve harf dağılımı: yan yana iki grafik ve sayıları.</summary>
    private static List<RaporOgesi> DagilimOgeleri(List<DagilimAraligi> puan, List<HarfSayisi> harf) =>
    [
        new RaporGrafikleri(new("Puan Dağılımı (öğrenci sayısı)", puan.Select(d => (d.Etiket, (decimal)d.Sayi)).ToList()),
            new("Harf Notu Dağılımı (öğrenci sayısı)", harf.Select(h => (h.Harf, (decimal)h.Sayi)).ToList())),
        new RaporTablosu(["PUAN ARALIĞI", .. puan.Select(d => d.Etiket)], [["Öğrenci Sayısı", .. puan.Select(d => d.Sayi.ToString())]], [2, .. puan.Select(_ => 1f)]),
        new RaporTablosu(["HARF NOTU", .. harf.Select(h => h.Harf)],
            [["Durum", .. harf.Select(h => h.Durum)], ["Öğrenci Sayısı", .. harf.Select(h => h.Sayi.ToString())]], [1.7f, .. harf.Select(_ => 1.2f)]),
    ];

    /// <summary>Ölçülen öğrenme (veya program) çıktılarının başarısı; ölçülen çıktı yoksa grafik konmaz.</summary>
    private static List<RaporOgesi> BasariGrafigi(string ad, IEnumerable<(string Etiket, decimal? Deger)> veri, decimal esik)
    {
        var v = veri.Where(x => x.Deger is not null).Select(x => (x.Etiket, x.Deger!.Value)).ToList();
        return v.Count == 0 ? [] : [new RaporGrafikleri(new RaporGrafigi($"{ad} (%) — kesik çizgi: hedef %{Sayi(esik)}", v, true, esik))];
    }

    internal static RaporTablosu CiktiTablosu(List<CiktiAnalizi> ciktilar, int esik) => new(
        ["ÇIKTI", "AÇIKLAMA", "SORULAR", "TOPLAM PUAN", "ÖĞRENCİ SAYISI", "BAŞARI", "DURUM"],
        ciktilar.Select(c => new[]
        {
            $"ÖÇ{c.SiraNo}", c.Aciklama, c.Sorular.Count == 0 ? "-" : string.Join(", ", c.Sorular.Select(s => $"S{s}")),
            Sayi(c.ToplamPuan), c.OgrenciSayisi.ToString(), Yuzde(c.BasariOrani), CiktiDurumu(c.Durum, esik),
        }).ToList(), [0.9f, 5.2f, 1.4f, 1.2f, 1.3f, 1.1f, 2.3f], "Bu derste öğrenme çıktısı tanımlı değil.");

    internal static RaporTablosu ProgramCiktisiTablosu(List<ProgramCiktisiAnalizi> pc) => new(
        ["PÇ", "AÇIKLAMA", "KATKI VEREN ÖÇ (DÜZEY)", "BAŞARI", "DURUM"],
        pc.Select(p => new[]
        {
            $"PÇ{p.SiraNo}", p.Aciklama, string.Join(", ", p.Katkilar.Select(k => $"ÖÇ{k.OgrenmeCiktisiNo} ({k.Duzey})")), Yuzde(p.BasariOrani),
            p.BasariOrani is null ? "Ölçülmedi" : p.HedefAltinda ? $"Hedefin altında (eşik %{Sayi(p.Esik)})" : $"Başarılı (eşik %{Sayi(p.Esik)})",
        }).ToList(), [1, 5, 2.5f, 1, 2]);

    // ------------------------------------------------------------------------------------------------------- Sınav raporu

    /// <summary>
    /// Sınav raporu: sınav bilgileri, özet istatistikler, puan ve harf dağılımı, soru/madde analizi, öğrenme ve program çıktıları,
    /// örnek kâğıtlar, değerlendirme metni ve kabul edilmiş iyileştirme önerileri. Toplu rapordur; öğrenci kimlikleri gizlidir.
    /// </summary>
    public static RaporBelgesi Sinav(Ders ders, SinavAnaliziYaniti a, string degerlendirme, List<IyilestirmeOnerisi> oneriler)
    {
        var tur = a.Genel.SinavAdi is { Length: > 0 } sa ? sa : SinavTuruAdi(a.Genel.Tur);
        var esik = a.Esikler?.CiktiBasariEsigi ?? 50;
        var bolumler = new List<RaporBolumu>
        {
            new("Sınav Bilgileri", [new RaporBilgileri([
                ("Biçim", FormatAdi(a.Genel.Format)),
                ("Sınav Tarihi", a.Genel.Tarih?.ToString("dd.MM.yyyy", Tr) ?? "-"), ("Soru Sayısı", a.Genel.SoruSayisi.ToString()),
                ("Maksimum Puan", Sayi(a.Genel.MaksimumPuan)), ("Kitapçık Sayısı", a.Genel.KitapcikSayisi.ToString()),
                ("Geçme Sınırı", a.GecmeSiniri.ToString()),
            ])]),
            new("Özet İstatistikler", [new RaporBilgileri([
                ("Öğrenci Sayısı", a.Ozet.Toplam.ToString()), ("Sınava Giren", a.Ozet.Giren.ToString()),
                ("Katılım", Katilim(a.Ozet.Giren, a.Ozet.Toplam)),
                ("Ortalama", Sayi(a.Ozet.Ortalama)), ("Medyan", Sayi(a.Ozet.Medyan)),
                ("Standart Sapma", Sayi(a.Ozet.StandartSapma)), ("En Düşük / En Yüksek", $"{Sayi(a.Ozet.EnDusuk)} / {Sayi(a.Ozet.EnYuksek)}"),
                ("Başarı Oranı", Yuzde(a.BasariOrani)),
            ])]),
            new("Puan ve Harf Dağılımı", [
                .. DagilimOgeleri(a.PuanDagilimi, a.HarfDagilimi),
            ]),
            new("Soru Analizi", [
                .. a.Sorular.Count(q => !q.Iptal) < 2 ? new List<RaporOgesi>() :
                    [new RaporGrafikleri(new RaporGrafigi("Soru Başarısı (%)", a.Sorular.Where(q => !q.Iptal).Select(q => ($"S{q.SoruNo}", q.BasariOrani)).ToList(), true))],
                new RaporTablosu(["SORU", "PUAN", "DOĞRU CEVAP", "BAŞARI", "ORT. PUAN", "D / Y / B", "GÜÇLÜK (p)", "AYIRT EDİCİLİK (D)"],
                    a.Sorular.Select(q => new[]
                    {
                        $"S{q.SoruNo}{(q.Klasik ? " (klasik)" : "")}", Sayi(q.Puan), q.Iptal ? "İptal" : q.DogruCevap ?? "-", q.Iptal ? "-" : Yuzde(q.BasariOrani),
                        Sayi(q.OrtalamaPuan), q.Klasik || q.DogruCevap is null ? "-" : $"{q.Dogru} / {q.Yanlis} / {q.Bos}", Sayi(q.Guclik), Sayi(q.AyirtEdicilik),
                    }).ToList()),
                new RaporParagrafi("Başarı: sorudan alınan ortalama puanın soru puanına oranı. Güçlük p büyüdükçe soru kolaylaşır; ayırt edicilik D, üst ve alt %27 grupların farkıdır.", true),
            ]),
        };
        if (SikDagilimi(a) is { } siklar) bolumler.Add(siklar);
        if (PuanDilimleri(a) is { } dilimler) bolumler.Add(dilimler);
        if (a.MaddeAnalizi is { } m)
            bolumler.Add(new("Madde Analizi", m.Yeterli
                ? [new RaporBilgileri([
                    ("Öğrenci Sayısı", m.OgrenciSayisi.ToString()), ("Üst / Alt Grup", $"{m.GrupBuyuklugu} / {m.GrupBuyuklugu} öğrenci"),
                    ("Ortalama Güçlük", Sayi(m.OrtalamaGuclik)), ("Ortalama Ayırt Edicilik", Sayi(m.OrtalamaAyirtEdicilik)),
                    ("Güvenirlik (Cronbach α)", Sayi(m.Guvenirlik)), ("Yorum", m.GuvenirlikYorumu ?? "-"),
                ])]
                : [new RaporParagrafi($"Ayırt edicilik ve güvenirlik için en az {m.MinimumOgrenci} öğrenci gerekir; bu sınava {m.OgrenciSayisi} öğrenci girdi.")]));
        bolumler.Add(new("Öğrenme Çıktıları", [.. BasariGrafigi("Öğrenme Çıktısı Başarısı", a.Ciktilar.Select(c => ($"ÖÇ{c.SiraNo}", c.BasariOrani)), esik), CiktiTablosu(a.Ciktilar, esik),
            new RaporParagrafi($"Çıktı başarısı, çıktıyla ilişkili soruların paylarıyla ağırlıklandırılmış başarısıdır. Yorum için en az {a.Esikler?.MinimumOgrenci ?? 0} öğrenci gerekir.", true)]));
        if (a.ProgramCiktilari is { Count: > 0 } pc) bolumler.Add(new("Program Çıktıları", [ProgramCiktisiTablosu(pc)]));
        if (a.OrnekKagitlar is { Count: > 0 } ok)
            bolumler.Add(new("Örnek Kâğıtlar", [new RaporTablosu(["DÜZEY", "ÖĞRENCİ NO (GİZLENMİŞ)", "PUAN (100 ÜZERİNDEN)"],
                ok.Select(k => new[] { k.Duzey switch { "Yuksek" => "Yüksek başarı", "Orta" => "Orta başarı", _ => "Düşük başarı" }, KimlikGizleyici.MaskeliNo(k.OgrenciNo), Sayi(k.Puan) }).ToList()),
                new RaporParagrafi("En yüksek, medyana en yakın ve en düşük puanlı kâğıtlar. Kâğıtların soru soru dökümü Örnek Kâğıt Raporu'ndadır.", true)]));
        bolumler.Add(new("Sınavın Değerlendirmesi", [new RaporParagrafi(degerlendirme)]));
        bolumler.Add(new("İyileştirme Önerileri", [OneriTablosu(oneriler, false)]));

        return new RaporBelgesi("Sınav Raporu", RaporUstBilgisi.Olustur(ders, tur), bolumler, $"{ders.Kod}_{Ascii(SinavAnahtari.DosyaAdi(tur))}_Sinav_Raporu",
            AltNot: "Toplu rapordur; öğrenci kimlikleri gizlidir. Değerler sistemdeki sınav analiziyle aynıdır.");
    }

    /// <summary>Test sorularında öğrencilerin şık tercihleri. Doğru cevap yıldızla gösterilir, en çok yönelinen yanlış seçenek ayrı sütundadır.</summary>
    private static RaporBolumu? SikDagilimi(SinavAnaliziYaniti a)
    {
        var test = a.Sorular.Where(q => !q.Klasik && q.SikOranlari.Count > 0).ToList();
        if (test.Count == 0) return null;
        var siklar = test.SelectMany(q => q.SikOranlari.Keys).Distinct().OrderBy(k => k.Length == 1 ? 0 : 1).ThenBy(k => k, StringComparer.Ordinal).ToList();
        return new("Şık Dağılımı", [
            new RaporTablosu(["SORU", "DOĞRU CEVAP", .. siklar.Select(k => k.ToUpper(Tr)), "EN ÇOK SEÇİLEN YANLIŞ"],
                test.Select(q =>
                {
                    bool Dogru(string k) => k.Length == 1 && q.DogruCevap?.Contains(k) == true;
                    var yanlis = q.SikOranlari.Where(x => x.Key.Length == 1 && x.Value > 0 && !Dogru(x.Key)).OrderByDescending(x => x.Value).FirstOrDefault();
                    return (string[])[$"S{q.SoruNo}", q.Iptal ? "İptal" : q.DogruCevap ?? "-",
                        .. siklar.Select(k => q.SikOranlari.TryGetValue(k, out var v) ? $"{Yuzde(v)}{(Dogru(k) ? " *" : "")}" : "-"),
                        yanlis.Key is null || q.Iptal ? "-" : $"{yanlis.Key} ({Yuzde(yanlis.Value)})"];
                }).ToList(), [0.8f, 1.1f, .. siklar.Select(_ => 1.1f), 1.8f]),
            new RaporParagrafi("Oranlar, sınava giren öğrencilerin o seçeneği işaretleme yüzdesidir. Yıldız: doğru cevap.", true),
        ]);
    }

    /// <summary>Klasik (açık uçlu) sorularda öğrencilerin, sorunun puanına göre dilimlere dağılımı.</summary>
    private static RaporBolumu? PuanDilimleri(SinavAnaliziYaniti a)
    {
        var sorular = a.Sorular.Where(q => q.PuanDagilimi is { Count: > 0 }).ToList();
        return sorular.Count == 0 ? null : new("Klasik Soruların Puan Dilimleri", [
            new RaporTablosu(["SORU", "PUAN", .. sorular[0].PuanDagilimi!.Select(d => d.Etiket == "0" ? "0 PUAN" : d.Etiket.ToUpper(Tr))],
                sorular.Select(q => (string[])[$"S{q.SoruNo}", Sayi(q.Puan), .. q.PuanDagilimi!.Select(d => d.Sayi.ToString())]).ToList()),
            new RaporParagrafi("Dilimler, öğrencinin o sorudan aldığı puanın sorunun puanına oranıdır; hücreler öğrenci sayısıdır.", true),
        ]);
    }

    internal static RaporTablosu OneriTablosu(List<IyilestirmeOnerisi> oneriler, bool sinavSutunu) => new(
        sinavSutunu ? ["SINAV", "ÖNERİ", "GEREKÇE (ANALİZ VERİSİ)"] : ["NO", "ÖNERİ", "GEREKÇE (ANALİZ VERİSİ)"],
        oneriler.Select((o, i) => new[]
        {
            sinavSutunu ? (o.Sinav is null ? "" : SinavAnahtari.Ad(o.Sinav)) : (i + 1).ToString(), $"{o.Baslik}\n{o.DuzenlenmisMetin ?? o.Metin}",
            string.Join("\n", OneriUretici.Dayanaklar(o.DayanaklarJson).Select(d => BuyukBasla(OneriUretici.DayanakMetni(d)))),
        }).ToList(), [1, 6, 3.4f], OneriYok);

    public const string OneriYok =
        "Kabul edilmiş iyileştirme önerisi yok. Öneriler sınav analizi ekranında sistem tarafından üretilir; öğretim elemanının kabul ettikleri burada listelenir.";
    public const string OnlemYok =
        "Bu ders için henüz önlem kararlaştırılmadı. Önlemler ders sayfasındaki Sürekli İyileştirme bölümünden \"Yeni Önlem\" ile ya da kabul edilmiş önerilerden eklenir.";

    // ------------------------------------------------------------------------------------------------ Öğrenci performans

    /// <summary>Öğrenci performans raporu: bireysel rapordur, kimliklidir (yalnızca dersin öğretim elemanı indirir).</summary>
    /// <summary>Sorunun sonucu: Doğru, Yanlış, Boş, İptal; açık uçlu (puanlı) soruda Tam, Kısmi, Puan yok.</summary>
    private static string SoruSonucu(OgrenciSorusu q, SoruAnalizi? s) =>
        s?.Iptal == true ? "İptal"
        : q.DogruCevap is null ? (q.Puan >= q.MaksPuan ? "Tam" : q.Puan > 0 ? "Kısmi" : "Puan yok")
        : q.DogruMu == true ? "Doğru" : q.Verilen is null ? "Boş" : "Yanlış";

    /// <summary>
    /// Örnek Kâğıt Raporu: seçim kuralı, yüksek/orta/düşük başarı gruplarının özet tablosu ve her kâğıdın soru soru dökümü
    /// (verilen cevap, doğru cevap, sonuç, puan, sınıf başarısı).
    /// </summary>
    public static RaporBelgesi OrnekKagitlar(Ders ders, SinavAnaliziYaniti analiz, OrnekKagitlarYaniti ok)
    {
        var tur = analiz.Genel.SinavAdi is { Length: > 0 } sa ? sa : SinavTuruAdi(analiz.Genel.Tur);
        var sinif = analiz.Sorular.ToDictionary(q => q.SoruNo);
        string Yuzluk(OgrenciAnalizi o) => o.DuzeltilmisPuan is { } dp && ok.MaksimumPuan > 0 ? Sayi(Math.Round(dp * 100 / ok.MaksimumPuan, 1)) : "-";
        string Sayim(OgrenciAnalizi o)
        {
            var sonuclar = o.Sorular.Select(q => SoruSonucu(q, sinif.GetValueOrDefault(q.SoruNo))).ToList();
            var parca = new List<string>();
            foreach (var (k, ad) in new[] { ("Doğru", "D"), ("Yanlış", "Y"), ("Boş", "B"), ("Tam", "Tam"), ("Kısmi", "Kısmi"), ("Puan yok", "0 puan") })
                if (sonuclar.Count(x => x == k) is > 0 and var c) parca.Add($"{ad} {c}");
            return string.Join(" · ", parca);
        }

        var bolumler = new List<RaporBolumu>
        {
            new("Seçim Kuralı", [
                new RaporBilgileri([
                    ("Sınava Giren", ok.Giren.ToString()), ("Grup Başına Kâğıt", ok.Sayi == ok.Istenen ? ok.Sayi.ToString() : $"{ok.Sayi} (istenen {ok.Istenen})"),
                    ("Sınıf Ortalaması", Sayi(analiz.Ozet.Ortalama)), ("Medyan", Sayi(ok.Medyan)),
                ]),
                new RaporParagrafi(string.Join(" ", ok.Gruplar.Select(g => $"{g.Ad}: {g.Kural}."))
                    + " Bir öğrenci yalnızca bir grupta yer alır; puanlar 100 üzerindendir.", true),
            ]),
            new("Özet", [new RaporTablosu(["DÜZEY", "ÖĞRENCİ NO", "AD SOYAD", "KİTAPÇIK", "PUAN", "100 ÜZERİNDEN", "HARF", "SORU SONUÇLARI"],
                ok.Gruplar.SelectMany(g => g.Kagitlar.Select(o => new[]
                {
                    g.Ad, o.OgrenciNo, o.AdSoyad, o.Kitapcik?.ToString() ?? "-", $"{Sayi(o.DuzeltilmisPuan)} / {Sayi(ok.MaksimumPuan)}",
                    Yuzluk(o), o.HarfNotu ?? "-", Sayim(o),
                })).ToList(), [1.4f, 1.3f, 2.1f, 1.3f, 1.2f, 1.6f, 0.8f, 2.1f], "Sınava giren öğrenci yok.")]),
        };
        foreach (var g in ok.Gruplar)
            for (var i = 0; i < g.Kagitlar.Count; i++)
            {
                var o = g.Kagitlar[i];
                bolumler.Add(new($"{g.Ad} {i + 1}: {o.OgrenciNo} {o.AdSoyad}", [
                    new RaporParagrafi($"Kitapçık {o.Kitapcik?.ToString() ?? "-"} · Ham puan {Sayi(o.HamPuan)}"
                        + (o.Eklemeler == 0 ? "" : $" · Eklemeler +{Sayi(o.Eklemeler)}")
                        + $" · Sınav notu {Sayi(o.DuzeltilmisPuan)} / {Sayi(ok.MaksimumPuan)} (100 üzerinden {Yuzluk(o)}) · Harf {o.HarfNotu ?? "-"} · {Sayim(o)}", true),
                    new RaporTablosu(["SORU", "VERİLEN CEVAP", "DOĞRU CEVAP", "SONUÇ", "PUAN", "MAKS.", "SINIF BAŞARISI"],
                        o.Sorular.Select(q =>
                        {
                            var s = sinif.GetValueOrDefault(q.SoruNo);
                            return new[]
                            {
                                $"S{q.SoruNo}", q.DogruCevap is null ? "Açık uçlu" : q.Verilen ?? "Boş", q.DogruCevap ?? "-",
                                SoruSonucu(q, s), Sayi(q.Puan), Sayi(q.MaksPuan), s is null ? "-" : Yuzde(s.BasariOrani),
                            };
                        }).ToList(), [1, 1.4f, 1.4f, 1.2f, 1, 1, 1.4f]),
                ]));
            }
        return new RaporBelgesi("Örnek Kâğıt Raporu", RaporUstBilgisi.Olustur(ders, tur), bolumler,
            $"{ders.Kod}_{Ascii(SinavAnahtari.DosyaAdi(tur))}_Ornek_Kagitlar",
            AltNot: ok.KimlikGizli ? "Öğrenci kimlikleri gizlidir." : "Kimlikli rapordur; kişisel veri içerir, yalnızca ders ekibi ve birim arşivi içindir.");
    }

    public static RaporBelgesi Ogrenci(Ders ders, SinavAnaliziYaniti analiz, OgrenciAnalizi o, decimal maksimumPuan)
    {
        var tur = analiz.Genel.SinavAdi is { Length: > 0 } sa ? sa : SinavTuruAdi(analiz.Genel.Tur);
        var yuzluk = o.DuzeltilmisPuan is { } dp && maksimumPuan > 0 ? dp * 100 / maksimumPuan : 0;
        var sinif = analiz.Sorular.ToDictionary(q => q.SoruNo);
        var esik = analiz.Esikler?.CiktiBasariEsigi ?? 50;

        var sorular = o.Sorular.Select(q =>
        {
            var s = sinif.GetValueOrDefault(q.SoruNo);
            var puanli = q.DogruCevap is null;
            var oran = q.MaksPuan == 0 ? 0 : q.Puan * 100 / q.MaksPuan;
            return new[]
            {
                $"S{q.SoruNo}", puanli ? "-" : q.Verilen ?? "Boş", q.DogruCevap ?? "-",
                SoruSonucu(q, s),
                Sayi(q.Puan), Sayi(q.MaksPuan), s is null ? "-" : Yuzde(s.BasariOrani),
                s is null || s.Iptal ? "" : oran < 50 && s.BasariOrani >= 70 ? "Sınıfın çoğu yaptı; tekrar edilmeli"
                    : oran >= 50 && s.BasariOrani < 30 ? "Sınıfın çoğunun zorlandığı soru" : "",
            };
        }).ToList();

        var bolumler = new List<RaporBolumu>
        {
            new("Öğrenci", [
                new RaporBilgileri([
                    ("Öğrenci No", o.OgrenciNo), ("Ad Soyad", o.AdSoyad), ("Kitapçık", o.Kitapcik?.ToString() ?? "-"),
                    ("Ham Puan", Sayi(o.HamPuan)), ("Eklemeler", o.Eklemeler == 0 ? "-" : $"+{Sayi(o.Eklemeler)}"),
                    ("Sınav Notu", $"{Sayi(o.DuzeltilmisPuan)} / {Sayi(maksimumPuan)}"), ("Harf Notu", o.HarfNotu ?? "-"),
                    ("Sınıf Ortalaması", Sayi(analiz.Ozet.Ortalama)), ("Sınıf Medyanı", Sayi(analiz.Ozet.Medyan)),
                ]),
                new RaporParagrafi($"100 üzerinden {Sayi(Math.Round(yuzluk, 1))} puan; sınıf ortalaması {Sayi(analiz.Ozet.Ortalama)}, {analiz.Ozet.Giren} öğrenci sınava girdi.", true),
            ]),
            new("Sorular", [new RaporTablosu(["SORU", "VERİLEN", "DOĞRU CEVAP", "SONUÇ", "PUAN", "MAKS.", "SINIF BAŞARISI", "DEĞERLENDİRME"], sorular,
                [1, 1, 1.2f, 1, 1, 1, 1.3f, 3])]),
            new("Öğrenme Çıktıları", [new RaporTablosu(["ÇIKTI", "AÇIKLAMA", "ALINAN / ALINABİLECEK", "ÖĞRENCİ", "SINIF", "DURUM"],
                (o.Ciktilar ?? []).Select(c => new[]
                {
                    $"ÖÇ{c.SiraNo}", c.Aciklama, $"{Sayi(c.AlinanPuan)} / {Sayi(c.ToplamPuan)}", Yuzde(c.Basari),
                    Yuzde(analiz.Ciktilar.FirstOrDefault(x => x.SiraNo == c.SiraNo)?.BasariOrani),
                    c.Basarili ? $"Eşiğin üstünde (%{esik})" : $"Eşiğin altında (%{esik})",
                }).ToList(), [1, 5, 2, 1, 1, 2], "Bu sınavda öğrenme çıktısı ilişkilendirilmedi.")]),
        };
        return new RaporBelgesi("Öğrenci Performans Raporu", RaporUstBilgisi.Olustur(ders, tur), bolumler,
            $"{ders.Kod}_{Ascii(SinavAnahtari.DosyaAdi(tur))}_{o.OgrenciNo}_Performans_Raporu",
            AltNot: "Bu rapor yalnızca ilgili öğrenciye ve dersin öğretim elemanına aittir; kişisel veri içerir.");
    }

    // ------------------------------------------------------------------------------------------------- Dönem raporu

    private static RaporBolumu DonemGenel(DonemAnaliziYaniti a) => new("Değerlendirme Planı", [
        new RaporTablosu(["GRUP", "BİLEŞEN", "GRUP İÇİ", "DÖNEM NOTUNA ETKİSİ"],
            (a.Genel.Plan is { Count: > 0 } plan ? plan
                : [new PlanBileseni("Vize", "Vize", 100, "AraSinav", 100, a.Genel.VizeAgirligi), new PlanBileseni("Final", "Final", 100, "DonemSonu", 100, a.Genel.FinalAgirligi)])
            .Select(p => p.Grup == "Bonus"
                ? new[] { "Bonus (ek puan)", p.Ad, "—", $"en fazla +{p.Agirlik} puan" }
                : new[] { p.Grup == "DonemSonu" ? $"Dönem Sonu Grubu (%{a.Genel.FinalAgirligi})" : $"Ara Sınav Grubu (%{a.Genel.VizeAgirligi})", p.Ad, $"%{p.GrupIci:0.##}", $"%{p.Etkin:0.##}" })
            .ToList()),
        new RaporParagrafi($"Final alt sınırı {a.Genel.FinalAltSiniri}, geçme sınırı {a.Genel.GecmeSiniri}. " +
                           (a.Genel.KuralSurumNo > 0 ? $"Notlandırma kural sürümü {a.Genel.KuralSurumNo} ({a.Genel.KuralYururluk})." : ""), true),
    ]);

    /// <summary>Dönem değerlendirme raporu. Öğrenci listesi kimlik gizli değilse yalnızca eğitmen indirebilir (denetim kaydıyla).</summary>
    public static RaporBelgesi Donem(Ders ders, DonemAnaliziYaniti a, bool kimlikGizli, DonemYorumuYaniti? yz = null)
    {
        var o = a.Ozet;
        var bolumler = new List<RaporBolumu>
        {
            DonemGenel(a),
            new("Dönem Özeti", [new RaporBilgileri([
                ("Öğrenci Sayısı", o.Toplam.ToString()), ("Ağırlıklı Ortalama", Sayi(o.AgirlikliOrtalama)),
                ("Medyan", Sayi(o.Medyan)), ("Standart Sapma", Sayi(o.StandartSapma)),
                ("En Düşük / En Yüksek", $"{Sayi(o.EnDusuk)} / {Sayi(o.EnYuksek)}"), ("Başarı Oranı", Yuzde(o.BasariOrani)),
                ("Başarılı / Şartlı / Başarısız", $"{o.Basarili} / {o.SartliGecen} / {o.Basarisiz}"), ("Ortalama Katsayı", Sayi(o.OrtalamaKatsayi)),
            ])]),
            new("Sınav İstatistikleri", [new RaporTablosu(["SINAV", "BİÇİM", "TARİH", "SORU", "KATILIM", "ORTALAMA", "MEDYAN", "S. SAPMA", "MİN / MAKS", "BAŞARI"],
                a.Sinavlar.Select(s => new[]
                {
                    s.Sinav, FormatAdi(s.Format), s.Tarih?.ToString("dd.MM.yyyy", Tr) ?? "-", s.SoruSayisi.ToString(), Katilim(s.Giren, s.Toplam),
                    Sayi(s.Ortalama), Sayi(s.Medyan), Sayi(s.StandartSapma), $"{Sayi(s.EnDusuk)} / {Sayi(s.EnYuksek)}", Yuzde(s.BasariOrani),
                }).ToList())]),
            new("Harf ve Puan Dağılımı", [
                .. DagilimOgeleri(a.PuanDagilimi, a.HarfDagilimi),
            ]),
            new("Öğrenme Çıktıları", [.. DonemCiktiGrafigi(a), DonemCiktiTablosu(a)]),
        };
        if (a.ProgramCiktilari is { Count: > 0 } pc) bolumler.Add(new("Program Çıktıları", [ProgramCiktisiTablosu(pc)]));
        if (yz is not null) bolumler.Add(DonemDegerlendirmesi(yz));

        var bilesenAdlari = a.Ogrenciler.FirstOrDefault(x => x.Bilesenler is { Count: > 0 })?.Bilesenler!.Select(b => b.Ad).ToList();
        string[] basliklar = bilesenAdlari is { Count: > 0 }
            ? ["ÖĞRENCİ NO", "AD SOYAD", .. bilesenAdlari.Select(b => b.ToUpper(Tr)), "AĞIRLIKLI", "HARF", "DURUM"]
            : ["ÖĞRENCİ NO", "AD SOYAD", "VİZE", "FİNAL", "BÜTÜNLEME", "AĞIRLIKLI", "HARF", "DURUM"];
        bolumler.Add(new("Öğrenci Sonuçları", [
            new RaporTablosu(basliklar, a.Ogrenciler.Select(s => bilesenAdlari is { Count: > 0 }
                ? [s.OgrenciNo, s.AdSoyad, .. bilesenAdlari.Select(b => Sayi(s.Bilesenler?.FirstOrDefault(x => x.Ad == b)?.Puan)), Sayi(s.Agirlikli), s.Harf, s.Durum]
                : new[] { s.OgrenciNo, s.AdSoyad, Sayi(s.Vize), Sayi(s.Final), Sayi(s.Butunleme), Sayi(s.Agirlikli), s.Harf, s.Durum }).ToList(),
                [1.6f, 2.6f, .. Enumerable.Repeat(1f, basliklar.Length - 5), 1.2f, 0.8f, 1.4f]),
            new RaporParagrafi(kimlikGizli ? "Öğrenci kimlikleri gizlidir (öğrenci numarasının ilk 3 ve son 2 hanesi görünür)." : "Kimlikli rapordur; kişisel veri içerir.", true),
        ]));
        return new RaporBelgesi("Dönem Değerlendirme Raporu", RaporUstBilgisi.Olustur(ders, "Dönem geneli (tüm bileşenler)"), bolumler,
            $"{ders.Kod}_{ders.AkademikYil}_{(ders.Donem == Domain.Donem.Guz ? "Guz" : "Bahar")}_Donem_Raporu", Yatay: true,
            AltNot: "Değerler sistemdeki dönem değerlendirmesiyle aynıdır.");
    }

    /// <summary>
    /// Dönemin değerlendirme metni ve önerileri (ekrandakiyle aynı metin). Resmî belgede metnin hangi araçla hazırlandığı ve sayı
    /// denetiminin uyarıları yazılmaz; uyarılar öğretim elemanına ekranda gösterilir. Analizle uyuşmayan dayanak belgeye alınmaz.
    /// </summary>
    private static RaporBolumu DonemDegerlendirmesi(DonemYorumuYaniti y) => new("Dönem Değerlendirmesi ve Öneriler",
    [
        new RaporParagrafi(y.Yorum),
        new RaporTablosu(["NO", "ÖNERİ", "HEDEF", "GEREKÇE (ANALİZ VERİSİ)"],
            y.Oneriler.Select((o, i) => new[]
            {
                (i + 1).ToString(), $"{o.Baslik}\n{o.Metin}", o.HedefTuru == "OgrenmeCiktisi" ? $"ÖÇ{o.CiktiNo}" : "Genel",
                string.Join("\n", o.Dayanaklar.Where(d => d.Tutarli).Select(d => BuyukBasla(DonemYorumu.DayanakMetni(d)))),
            }).ToList(), [0.6f, 6, 1, 3], "Öneri yok."),
    ]);

    /// <summary>Dönem raporunda hedef çizgisi yok: eşik, çıktı raporunda durumuyla birlikte verilir.</summary>
    private static List<RaporOgesi> DonemCiktiGrafigi(DonemAnaliziYaniti a)
    {
        var v = a.Ciktilar.Where(c => c.DonemBasarisi is not null).Select(c => ($"ÖÇ{c.SiraNo}", c.DonemBasarisi!.Value)).ToList();
        return v.Count == 0 ? [] : [new RaporGrafikleri(new RaporGrafigi("Öğrenme Çıktısı Dönem Başarısı (%)", v, true))];
    }

    private static RaporTablosu DonemCiktiTablosu(DonemAnaliziYaniti a)
    {
        var sinavlar = a.Ciktilar.SelectMany(c => c.Sinavlar.Select(s => s.Sinav)).Distinct().ToList();
        return new RaporTablosu(["ÇIKTI", "AÇIKLAMA", .. sinavlar.Select(s => s.ToUpper(Tr)), "DÖNEM BAŞARISI"],
            a.Ciktilar.Select(c => (string[])[$"ÖÇ{c.SiraNo}", c.Aciklama,
                .. sinavlar.Select(s => c.Sinavlar.FirstOrDefault(x => x.Sinav == s) is { } x ? $"{Yuzde(x.Basari)} ({x.SoruSayisi} soru)" : "-"),
                Yuzde(c.DonemBasarisi)]).ToList(),
            [1, 5, .. sinavlar.Select(_ => 1.4f), 1.4f], "Bu derste öğrenme çıktısı tanımlı değil.");
    }

    // --------------------------------------------------------------------------------------- Ders öğrenme çıktısı raporu

    /// <summary>Ders öğrenme çıktısı raporu: dönem içi her sınavda ve dönem genelinde ÖÇ başarısı, eşik durumu, PÇ katkısı.</summary>
    public static RaporBelgesi Ciktilar(Ders ders, DonemAnaliziYaniti a, CiktiEsikleri esikler)
    {
        var durumlar = a.Ciktilar.Select(c => new[]
        {
            $"ÖÇ{c.SiraNo}", c.Aciklama, Yuzde(c.DonemBasarisi),
            c.DonemBasarisi is null ? "Ölçülmedi" : c.DonemBasarisi >= esikler.CiktiBasariEsigi ? $"Başarılı (eşik %{esikler.CiktiBasariEsigi})" : $"Hedefin altında (eşik %{esikler.CiktiBasariEsigi})",
        }).ToList();
        var bolumler = new List<RaporBolumu>
        {
            new("Dönem Başarısı ve Durum", [.. BasariGrafigi("Öğrenme Çıktısı Dönem Başarısı", a.Ciktilar.Select(c => ($"ÖÇ{c.SiraNo}", c.DonemBasarisi)), esikler.CiktiBasariEsigi), new RaporTablosu(["ÇIKTI", "AÇIKLAMA", "DÖNEM BAŞARISI", "DURUM"], durumlar, [1, 6, 1.4f, 2.4f], "Bu derste öğrenme çıktısı tanımlı değil.")]),
            new("Sınavlara Göre Başarı", [DonemCiktiTablosu(a),
                new RaporParagrafi("Dönem başarısı, çıktının ölçüldüğü sınavlardaki başarının değerlendirme planındaki ağırlıklarla birleştirilmesidir.", true)]),
        };
        if (a.ProgramCiktilari is { Count: > 0 } pc) bolumler.Add(new("Program Çıktılarına Katkı", [ProgramCiktisiTablosu(pc)]));
        return new RaporBelgesi("Ders Öğrenme Çıktısı Raporu", RaporUstBilgisi.Olustur(ders, "Dönem geneli (tüm bileşenler)"), bolumler,
            $"{ders.Kod}_{ders.AkademikYil}_{(ders.Donem == Domain.Donem.Guz ? "Guz" : "Bahar")}_Ogrenme_Ciktisi_Raporu", Yatay: true,
            AltNot: "Değerler sistemdeki dönem değerlendirmesiyle aynıdır.");
    }

    // ------------------------------------------------------------------------------------------------- İyileştirme raporu

    /// <summary>İyileştirme raporu: dersin sınavlarında kabul edilmiş öneriler ve MÜDEK sürekli iyileştirme önlemleri.</summary>
    public static RaporBelgesi Iyilestirme(Ders ders, List<IyilestirmeOnerisi> oneriler, List<OnlemBilgisi> onlemler)
    {
        var bolumler = new List<RaporBolumu>
        {
            new("Kabul Edilmiş İyileştirme Önerileri", [OneriTablosu(oneriler, true)]),
            new("Sürekli İyileştirme Önlemleri (MÜDEK)", [
                new RaporTablosu(["DÖNEM", "HEDEF", "SORUN", "ALINAN ÖNLEM", "UYGULAMA", "ÖNCEKİ", "SONRAKİ", "FARK", "DURUM / ETKİ"],
                    onlemler.Select(o => new[]
                    {
                        o.KaynakDonem,
                        (o.HedefTuru switch { "OgrenmeCiktisi" => $"ÖÇ{o.HedefNo}", "ProgramCiktisi" => $"PÇ{o.HedefNo}", _ => "Genel" }) + (o.TanimDegisti ? " (tanım değişti)" : ""),
                        o.Sorun, o.Aciklama + (o.Sorumlu is { Length: > 0 } s ? $"\nSorumlu: {s}" : ""), o.UygulamaDonemAdi,
                        o.OncekiBasari is { } ob ? $"%{Sayi(ob)}{(o.OncekiBasariElle ? " (elle)" : "")}" : "-",
                        o.SonrakiBasari is { } sb ? $"%{Sayi(sb)}" : o.UygulamaDersiVar ? "Henüz ölçülmedi" : "Dönem açılmadı",
                        Isaretli(o.Fark),
                        (o.Durum switch { "Planlandi" => "Planlandı", "Uygulandi" => "Uygulandı", _ => "Değerlendirildi" }) +
                        (o.Etki is { } e ? $" — {e switch { "Etkili" => "Etkili", "KismenEtkili" => "Kısmen etkili", _ => "Etkisiz" }}" : "") +
                        (o.DegerlendirmeNotu is { Length: > 0 } n ? $"\n{n}" : ""),
                    }).ToList(), [1.3f, 1.2f, 3, 3.5f, 1.3f, 1, 1.2f, 0.8f, 2.2f], OnlemYok),
                new RaporParagrafi("Sonraki başarı, uygulama dönemindeki aynı kodlu dersin dönem analizinden alınmıştır; fark yüzde puanıdır.", true),
            ]),
        };
        return new RaporBelgesi("Sürekli İyileştirme Raporu", RaporUstBilgisi.Olustur(ders, "Dönem geneli (tüm sınavlar)"), bolumler,
            $"{ders.Kod}_{ders.AkademikYil}_Surekli_Iyilestirme_Raporu", Yatay: true);
    }
    // ------------------------------------------------------------------------------------------------- Bölüm / fakülte raporu

    /// <summary>
    /// Bölüm veya fakülte raporu: özet, (fakültede) bölümlere göre karşılaştırma, değerlendirmelerin tamamlanma takibi, ders sonuçları
    /// ve program çıktıları. Öğrenci kimliği içermez.
    /// </summary>
    public static RaporBelgesi Birim(BirimRaporu r)
    {
        var fakulteRaporu = r.Bolumler.Count > 1 || (r.Rol == "Dekanlik" && r.BolumId is null);
        var baslik = fakulteRaporu ? "Fakülte Raporu" : "Bölüm Raporu";
        var donemAdi = r.Donem switch { "Guz" => "Güz", "Bahar" => "Bahar", _ => "Güz ve Bahar" };
        var g = r.Genel;
        var ust = new RaporUstBilgisi(r.AkademikYil, donemAdi, r.Fakulte, fakulteRaporu ? RaporUstBilgisi.TumBolumler : r.Bolumler[0].Bolum,
            $"Tüm dersler ({g.DersSayisi})", fakulteRaporu ? "Tüm öğretim elemanları" : $"Tüm öğretim elemanları (bölüm başkanı: {g.Baskan ?? "atanmamış"})",
            "Tüm sınavlar ve bileşenler", DateTime.Now);
        string Ders(DersTamamlanma d) => $"{d.Kod} {d.Ad}";
        string DonemSinif(DersTamamlanma d) => $"{(d.Donem == "Guz" ? "Güz" : "Bahar")}, {d.Sinif}. sınıf, {(d.OgretimTuru == "IkinciOgretim" ? "İÖ" : "NÖ")}";

        var bolumler = new List<RaporBolumu>
        {
            new("Özet", [new RaporBilgileri([
                ("Ders Sayısı", g.DersSayisi.ToString()), ("Değerlendirmesi Tamamlanan", $"{g.TamamlananDers} / {g.DersSayisi}"),
                ("Tamamlanma", $"%{g.TamamlanmaYuzdesi}"), ("Öğrenci (dönem sonucu olan)", g.OgrenciSayisi.ToString()),
                ("Ağırlıklı Ortalama", Sayi(g.Ortalama)), ("Başarı Oranı", Yuzde(g.BasariOrani)),
                ("Ölçülen Öğrenme Çıktısı", g.OlculenCikti.ToString()), ("Hedefin Altında", g.HedefAltiCikti.ToString()),
            ]), new RaporParagrafi("Ortalama ve başarı oranı, dönem değerlendirmesi açık derslerin öğrenci sayısıyla ağırlıklandırılmış ortalamasıdır.", true)]),
        };
        if (fakulteRaporu)
            bolumler.Add(new("Bölümlere Göre", [new RaporTablosu(["BÖLÜM", "BÖLÜM BAŞKANI", "DERS", "TAMAMLANAN", "TAMAMLANMA", "ÖĞRENCİ", "ORTALAMA", "BAŞARI", "HEDEF ALTI ÖÇ"],
                r.Bolumler.Select(b => new[]
                {
                    b.Bolum, b.Baskan ?? "atanmamış", b.DersSayisi.ToString(), b.TamamlananDers.ToString(), $"%{b.TamamlanmaYuzdesi}",
                    b.OgrenciSayisi.ToString(), Sayi(b.Ortalama), Yuzde(b.BasariOrani), $"{b.HedefAltiCikti} / {b.OlculenCikti}",
                }).ToList(), [3, 2.4f, 0.9f, 1.2f, 1.2f, 1, 1, 1, 1.3f])]));

        bolumler.Add(new("Değerlendirmelerin Tamamlanma Takibi", [
            new RaporTablosu([.. fakulteRaporu ? new[] { "BÖLÜM" } : [], "DERS", "DÖNEM", "ÖĞRETİM ELEMANI", "TAMAMLANMA", "EKSİK ADIMLAR"],
                r.Dersler.OrderBy(d => d.Tamamlandi).ThenBy(d => d.TamamlanmaYuzdesi).Select(d => (string[])
                [
                    .. fakulteRaporu ? new[] { d.Bolum } : [], Ders(d), DonemSinif(d), d.Egitmenler.Count == 0 ? "Atanmadı" : string.Join(", ", d.Egitmenler),
                    d.Tamamlandi ? "Tamamlandı" : $"%{d.TamamlanmaYuzdesi}",
                    string.Join("\n", d.Kalemler.Where(x => !x.Tamam).Select(x => x.Ayrinti is null ? x.Ad : $"{x.Ad} ({x.Ayrinti})")),
                ]).ToList(), [.. fakulteRaporu ? new[] { 2f } : [], 3, 1.6f, 2.2f, 1.2f, 3.4f], "Bu dönemde ders yok."),
            new RaporParagrafi("Adımlar: öğretim elemanı ataması, değerlendirme planındaki her bileşen (sınav girişi veya not girişi), tamamlanan sınavlarda soru–çıktı eşleştirmesi ve dönem değerlendirmesi (harf notları).", true),
        ]));

        var sonuclu = r.Dersler.Where(d => d.OgrenciSayisi is not null).ToList();
        bolumler.Add(new("Ders Sonuçları", [new RaporTablosu([.. fakulteRaporu ? new[] { "BÖLÜM" } : [], "DERS", "DÖNEM", "ÖĞRENCİ", "AĞIRLIKLI ORT.", "BAŞARI", "HEDEF ALTI ÖÇ / ÖLÇÜLEN"],
            sonuclu.Select(d => (string[])[.. fakulteRaporu ? new[] { d.Bolum } : [], Ders(d), DonemSinif(d), d.OgrenciSayisi!.Value.ToString(), Sayi(d.Ortalama),
                Yuzde(d.BasariOrani), $"{d.HedefAltiCikti} / {d.OlculenCikti}"]).ToList(),
            [.. fakulteRaporu ? new[] { 2f } : [], 3.4f, 1.6f, 1, 1.2f, 1, 1.6f], "Dönem değerlendirmesi açık ders yok.")]));

        bolumler.Add(new("Program Çıktıları", [
            new RaporTablosu([.. fakulteRaporu ? new[] { "BÖLÜM" } : [], "PÇ", "AÇIKLAMA", "KATKI VEREN DERS", "ORTALAMA BAŞARI", "DURUM"],
                r.ProgramCiktilari.Select(p => (string[])[.. fakulteRaporu ? new[] { p.Bolum } : [], $"PÇ{p.SiraNo}", p.Aciklama, p.DersSayisi.ToString(), Yuzde(p.Ortalama),
                    p.Ortalama is null ? "Ölçülmedi" : p.HedefAltinda ? $"Hedefin altında (eşik %{Sayi(p.Esik)})" : $"Başarılı (eşik %{Sayi(p.Esik)})"]).ToList(),
                [.. fakulteRaporu ? new[] { 2f } : [], 0.8f, 5, 1.3f, 1.3f, 2], "Dönem değerlendirmesi açık derslerde program çıktısı katkısı yok."),
            new RaporParagrafi("Bir program çıktısının ortalama başarısı, ona katkı veren derslerdeki program çıktısı başarılarının ortalamasıdır.", true),
        ]));

        var kapsamDosya = Ascii(fakulteRaporu ? "Fakulte" : r.Bolumler[0].Bolum.Replace(' ', '_')).Replace('ğ', 'g').Replace('ş', 's').Replace('ç', 'c').Replace('ö', 'o')
            .Replace('Ç', 'C').Replace('Ş', 'S').Replace('Ö', 'O').Replace('Ğ', 'G');
        return new RaporBelgesi(baslik, ust, bolumler, $"{kapsamDosya}_{r.AkademikYil}{(r.Donem is null ? "" : "_" + r.Donem)}_{(fakulteRaporu ? "Fakulte" : "Bolum")}_Raporu",
            Yatay: true, AltNot: "Öğrenci kimliği içermez. Değerler derslerin dönem değerlendirmeleriyle aynıdır.");
    }
    // ------------------------------------------------------------------------------------------- Önceki dönemlerle karşılaştırma

    /// <summary>Önceki dönemlerle karşılaştırma raporu: dönem sonuçları, sınav ortalamaları, öğrenme çıktıları ve değişiklik notları.</summary>
    public static RaporBelgesi Karsilastirma(Ders ders, KarsilastirmaYaniti k)
    {
        var donemler = k.Donemler;
        string Kisa(KarsilastirmaDonemi d) => d.DonemAdi + (d.Secili ? " (seçili)" : "") + (d.DonemDurumu == "Arsiv" ? " [arşiv]" : "");
        var sinavAdlari = donemler.SelectMany(d => d.Sinavlar.Select(s => s.Sinav)).Distinct().ToList();

        var bolumler = new List<RaporBolumu>
        {
            new("Dönem Sonuçları", [
                new RaporTablosu(["DÖNEM", "ÖĞRETİM ELEMANI", "ÖĞRENCİ", "AĞIRLIKLI ORT.", "FARK", "MEDYAN", "BAŞARI", "FARK", "ORT. KATSAYI", "DEĞERLENDİRME PLANI"],
                    donemler.Select(d => d.Degerlendirildi
                        ? new[] { Kisa(d), string.Join(", ", d.Egitmenler), d.OgrenciSayisi!.Value.ToString(), Sayi(d.Ortalama), Isaretli(d.OrtalamaFarki),
                            Sayi(d.Medyan), Yuzde(d.BasariOrani), Isaretli(d.BasariFarki), Sayi(d.OrtalamaKatsayi), d.Plan + (d.PlanFarkli ? " (farklı)" : "") }
                        : new[] { Kisa(d), string.Join(", ", d.Egitmenler), "-", d.RaporGonderilmedi ? "Rapor gönderilmedi" : "Değerlendirilmedi", "-", "-", "-", "-", "-", d.Plan + (d.PlanFarkli ? " (farklı)" : "") }).ToList(),
                    [2, 2.4f, 0.9f, 1.1f, 0.8f, 0.9f, 0.9f, 0.8f, 1, 2.4f]),
                new RaporParagrafi("Fark: bir önceki değerlendirilmiş döneme göre (ortalamada puan, başarıda yüzde puanı).", true),
            ]),
            new("Sınav Ortalamaları", [new RaporTablosu(["DÖNEM", .. sinavAdlari.Select(s => $"{s.ToUpper(Tr)} ORT. / BAŞARI")],
                donemler.Where(d => d.Degerlendirildi).Select(d => (string[])[Kisa(d), .. sinavAdlari.Select(s => d.Sinavlar.FirstOrDefault(x => x.Sinav == s) is { } x
                    ? $"{Sayi(x.Ortalama)} / {Yuzde(x.BasariOrani)}" : "-")]).ToList(), null, "Değerlendirilmiş dönem yok.")]),
            new("Öğrenme Çıktıları", [
                new RaporTablosu(["ÇIKTI", "AÇIKLAMA (SEÇİLİ DÖNEM)", .. donemler.Select(d => d.DonemAdi.ToUpper(Tr))],
                    k.Ciktilar.Select(c => (string[])[$"ÖÇ{c.SiraNo}", c.Aciklama, .. c.Degerler.Select(v =>
                        v.Tanimsiz ? "Tanımsız" : (v.Basari is { } b ? $"%{Sayi(b)}" : "-") + (v.TanimDegisti ? " (tanım farklı)" : ""))]).ToList(),
                    [0.8f, 4, .. donemler.Select(_ => 1.3f)], "Öğrenme çıktısı tanımlı değil."),
                new RaporParagrafi("Çıktılar sıra numarasıyla eşlenir; değer, o dönemin dönem değerlendirmesindeki çıktı başarısıdır.", true),
            ]),
            new("Değişiklikler", k.Notlar.Count == 0
                ? [new RaporParagrafi("Dönemler arasında çıktı tanımı veya değerlendirme planı değişikliği yok.")]
                : k.Notlar.Select(n => (RaporOgesi)new RaporParagrafi("• " + n)).ToList()),
        };
        return new RaporBelgesi("Önceki Dönemlerle Karşılaştırma", RaporUstBilgisi.Olustur(ders, "Dönem geneli (tüm bileşenler)"), bolumler,
            $"{ders.Kod}_Donem_Karsilastirmasi", Yatay: true, AltNot: "Öğrenci kimliği içermez. Değerler her dönemin dönem değerlendirmesiyle aynıdır.");
    }
}
