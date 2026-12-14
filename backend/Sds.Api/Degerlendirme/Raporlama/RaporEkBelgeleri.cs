using Sds.Api.Altyapi;
using Sds.Api.Controllers;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Domain;
using static Sds.Api.Degerlendirme.ResmiFormUretici;

namespace Sds.Api.Degerlendirme.Raporlama;

/// <summary>
/// Analiz raporları dışındaki belgeler: not listeleri, değerlendirme planı, Bologna ders bilgileri, soru bankası, birim ders listesi ve
/// işlem kayıtları. Analiz raporlarıyla aynı modelle (<see cref="RaporBelgesi"/>) ve aynı resmî düzende üretilir.
/// </summary>
public static class RaporEkBelgeleri
{
    /// <summary>PDF ve Word'e yazılacak en fazla işlem kaydı (daha fazlası için Excel kullanılır).</summary>
    public const int EnFazlaIslemKaydi = 1000;

    private static readonly TimeZoneInfo Turkiye = TimeZoneInfo.FindSystemTimeZoneById(OperatingSystem.IsWindows() ? "Turkey Standard Time" : "Europe/Istanbul");

    private static string Yuzde(decimal? d) => d is null ? "-" : $"%{Sayi(d)}";
    private static string DonemKisa(string d) => d == "Guz" ? "Güz" : "Bahar";

    /// <summary>UTC tarihin Türkiye saatiyle yazımı</summary>
    private static string Saat(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Turkiye).ToString("dd.MM.yyyy HH:mm", Tr);

    private static RaporBolumu DegisiklikBolumu(List<NotDegisiklikBilgisi> gecmis) => new("Not Değişiklikleri", [
        new RaporTablosu(["TARİH", "ÖĞRENCİ NO", "AD SOYAD", "İŞLEM", "ESKİ", "YENİ", "GEREKÇE", "YAPAN"],
            gecmis.Select(d => new[]
            {
                Saat(d.Tarih), d.OgrenciNo, d.AdSoyad, NotlarController.TurAdi(Enum.Parse<NotDegisiklikTuru>(d.Tur)), Sayi(d.EskiPuan), Sayi(d.YeniPuan), d.Gerekce, d.KullaniciAdi,
            }).ToList(), [1.5f, 1.3f, 2, 1.6f, 0.8f, 0.8f, 3, 2], "Not değişikliği yapılmamıştır."),
    ]);

    private const string KimlikliNot = "Kimlikli belgedir; kişisel veri içerir, yalnızca ders ekibi ve birim arşivi içindir.";

    /// <summary>Sınav not listesi: özet, öğrenci puanları ve gerekçeli not değişiklikleri (kimlikli; yalnızca ders ekibi indirir).</summary>
    public static RaporBelgesi NotListesi(Ders ders, Sinav sinav, NotListesi l, List<NotDegisiklikBilgisi> gecmis)
    {
        var ad = SinavAnahtari.Ad(sinav);
        var acikUclu = sinav.Format == SinavFormati.AcikUclu;
        string[] sayimlar = acikUclu ? ["TAM PUANLI", "KISMİ PUANLI", "BOŞ"] : ["DOĞRU", "YANLIŞ", "BOŞ"];
        return new RaporBelgesi("Sınav Not Listesi", RaporUstBilgisi.Olustur(ders, ad),
        [
            new("Özet", [new RaporBilgileri([
                ("Öğrenci Sayısı", l.Ozet.Toplam.ToString()), ("Katılım", RaporIcerikleri.Katilim(l.Ozet.Giren, l.Ozet.Toplam)),
                ("Maksimum Puan", Sayi(l.MaksimumPuan)), ("Ortalama", Sayi(l.Ozet.Ortalama)),
                ("Medyan", Sayi(l.Ozet.Medyan)), ("Standart Sapma", Sayi(l.Ozet.StandartSapma)),
                ("En Düşük", Sayi(l.Ozet.EnDusuk)), ("En Yüksek", Sayi(l.Ozet.EnYuksek)),
            ])]),
            new("Öğrenci Notları", [
                new RaporTablosu(["S.N", "ÖĞRENCİ NO", "AD SOYAD", .. sayimlar, "HAM PUAN", "EKLEME", "SINAV NOTU", "HARF"],
                    l.Satirlar.Select((x, i) => x.SinavaGirdi
                        ? new[]
                        {
                            (i + 1).ToString(), x.OgrenciNo, x.AdSoyad, x.Dogru.ToString(), x.Yanlis.ToString(), x.Bos.ToString(),
                            Sayi(x.ManuelPuan ?? x.HamPuan) + (x.ManuelPuan is null ? "" : " (elle)"), x.Eklemeler.Count == 0 ? "-" : $"+{Sayi(x.Eklemeler.Sum(e => e.Puan))}",
                            Sayi(x.DuzeltilmisPuan), x.HarfNotu ?? "-",
                        }
                        : [(i + 1).ToString(), x.OgrenciNo, x.AdSoyad, "-", "-", "-", "-", "-", "Girmedi", "-"]).ToList(),
                    [0.6f, 1.5f, 3, 1, 1, 0.8f, 1.2f, 1, 1.2f, 0.8f], "Not listesi boş."),
                new RaporParagrafi("Harf notu, sınav notunun 100 üzerinden karşılığına göredir. (elle): ham puan gerekçesiyle elle düzeltilmiştir.", true),
            ]),
            DegisiklikBolumu(gecmis),
        ], $"{ders.Kod}_{Ascii(SinavAnahtari.DosyaAdi(ad))}_Not_Listesi", AltNot: KimlikliNot);
    }

    /// <summary>Sınav dışı bileşenin (kısa sınav, ödev, proje, bonus…) not listesi.</summary>
    public static RaporBelgesi BilesenNotListesi(Ders ders, BilesenNotlari l, bool kimlikGizli)
    {
        var notlar = l.Ogrenciler.Where(o => o.Puan is not null).Select(o => o.Puan!.Value).ToList();
        var ozet = Istatistik.Hesapla(l.Ogrenciler.Count, notlar);
        return new RaporBelgesi($"{l.Ad} Not Listesi", RaporUstBilgisi.Olustur(ders, l.Ad),
        [
            new("Özet", [new RaporBilgileri([
                ("Öğrenci Sayısı", ozet.Toplam.ToString()), ("Notu Girilen", ozet.Giren.ToString()),
                (l.Bonus ? "En Fazla Ek Puan" : "Grup İçi Ağırlık", l.Bonus ? l.EnYuksekNot.ToString() : $"%{l.Agirlik}"), ("Ortalama", Sayi(ozet.Ortalama)),
                ("Medyan", Sayi(ozet.Medyan)), ("En Düşük / En Yüksek", $"{Sayi(ozet.EnDusuk)} / {Sayi(ozet.EnYuksek)}"),
            ])]),
            new("Öğrenci Notları", [new RaporTablosu(["S.N", "ÖĞRENCİ NO", "AD SOYAD", l.Bonus ? "EK PUAN" : "NOT"],
                l.Ogrenciler.Select((o, i) => new[] { (i + 1).ToString(), o.OgrenciNo, o.AdSoyad, o.Puan is null ? "Girilmedi" : Sayi(o.Puan) }).ToList(),
                [0.6f, 1.6f, 4, 1.2f], "Bu derste öğrenci yok.")]),
            DegisiklikBolumu(l.Degisiklikler ?? []),
        ], $"{ders.Kod}_{DosyaParcasi(l.Ad)}_Not_Listesi", AltNot: kimlikGizli ? "Öğrenci kimlikleri gizlidir." : KimlikliNot);
    }

    /// <summary>Dersin değerlendirme planı: gruplar, bileşenler, ağırlıklar ve not girişlerinin durumu.</summary>
    public static RaporBelgesi DegerlendirmePlani(Ders ders, DegerlendirmePlani p) => new("Değerlendirme Planı", RaporUstBilgisi.Olustur(ders, "Dönem geneli (tüm bileşenler)"),
    [
        new("Gruplar", [
            new RaporBilgileri([("Ara Sınav Grubu", $"%{p.AraGrupAgirligi}"), ("Dönem Sonu Grubu", $"%{p.DonemSonuGrupAgirligi}")]),
            new RaporParagrafi(p.OzelPlan
                ? "Dönem notu, ara sınav ve dönem sonu gruplarının ağırlıklı toplamıdır."
                : "Bu ders için ayrı plan tanımlanmamıştır; yönetmelikteki vize ve final ağırlıkları uygulanır.", true),
        ]),
        new("Bileşenler", [
            new RaporTablosu(["NO", "GRUP", "BİLEŞEN", "TÜR", "GRUP İÇİ AĞIRLIK", "DÖNEM NOTUNA ETKİSİ"],
                p.Bilesenler.Select((b, i) => new[]
                {
                    (i + 1).ToString(), b.Grup switch { "DonemSonu" => "Dönem Sonu Grubu", "Bonus" => "Bonus (ek puan)", _ => "Ara Sınav Grubu" }, b.Ad,
                    Enum.TryParse<BilesenTuru>(b.Tur, out var t) ? DegerlendirmePlaniController.TurAdlari[t] : b.Tur,
                    b.Grup == "Bonus" ? "-" : $"%{Sayi(b.GrupIci)}", b.Grup == "Bonus" ? $"en fazla +{b.Agirlik} puan" : $"%{Sayi(b.Etkin)}",
                }).ToList(), [0.6f, 2, 2.4f, 2.2f, 1.6f, 1.8f]),
            new RaporParagrafi("Bütünleme sınavına giren öğrencide final notunun yerine bütünleme notu geçer.", true),
        ]),
    ], $"{ders.Kod}_{ders.AkademikYil}_Degerlendirme_Plani");

    /// <summary>Bologna ders bilgileri: AKTS ve saatler, öğrenme çıktıları, program çıktılarına katkı matrisi ve program çıktıları.</summary>
    public static RaporBelgesi Bologna(Ders ders, BolognaBilgisi b) => new("Ders Bilgi Formu (Bologna)", RaporUstBilgisi.Olustur(ders, ""),
    [
        new("Ders Bilgileri", [new RaporBilgileri([
            ("Yarıyıl", b.Yariyil?.ToString() ?? "-"), ("Türü", b.Secmeli ? "Seçmeli" : "Zorunlu"), ("Kredi (Ulusal)", Sayi(b.Kredi)), ("AKTS", Sayi(b.Akts)),
            ("Haftalık Teori", b.TeorikSaat is { } ts ? $"{ts} saat" : "-"), ("Haftalık Uygulama", b.UygulamaSaat is { } us ? $"{us} saat" : "-"),
        ])]),
        new("Öğrenme Çıktıları", [new RaporTablosu(["NO", "ÖĞRENME ÇIKTISI"], b.OgrenmeCiktilari.Select((c, i) => new[] { $"ÖÇ{i + 1}", c.Aciklama }).ToList(),
            [0.6f, 9], "Bu derste öğrenme çıktısı tanımlı değil.")]),
        new("Program Çıktılarına Katkı", b.OgrenmeCiktilari.Count == 0 || b.ProgramCiktilari.Count == 0
            ? [new RaporParagrafi("Katkı matrisi için öğrenme ve program çıktılarının tanımlanması gerekir.")]
            : [
                new RaporParagrafi("Katkı düzeyi: 1 çok az, 2 az, 3 orta, 4 yüksek, 5 çok yüksek; tire: katkı yok.", true),
                new RaporTablosu(["ÖÇ", .. b.ProgramCiktilari.Select(p => $"PÇ{p.SiraNo}")],
                    b.OgrenmeCiktilari.Select((c, i) => (string[])[$"ÖÇ{i + 1}", .. b.ProgramCiktilari.Select(p => c.Katkilar.GetValueOrDefault(p.SiraNo) is > 0 and var d ? d.ToString() : "-")]).ToList()),
            ]),
        new("Program Çıktıları", [new RaporTablosu(["NO", "PROGRAM ÇIKTISI"], b.ProgramCiktilari.Select(p => new[] { $"PÇ{p.SiraNo}", p.Aciklama }).ToList(),
            [0.6f, 9], "Bölümün program çıktıları tanımlı değil.")]),
    ], $"{ders.Kod}_Ders_Bilgi_Formu", Yatay: b.ProgramCiktilari.Count > 11);

    /// <summary>Soru bankası: soruların metni (yalnızca dersin öğretim elemanına), kullanım sayısı ve her kullanımdaki başarısı.</summary>
    public static RaporBelgesi SoruBankasi(Ders ders, BankaListesi l) => new("Soru Bankası Raporu", RaporUstBilgisi.Olustur(ders, "Tüm dönemler"),
    [
        new("Özet", [new RaporBilgileri([
            ("Soru Sayısı", l.Sorular.Count.ToString()), ("Tekrar Kullanılan", l.Sorular.Count(s => s.KullanimSayisi > 1).ToString()),
        ])]),
        new("Sorular", [
            new RaporTablosu(["NO", "SORU", "DOĞRU CEVAP", "ÇIKTI", "KULLANIM", "ORT. BAŞARI", "SON BAŞARI", "DEĞİŞİM"],
                l.Sorular.Select((s, i) => new[]
                {
                    (i + 1).ToString(),
                    (s.Metin ?? "(Soru metni sınav güvenliği için gizlidir.)") + (s.Konu is { Length: > 0 } k ? $"\nKonu: {k}" : "")
                        + string.Concat((s.Secenekler ?? []).Select(x => $"\n{x.Harf}) {x.Metin}")),
                    s.DogruCevap ?? "-", s.Ciktilar.Count == 0 ? "-" : string.Join(", ", s.Ciktilar), s.KullanimSayisi.ToString(), Yuzde(s.OrtalamaBasari), Yuzde(s.SonBasari),
                    s.Degisim is { } d ? $"{(d > 0 ? "+" : "")}{Sayi(d)}" : "-",
                }).ToList(), [0.5f, 7, 1, 1, 1.1f, 1.1f, 1.1f, 1.1f], "Bankada soru yok."),
            new RaporParagrafi("Değişim: son kullanımın başarısı ile ilk kullanımın başarısı arasındaki fark (yüzde puanı).", true),
        ]),
        new("Kullanımlar", [new RaporTablosu(["SORU", "DÖNEM", "SINAV", "SINAVDAKİ NO", "ÖĞRENCİ", "BAŞARI", "GÜÇLÜK (p)", "AYIRT EDİCİLİK (D)"],
            l.Sorular.SelectMany((s, i) => s.Kullanimlar.Select(k => new[]
            {
                (i + 1).ToString(), k.Donem, k.Sinav, $"S{k.SoruNo}", k.OgrenciSayisi?.ToString() ?? "-", k.Iptal ? "İptal" : Yuzde(k.Basari), Sayi(k.Guclik), Sayi(k.AyirtEdicilik),
            })).ToList(), [0.7f, 2, 1.8f, 1.3f, 1, 1, 1.2f, 1.6f], "Kullanım kaydı yok.")]),
    ], $"{ders.Kod}_Soru_Bankasi", Yatay: true, AltNot: l.MetinGorunur ? "Sınav güvenliği: soru metinlerini içerir, yalnızca dersin öğretim elemanları içindir." : null);

    /// <summary>Birim panosu: bölümlerin dersleri, öğretim elemanları, sınav sonuçları ve dönem raporu durumları.</summary>
    public static RaporBelgesi BirimDersleri(BirimOzeti o)
    {
        static string Durum(string d) => d switch { "Gonderildi" => "Onay bekliyor", "RevizyonIstendi" => "Revizyon istendi", "Onaylandi" => "Onaylandı", _ => "Taslak" };
        static string Hucre(BirimDersi d, string tur) => d.Sinavlar.FirstOrDefault(s => s.Tur == tur) is not { } s ? "Girilmedi"
            : s.Durum != nameof(SinavDurumu.Tamamlandi) ? "Devam ediyor"
            : !s.RaporAcik ? "Rapor gönderilmedi"
            : $"Ort. {Sayi(s.Ortalama)}\nBaşarı {Yuzde(s.BasariOrani)}\n{s.Giren} / {s.Toplam} öğrenci";
        var dersler = o.Bolumler.SelectMany(b => b.Dersler).ToList();
        var sinavlar = dersler.SelectMany(d => d.Sinavlar).ToList();
        var tekBolum = o.Bolumler.Count == 1;
        var ust = new RaporUstBilgisi(o.AkademikYil, "Güz ve Bahar", o.Bolumler.FirstOrDefault()?.Fakulte ?? "", tekBolum ? o.Bolumler[0].Ad : RaporUstBilgisi.TumBolumler,
            $"Tüm dersler ({dersler.Count})", tekBolum ? $"Tüm öğretim elemanları (bölüm başkanı: {o.Bolumler[0].Baskan ?? "atanmamış"})" : "Tüm öğretim elemanları",
            "Vize, final ve bütünleme", DateTime.Now);
        return new RaporBelgesi("Ders ve Sınav Durumu Listesi", ust,
        [
            new("Özet", [new RaporBilgileri([
                ("Bölüm Sayısı", o.Bolumler.Count.ToString()), ("Ders Sayısı", dersler.Count.ToString()),
                ("Tamamlanan Sınav", sinavlar.Count(s => s.Durum == nameof(SinavDurumu.Tamamlandi)).ToString()),
                ("Girişi Devam Eden", sinavlar.Count(s => s.Durum != nameof(SinavDurumu.Tamamlandi)).ToString()),
                ("Onay Bekleyen Rapor", (sinavlar.Count(s => s.RaporDurumu == "Gonderildi") + dersler.Count(d => d.DonemRaporDurumu == "Gonderildi")).ToString()),
            ])]),
            .. o.Bolumler.Select(b => new RaporBolumu($"{b.Ad} Dersleri", [
                new RaporTablosu(["KOD", "DERS", "DÖNEM", "ÖĞRETİM ELEMANI", "VİZE", "FİNAL", "BÜTÜNLEME", "DÖNEM RAPORU"],
                    b.Dersler.Select(d => new[]
                    {
                        d.Kod, d.Ad, $"{DonemKisa(d.Donem)}, {d.Sinif}. sınıf, {(d.OgretimTuru == "IkinciOgretim" ? "İÖ" : "NÖ")}",
                        d.Egitmenler.Count == 0 ? "Atanmadı" : string.Join(", ", d.Egitmenler), Hucre(d, "Vize"), Hucre(d, "Final"), Hucre(d, "Butunleme"),
                        d.DonemDegerlendirmeAcik ? Durum(d.DonemRaporDurumu) : "-",
                    }).ToList(), [1.1f, 3, 1.7f, 2.6f, 1.6f, 1.6f, 1.6f, 1.4f], "Bu akademik yılda ders yok."),
            ])),
        ], $"{DosyaParcasi(tekBolum ? o.Bolumler[0].Ad : "Fakulte")}_{o.AkademikYil}_Ders_ve_Sinav_Durumu", Yatay: true,
            AltNot: "Öğrenci kimliği içermez. Sonuçlar yalnızca raporu bölüm başkanlığına gönderilmiş sınavlarda yer alır.");
    }

    /// <summary>Süzülen işlem kayıtları (denetim kaydı). toplam: süzgece uyan bütün kayıtların sayısı.</summary>
    public static RaporBelgesi IslemKayitlari(List<IslemKaydiSatiri> kayitlar, int toplam, string hazirlayan, string fakulte)
    {
        var ipVar = kayitlar.Any(k => k.IpAdresi is not null);
        var ust = new RaporUstBilgisi("", "", fakulte, "", "", hazirlayan, "", DateTime.Now, [("Raporu Alan", hazirlayan), ("Kayıt Sayısı", toplam.ToString()),
            ("En Eski Kayıt", kayitlar.Count == 0 ? "-" : Saat(kayitlar[^1].Tarih)), ("En Yeni Kayıt", kayitlar.Count == 0 ? "-" : Saat(kayitlar[0].Tarih))]);
        return new RaporBelgesi("İşlem Kayıtları", ust,
        [
            new("Kayıtlar", [
                new RaporTablosu(["TARİH", "KULLANICI", "KATEGORİ", "İŞLEM", "HEDEF", "AYRINTI", "ÖNCEKİ DEĞER", "YENİ DEĞER", "SONUÇ", .. ipVar ? new[] { "IP ADRESİ" } : []],
                    kayitlar.Select(k => (string[])
                    [
                        Saat(k.Tarih), k.KullaniciAdi, IslemKayitlariController.KategoriAdi(Enum.Parse<IslemKategorisi>(k.Kategori)), k.Islem, k.Hedef ?? "", k.Ayrinti ?? "",
                        k.Onceki ?? "", k.Yeni ?? "", k.Basarili ? "Başarılı" : "Başarısız", .. ipVar ? new[] { k.IpAdresi ?? "" } : [],
                    ]).ToList(), [1.3f, 1.8f, 1.1f, 2, 2, 3, 1.6f, 1.6f, 1.1f, .. ipVar ? new[] { 1.3f } : []], "Süzgece uyan kayıt yok."),
                .. toplam > kayitlar.Count
                    ? new RaporOgesi[] { new RaporParagrafi($"Süzgece uyan {toplam} kaydın en yeni {kayitlar.Count} tanesi yazılmıştır. Tamamı için tarih aralığını daraltın veya Excel biçimini kullanın.", true) } : [],
            ]),
        ], $"Islem_Kayitlari_{DateTime.Now:yyyyMMdd_HHmm}", Yatay: true, AltNot: "Kayıtlar değiştirilemez ve silinemez.");
    }

    /// <summary>Yedeğin içerik raporu: yedek bilgileri ve içindeki kayıt sayıları. Öğrenci, ders ve not bilgisi yazılmaz.</summary>
    public static RaporBelgesi YedekRaporu(YedekDosyasi yedek, DogrulamaSonucu s, bool surumUyumlu, string hazirlayan)
    {
        var tur = yedek.Tur switch { "Elle" => "Elle alındı", "Otomatik" => "Otomatik alındı", "GeriYuklemeOncesi" => "Geri yükleme öncesi güvenlik yedeği", _ => "Dışarıdan yüklendi" };
        var boyut = yedek.Boyut >= 1 << 20 ? $"{Sayi(Math.Round(yedek.Boyut / 1048576m, 1))} MB" : $"{Math.Max(1, yedek.Boyut / 1024)} KB";
        var ust = new RaporUstBilgisi("", "", "", "", "", hazirlayan, "", DateTime.Now, [("Raporu Alan", hazirlayan), ("Yedek Tarihi", yedek.Tarih.ToString("dd.MM.yyyy HH:mm", Tr))]);
        return new RaporBelgesi("Yedek İçerik Raporu", ust,
        [
            new("Yedek Bilgileri", [
                new RaporBilgileri([("Yedek Dosyası", yedek.Ad), ("Yedek Türü", tur), ("Dosya Boyutu", boyut), ("Denetim Sonucu", "Yedek sorunsuz açıldı"),
                    ("Veritabanı Sürümü", s.SonSurum ?? "-"), ("Sürüm Durumu", surumUyumlu ? "Güncel sürümle aynı" : "Eski sürüm; geri yüklenince güncellenir")]),
                .. YedekIcerigi.Uyari(s.Tablolar) is { } uyari ? new RaporOgesi[] { new RaporParagrafi($"Dikkat: {uyari}") } : [],
            ]),
            new("Yedeğin İçindekiler", [
                new RaporTablosu(["BİLGİ", "AÇIKLAMA", "KAYIT SAYISI"],
                    YedekIcerigi.Olustur(s.Tablolar).Select(i => new[] { i.Ad, i.Aciklama, i.Sayi.ToString("N0", Tr) }).ToList(), [2, 4, 1.2f]),
                new RaporParagrafi("Bu belge yedeğin özetidir; sistem bu belgeden geri yüklenemez. Geri yükleme için .dump uzantılı yedek dosyasını saklayın.", true),
            ]),
        ], $"Yedek_Icerik_Raporu_{yedek.Tarih:yyyyMMdd_HHmm}", AltNot: "Öğrenci, ders ve not bilgisi içermez.");
    }

    /// <summary>MÜDEK sürekli iyileştirme kaydı: ders kodunun bütün dönemlerindeki önlemler ve etkileri.</summary>
    public static RaporBelgesi MudekKaydi(Ders ders, List<OnlemBilgisi> onlemler)
    {
        var rapor = RaporIcerikleri.Iyilestirme(ders, [], onlemler);
        return rapor with { Baslik = "Sürekli İyileştirme Kaydı (MÜDEK)", Bolumler = [rapor.Bolumler[1]], DosyaAdi = $"{ders.Kod}_Surekli_Iyilestirme_Kaydi" };
    }

    /// <summary>Dosya adında kullanılacak parça: Türkçe harfler ve boşluklar düzeltilir.</summary>
    internal static string DosyaParcasi(string s) => string.Join('_', RaporBelgesi.Anahtar(s).Split('-').Select(p => p.Length == 0 ? p : char.ToUpperInvariant(p[0]) + p[1..]));
}
