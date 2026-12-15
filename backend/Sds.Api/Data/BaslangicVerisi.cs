using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Domain;

namespace Sds.Api.Data;

/// <summary>
/// Veritabanı ilk kez oluşturulduğunda sistem ayarlarını ve demo hesapları ekler.
/// Var olan kayıtlara dokunmaz, bu yüzden her açılışta güvenle çalıştırılabilir.
/// </summary>
public static class BaslangicVerisi
{
    /// <summary>
    /// Yalnızca tanıtım ve testler için oluşturulan demo hesapların sabit şifresi (README'de yazılıdır).
    /// Sistemin kendisi bu kuralı kullanmaz: yeni hesaplara ve sıfırlanan şifrelere rastgele geçici şifre verilir.
    /// </summary>
    private static string DemoSifresi(string eposta, string personelNo) =>
        $"{eposta.Split('@')[0]}{personelNo}*";

    /// <summary>
    /// Başlangıç verisi. Notlandırma kuralları, optik şablonlar ve kurum iskeleti her kurulumda eklenir. Demo hesaplar ve dersler
    /// yalnızca demo açıkken (geliştirme/test ortamında "Demo:Etkin") eklenir; demo şifreleri tahmin edilebilir olduğu için üretim
    /// ortamında asla kurulmaz. Yönerge: "Şifreler açık metin tutulmaz; tahmin edilebilir varsayılan şifre kullanılmaz." Demo kapalıysa
    /// yalnızca ilk sistem yöneticisi oluşturulur: şifresi rastgele üretilir, bir kez sunucu günlüğüne yazılır ve ilk girişte
    /// değiştirilmesi zorunludur.
    /// </summary>
    public static async Task UygulaAsync(SdsDbContext db, bool demo = true, ILogger? gunluk = null, string ilkYoneticiEposta = "admin@selcuk.edu.tr",
        YzSaglayiciTuru varsayilanSaglayici = YzSaglayiciTuru.Deneme)
    {
        await NotlandirmaAsync(db);
        // İlk kurulumda API anahtarı tanımlı sağlayıcı seçilir (gerçek yapay zekâ); sonradan Yönetim → Yapay Zekâ'dan değiştirilir
        if (!await db.YzAyarlari.AnyAsync()) db.YzAyarlari.Add(new YzAyari { Saglayici = varsayilanSaglayici });
        await OptikFormAsync(db);
        await KurumAsync(db);
        await db.SaveChangesAsync();
        await OptikSablonSurumleriAsync(db);
        await db.SaveChangesAsync();
        if (!demo)
        {
            await VarsayilanBolognaAsync(db);
            await IlkYoneticiAsync(db, gunluk, ilkYoneticiEposta);
            await db.SaveChangesAsync();
            return;
        }
        await KullanicilarVeDerslerAsync(db);
        await db.SaveChangesAsync();
        await BirimHesaplariAsync(db);
        await GecmisDonemAsync(db);
        await db.SaveChangesAsync();
        await BolognaAsync(db);
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// BMU dersinin geçen yılki kaydı ve öğrenme çıktıları: 5. adımdaki "Öğrenme Çıktılarını Getir"
    /// bu dönemden çıktıları kopyalar. Var olan veritabanlarına da bir kez eklenir.
    /// </summary>
    private static async Task GecmisDonemAsync(SdsDbContext db)
    {
        const string kod = "3301751", yil = "2025-2026";
        if (await db.Dersler.AnyAsync(d => d.Kod == kod && d.AkademikYil == yil)) return;
        var elif = await db.Kullanicilar.FirstOrDefaultAsync(k => k.Eposta == "elif.yildirim@selcuk.edu.tr");
        if (elif is null) return;
        var bolumId = elif.BolumId ?? await db.Bolumler.OrderBy(b => b.Id).Select(b => b.Id).FirstAsync();

        var ders = new Ders { Kod = kod, Ad = "Bilgisayar Mühendisliği Uygulamaları", AkademikYil = yil, Donem = Donem.Guz, Sinif = 4, BolumId = bolumId };
        ders.Egitmenler.Add(new DersEgitmen { Kullanici = elif });
        string[] ciktilar =
        [
            "Mühendislik problemlerini tanımlar, analiz eder ve çözüm için uygun yöntem ve araçları seçer.",
            "Yazılım geliştirme yaşam döngüsünün (gereksinim, tasarım, gerçekleştirme, test) aşamalarını bir projede uygular.",
            "Veritabanı ve web teknolojilerini kullanarak çok katmanlı bir uygulama geliştirir.",
            "Yazılım kalitesi, sürüm kontrolü ve test yöntemlerini uygulamalarında kullanır.",
            "Takım içinde çalışır, proje yönetimi araçlarını kullanır ve teknik rapor hazırlar.",
        ];
        for (var i = 0; i < ciktilar.Length; i++)
            ders.OgrenmeCiktilari.Add(new OgrenmeCiktisi { SiraNo = i + 1, Aciklama = ciktilar[i] });
        db.Dersler.Add(ders);
    }

    /// <summary>Selçuk Üniversitesi Ön Lisans ve Lisans Eğitim-Öğretim ve Sınav Yönetmeliği, Madde 13.</summary>
    private static async Task NotlandirmaAsync(SdsDbContext db)
    {
        // Boş bir veritabanında KuralSurumleri migration'ı ilk sürümü eski ayar tablosundan oluşturur; orada harf aralığı olmadığı
        // için sürüm harfsiz kalır ve hiçbir dersin dönem değerlendirmesi hesaplanamaz. Harfsiz sürüme yönetmelikteki harfler eklenir.
        foreach (var harfsiz in await db.KuralSurumleri.Include(k => k.Harfler).Where(k => !k.Harfler.Any()).ToListAsync())
            harfsiz.Harfler = VarsayilanHarfler();
        if (await db.KuralSurumleri.AnyAsync()) return;

        // İlk sürüm tüm geçmiş dönemleri kapsar (PostgreSQL'de KuralSurumleri migration'ı mevcut ayarlardan oluşturur)
        db.KuralSurumleri.Add(new KuralSurumu
        {
            SurumNo = 1,
            YururlukTarihi = IlkSurumTarihi,
            YururlukAkademikYil = AkademikTakvim.AkademikYil(IlkSurumTarihi),
            YururlukDonem = AkademikTakvim.Donem(IlkSurumTarihi),
            Aciklama = "Selçuk Üniversitesi Ön Lisans ve Lisans Eğitim-Öğretim ve Sınav Yönetmeliği (R.G. 07.05.2023/32183), Madde 13 (başlangıç sürümü)",
            OlusturanAdi = "Sistem",
            Harfler = VarsayilanHarfler(),
        });
    }

    public static readonly DateTime IlkSurumTarihi = new(2020, 9, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// Selçuk Üniversitesi Ön Lisans ve Lisans Eğitim-Öğretim ve Sınav Yönetmeliği (R.G. 07.05.2023/32183), Madde 13(2)-(3) ve 15(1).
    /// DC "Şartlı Geçer"dir: o yarıyılın ağırlıklı not ortalaması (YANO) 2,50 ve üzerindeyse ders geçilmiş sayılır.
    /// </summary>
    public static List<HarfNotuAraligi> VarsayilanHarfler() =>
        [
            new HarfNotuAraligi { Sira = 1, Harf = "AA", Katsayi = 4.00m, AltSinir = 88, UstSinir = 100, Durum = "Başarılı", Aciklama = "Mükemmel" },
            new HarfNotuAraligi { Sira = 2, Harf = "BA", Katsayi = 3.50m, AltSinir = 80, UstSinir = 87, Durum = "Başarılı", Aciklama = "Çok İyi" },
            new HarfNotuAraligi { Sira = 3, Harf = "BB", Katsayi = 3.00m, AltSinir = 73, UstSinir = 79, Durum = "Başarılı", Aciklama = "İyi" },
            new HarfNotuAraligi { Sira = 4, Harf = "CB", Katsayi = 2.50m, AltSinir = 66, UstSinir = 72, Durum = "Başarılı", Aciklama = "Orta" },
            new HarfNotuAraligi { Sira = 5, Harf = "CC", Katsayi = 2.00m, AltSinir = 60, UstSinir = 65, Durum = "Başarılı", Aciklama = "Yeterli" },
            new HarfNotuAraligi { Sira = 6, Harf = "DC", Katsayi = 1.50m, AltSinir = 50, UstSinir = 59, Durum = "Şartlı Geçer", Aciklama = "Şartlı Geçer (YANO 2,50 ve üzeri)" },
            new HarfNotuAraligi { Sira = 7, Harf = "FF", Katsayi = 0.00m, AltSinir = 0, UstSinir = 49, Durum = "Başarısız", Aciklama = "Derste Başarısız" },
        ];

    /// <summary>
    /// İki optik şablon: sistemin standart düzeni (varsayılan) ve ders yönergesiyle verilen örnek dosyanın düzeni.
    /// PostgreSQL'de aynı kayıtları OptikSablonlari migration'ı ekler; burada yalnızca tablo boşsa eklenir (testler).
    /// </summary>
    private static async Task OptikFormAsync(SdsDbContext db)
    {
        // Boş bir veritabanında OptikSablonlari migration'ı standart şablonu eski ayar tablosundan oluşturur; orada alan olmadığı için
        // şablon alansız kalır ve hiçbir optik dosya okunamaz. Alansız standart şablona varsayılan düzen eklenir.
        foreach (var alansiz in await db.OptikSablonlari.Include(x => x.Alanlar).Where(x => x.Ad == StandartSablonAdi && !x.Alanlar.Any()).ToListAsync())
            alansiz.Alanlar = StandartAlanlar();
        if (await db.OptikSablonlari.AnyAsync()) return;

        db.OptikSablonlari.Add(new OptikSablon
        {
            Ad = StandartSablonAdi, Varsayilan = true,
            Aciklama = "Sistemin ilk kurulumdaki düzeni: numara, sınav türü, ad soyad, kitapçık ve satır sonuna kadar cevaplar.",
            Alanlar = StandartAlanlar(),
        });
        db.OptikSablonlari.Add(new OptikSablon
        {
            Ad = OrnekSablonAdi,
            Aciklama = "Yönergeyle verilen ornek_optik_cikti.txt düzeni: 25 soruluk form.",
            Alanlar =
            [
                new() { Alan = OptikAlan.OgrenciNo, Baslangic = 0, Bitis = 8 },
                new() { Alan = OptikAlan.SinavTuru, Baslangic = 18, Bitis = 18 },
                new() { Alan = OptikAlan.KitapcikTuru, Baslangic = 20, Bitis = 20 },
                new() { Alan = OptikAlan.AdSoyad, Baslangic = 21, Bitis = 41 },
                new() { Alan = OptikAlan.Cevaplar, Baslangic = 42, Bitis = 66 },
            ],
        });
    }

    /// <summary>Standart optik form düzeni: numara 1–9, sınav türü 10, ad soyad 11–31, kitapçık 32, cevaplar 33'ten satır sonuna.</summary>
    public static List<OptikFormAlani> StandartAlanlar() =>
    [
        new() { Alan = OptikAlan.OgrenciNo, Baslangic = 0, Bitis = 8 },
        new() { Alan = OptikAlan.SinavTuru, Baslangic = 9, Bitis = 9 },
        new() { Alan = OptikAlan.AdSoyad, Baslangic = 10, Bitis = 30 },
        new() { Alan = OptikAlan.KitapcikTuru, Baslangic = 31, Bitis = 31 },
        new() { Alan = OptikAlan.Cevaplar, Baslangic = 32, Bitis = null },
    ];

    public const string StandartSablonAdi = "Standart Optik Form";
    public const string OrnekSablonAdi = "Yönerge Örnek Formu (25 soru)";

    public const string VarsayilanFakulte = "Teknoloji Fakültesi";
    public const string VarsayilanBolum = "Bilgisayar Mühendisliği";

    /// <summary>
    /// Fakülte, bölüm ve akademik dönemler. PostgreSQL'de aynı kayıtları KurumVeDonemler migration'ı ekler (mevcut dersler
    /// ve öğretim üyeleri bu bölüme bağlanır); burada yalnızca tablolar boşsa eklenir (testler, yeni kurulum).
    /// </summary>
    private static async Task KurumAsync(SdsDbContext db)
    {
        if (!await db.Fakulteler.AnyAsync())
            db.Fakulteler.Add(new Fakulte { Ad = VarsayilanFakulte, Bolumler = [new Bolum { Ad = VarsayilanBolum }] });

        if (!await db.AkademikDonemler.AnyAsync())
            db.AkademikDonemler.AddRange(
                new AkademikDonem { AkademikYil = "2025-2026", Donem = Donem.Guz },
                new AkademikDonem { AkademikYil = "2025-2026", Donem = Donem.Bahar },
                new AkademikDonem { AkademikYil = "2026-2027", Donem = Donem.Guz, Guncel = true },
                new AkademikDonem { AkademikYil = "2026-2027", Donem = Donem.Bahar });
    }

    /// <summary>Sürümü hiç kaydedilmemiş şablonların bugünkü hâli 1. sürüm olarak kaydedilir (sürüm geçmişi eksiksiz başlar).</summary>
    private static async Task OptikSablonSurumleriAsync(SdsDbContext db)
    {
        var surumlu = await db.OptikSablonSurumleri.Where(s => s.SablonId != null).Select(s => s.SablonId!.Value).Distinct().ToListAsync();
        foreach (var sablon in await db.OptikSablonlari.Include(s => s.Alanlar).Where(s => !surumlu.Contains(s.Id)).ToListAsync())
            await Degerlendirme.SurumKaydi.OptikSablonAsync(db, sablon, "Sistem (ilk kayıt)");
    }

    /// <summary>Bölümün Bologna Bilgi Paketi'ndeki program kodu ("Bologna'dan Dersleri Getir" bu adresten okur; bölüm başkanı değiştirebilir).</summary>
    public const string VarsayilanBolognaKodu = "teknoloji_fakultesi-bilgisayar_muhendisligi";

    /// <summary>Bilgisayar Mühendisliği'nin Bologna Bilgi Paketi'nde yayımlanan program çıktıları.</summary>
    public static readonly string[] VarsayilanProgramCiktilari =
    [
        "Matematik, temel bilimler, temel mühendislik, bilgisayar bilimi ve bilgisayar mühendisliği alanlarında ileri düzeyde kuramsal, metodolojik ve uygulamalı bilgiye sahip olur ve bu bilgileri mühendislik problemlerinin çözümünde kullanabilir.",
        "Bilgisayar mühendisliği alanındaki temel ilke, yöntem ve güncel teknolojileri; bilgisayar tabanlı sistemlerin analiz, tasarım, uygulama ve değerlendirme süreçlerinde sorgulayıcı bir yaklaşımla kullanabilir.",
        "Karmaşık bilgisayar mühendisliği problemlerini Birleşmiş Milletler Sürdürülebilir Kalkınma Amaçlarını dikkate alarak tanımlayabilir, formüle edebilir ve analiz edebilir.",
        "Belirlenen gereksinimleri karşılamak üzere bilgisayar tabanlı bir sistemi, süreci, yazılımı veya donanım ürününü; teknik, ekonomik, çevresel, etik, iş sağlığı ve güvenliği ile sürdürülebilirlik boyutlarını dikkate alarak tasarlayabilir ve geliştirebilir.",
        "Bilgisayar mühendisliği problemlerinin çözümünde uygun modern mühendislik yöntemlerini, bilişim araçlarını ve tekniklerini seçebilir, etkin kullanabilir ve sınırlılıklarını değerlendirebilir.",
        "Bilgisayar mühendisliği alanındaki bir problemi veya araştırma konusunu inceleyebilir; literatür araştırması yapabilir, deney tasarlayabilir, veri toplayabilir, analiz edebilir, sonuçları yorumlayabilir.",
        "Bireysel olarak veya disiplin içi ve çok disiplinli takımlarda etkin biçimde çalışabilir; gerektiğinde takım üyesi veya lideri olarak sorumluluk alabilir.",
        "Karmaşık bilgisayar mühendisliği projelerini, iş hayatındaki uygulamaları, zaman, kaynak, maliyet ve risk boyutlarını dikkate alarak planlayabilir, yönetebilme ve girişimcilik/yenilikçilik süreçlerini değerlendirebilir.",
        "Kendi öğrenme gereksinimlerini belirleyebilir; bilimsel ve teknolojik gelişmeleri takip ederek yeni bilgi ve teknolojileri bağımsız olarak öğrenebilir ve mesleki bilgi-becerilerini yaşam boyu geliştirebilir.",
        "Bilgisayar mühendisliği alanındaki bilgi, görüş ve proje çıktılarını Türkçe ve en az bir yabancı dilde sözlü, yazılı ve görsel olarak etkin biçimde ifade edebilir; mühendislik uygulamalarının toplum, sağlık, çevre ve sürdürülebilirlik üzerindeki ulusal ve küresel etkilerini değerlendirebilir.",
        "Bilgisayar mühendisliği uygulamalarında mesleki etik ilkelerine, ilgili mevzuata ve standartlara uygun hareket edebilir; bilgi güvenliği, veri mahremiyeti, yapay zekâ etiği ve dijital teknolojilerin toplumsal boyutlarını değerlendirerek sorumlu mühendislik çözümleri geliştirebilir.",
    ];

    /// <summary>
    /// Yalnızca ilk kurulumda (henüz kullanıcı yokken): varsayılan bölümün Bologna adresi ve program çıktıları. Böylece bölüm başkanı
    /// ilk girişinde ek ayar yapmadan dersleri, öğrenme çıktılarını ve ÖÇ–PÇ ilişkilerini aktarabilir; ikisini de sonradan düzenleyebilir.
    /// </summary>
    private static async Task VarsayilanBolognaAsync(SdsDbContext db)
    {
        if (await db.Kullanicilar.AnyAsync()) return;
        if (await db.Bolumler.FirstOrDefaultAsync(b => b.Ad == VarsayilanBolum && b.Fakulte.Ad == VarsayilanFakulte) is not { } bolum) return;
        bolum.BolognaProgramKodu ??= VarsayilanBolognaKodu;
        if (!await db.ProgramCiktilari.AnyAsync(p => p.BolumId == bolum.Id))
            db.ProgramCiktilari.AddRange(VarsayilanProgramCiktilari.Select((a, i) => new ProgramCiktisi { BolumId = bolum.Id, SiraNo = i + 1, Aciklama = a }));
    }

    /// <summary>Hiç kullanıcı yoksa ilk sistem yöneticisi: rastgele geçici şifre, ilk girişte değiştirme zorunlu.</summary>
    private static async Task IlkYoneticiAsync(SdsDbContext db, ILogger? gunluk, string eposta)
    {
        if (await db.Kullanicilar.AnyAsync()) return;
        var sifre = GeciciSifre.Uret();
        db.Kullanicilar.Add(new Kullanici
        {
            Ad = "Sistem", Soyad = "Yöneticisi", Eposta = eposta.Trim().ToLowerInvariant(), PersonelNo = "00000",
            Rol = KullaniciRolu.Admin, SifreHash = BCrypt.Net.BCrypt.HashPassword(sifre), SifreDegistirmeli = true,
        });
        gunluk?.LogWarning("İlk sistem yöneticisi hesabı oluşturuldu: {Eposta}. Geçici şifre: {Sifre} (ilk girişte değiştirilmesi zorunludur; " +
                           "bu şifre bir daha gösterilmez).", eposta, sifre);
    }

    private static async Task KullanicilarVeDerslerAsync(SdsDbContext db)
    {
        if (await db.Kullanicilar.AnyAsync()) return;

        var admin = Kullanici("", "Sistem", "Yöneticisi", "admin@selcuk.edu.tr", "10001", KullaniciRolu.Admin);
        // Admin + Öğretim Üyesi: kendi dersleri + sistem ayarları
        var elif = Kullanici("Dr. Öğr. Üyesi", "Elif", "Yıldırım", "elif.yildirim@selcuk.edu.tr", "20417", KullaniciRolu.OgretimUyesi);
        var mehmet = Kullanici("Dr. Öğr. Üyesi", "Mehmet", "Kaya", "mehmet.kaya@selcuk.edu.tr", "20533", KullaniciRolu.OgretimUyesi);
        // Öğretim üyeleri ve dersler Bilgisayar Mühendisliği bölümündedir; sistem yöneticisinin bölümü yoktur
        var bolumId = await db.Bolumler.OrderBy(b => b.Id).Select(b => b.Id).FirstAsync();
        elif.BolumId = mehmet.BolumId = bolumId;
        db.Kullanicilar.AddRange(admin, elif, mehmet);

        const string yil = "2026-2027";
        var bmu = new Ders { Kod = "3301751", Ad = "Bilgisayar Mühendisliği Uygulamaları", AkademikYil = yil, Donem = Donem.Guz, Sinif = 4, BolumId = bolumId };
        var ayrik = new Ders { Kod = "3301104", Ad = "Ayrık Matematik", AkademikYil = yil, Donem = Donem.Guz, Sinif = 1, BolumId = bolumId };
        var veri = new Ders { Kod = "3302205", Ad = "Veri Yapıları ve Algoritmalar", AkademikYil = yil, Donem = Donem.Guz, Sinif = 2, BolumId = bolumId };
        db.Dersler.AddRange(bmu, ayrik, veri);

        db.DersEgitmenleri.AddRange(
            new DersEgitmen { Ders = bmu, Kullanici = elif },
            new DersEgitmen { Ders = ayrik, Kullanici = elif },
            new DersEgitmen { Ders = veri, Kullanici = mehmet });
    }

    /// <summary>
    /// Bilgisayar Mühendisliği program çıktıları (mühendislik akreditasyon ölçütleri esas alınarak yazılmıştır) ve BMU
    /// dersinin örnek Bologna bilgileri. Var olan veritabanlarına da bir kez eklenir; bölümün çıktıları varsa dokunulmaz.
    /// </summary>
    private static async Task BolognaAsync(SdsDbContext db)
    {
        var bolum = await db.Bolumler.FirstOrDefaultAsync(b => b.Ad == VarsayilanBolum);
        if (bolum is null) return;

        if (await db.ProgramCiktilari.AnyAsync(p => p.BolumId == bolum.Id)) return;
        {
            string[] ciktilar =
            [
                "Matematik, fen bilimleri ve bilgisayar mühendisliğine özgü konularda yeterli bilgi birikimi; bu bilgileri karmaşık mühendislik problemlerinin çözümünde kullanabilme.",
                "Karmaşık mühendislik problemlerini saptama, tanımlama, formüle etme ve çözme; bu amaçla uygun analiz ve modelleme yöntemlerini seçip uygulayabilme.",
                "Karmaşık bir sistemi, süreci veya yazılımı gerçekçi kısıtlar altında belirli gereksinimleri karşılayacak biçimde tasarlayabilme; modern tasarım yöntemlerini uygulayabilme.",
                "Mühendislik uygulamaları için gerekli modern teknik ve araçları geliştirebilme, seçebilme ve kullanabilme; bilişim teknolojilerini etkin kullanabilme.",
                "Karmaşık mühendislik problemlerinin incelenmesi için deney tasarlama, deney yapma, veri toplama, sonuçları analiz etme ve yorumlama becerisi.",
                "Disiplin içi ve çok disiplinli takımlarda etkin biçimde çalışabilme; bireysel çalışma becerisi.",
                "Türkçe sözlü ve yazılı etkin iletişim kurabilme; en az bir yabancı dil bilgisi; rapor yazma ve sunum yapabilme.",
                "Yaşam boyu öğrenmenin gerekliliği bilinci; bilgiye erişebilme, bilim ve teknolojideki gelişmeleri izleyerek kendini sürekli yenileyebilme.",
                "Etik ilkelere uygun davranma, mesleki ve etik sorumluluk bilinci; mühendislik uygulamalarında kullanılan standartlar hakkında bilgi.",
                "Proje, risk ve değişiklik yönetimi gibi iş hayatındaki uygulamalar hakkında bilgi; girişimcilik, yenilikçilik ve sürdürülebilir kalkınma konularında farkındalık.",
                "Mühendislik uygulamalarının sağlık, çevre ve güvenlik üzerindeki evrensel ve toplumsal etkileri ile hukuksal sonuçları konusunda farkındalık.",
            ];
            for (var i = 0; i < ciktilar.Length; i++)
                db.ProgramCiktilari.Add(new ProgramCiktisi { BolumId = bolum.Id, SiraNo = i + 1, Aciklama = ciktilar[i] });
            await db.SaveChangesAsync();
        }

        // BMU (2026-2027): AKTS ve öğrenme çıktısı – program çıktısı katkı matrisi örneği (çıktılar ilk eklendiğinde bir kez)
        var bmu = await db.Dersler.Include(d => d.OgrenmeCiktilari).ThenInclude(c => c.Katkilar)
            .FirstOrDefaultAsync(d => d.Kod == "3301751" && d.AkademikYil == "2026-2027");
        if (bmu is null) return;
        bmu.Akts ??= 5;
        bmu.TeorikSaat ??= 2;
        bmu.UygulamaSaat ??= 2;
        var pc = await db.ProgramCiktilari.Where(p => p.BolumId == bolum.Id).ToDictionaryAsync(p => p.SiraNo, p => p.Id);
        var matris = new Dictionary<int, (int Pc, int Duzey)[]>
        {
            [1] = [(1, 4), (2, 5), (4, 3)],
            [2] = [(2, 3), (3, 5), (10, 3)],
            [3] = [(3, 4), (4, 5)],
            [4] = [(4, 4), (5, 3), (9, 3)],
            [5] = [(6, 5), (7, 4), (10, 3)],
        };
        foreach (var c in bmu.OgrenmeCiktilari)
            foreach (var (no, duzey) in matris.GetValueOrDefault(c.SiraNo) ?? [])
                if (pc.TryGetValue(no, out var pcId)) c.Katkilar.Add(new CiktiKatkisi { ProgramCiktisiId = pcId, Duzey = duzey });
    }

    public const string DemoBolumBaskani = "ahmet.arslan@selcuk.edu.tr";
    public const string DemoDekanlik = "dekanlik.teknoloji@selcuk.edu.tr";

    /// <summary>
    /// Demo bölüm başkanı (Bilgisayar Mühendisliği) ve dekanlık (Teknoloji Fakültesi) hesapları. Var olan veritabanlarına da
    /// bir kez eklenir; e-postası kayıtlı hesap varsa dokunulmaz.
    /// </summary>
    private static async Task BirimHesaplariAsync(SdsDbContext db)
    {
        var bolum = await db.Bolumler.Include(b => b.Fakulte).OrderBy(b => b.Id).FirstOrDefaultAsync();
        if (bolum is null) return;

        if (!await db.Kullanicilar.AnyAsync(k => k.Eposta == DemoBolumBaskani)
            && !await db.Kullanicilar.AnyAsync(k => k.Rol == KullaniciRolu.BolumBaskani && k.BolumId == bolum.Id))
        {
            var baskan = Kullanici("Prof. Dr.", "Ahmet", "Arslan", DemoBolumBaskani, "20101", KullaniciRolu.BolumBaskani);
            baskan.BolumId = bolum.Id;
            db.Kullanicilar.Add(baskan);
        }
        if (!await db.Kullanicilar.AnyAsync(k => k.Eposta == DemoDekanlik))
        {
            var dekanlik = Kullanici("", "Teknoloji Fakültesi", "Dekanlığı", DemoDekanlik, "10002", KullaniciRolu.Dekanlik);
            dekanlik.FakulteId = bolum.FakulteId;
            db.Kullanicilar.Add(dekanlik);
        }
    }

    /// <summary>Demo hesaplar ilk girişte şifre değiştirmeye zorlanmaz; yeni eklenen kullanıcılar zorlanır.</summary>
    private static Kullanici Kullanici(string unvan, string ad, string soyad, string eposta, string personelNo, KullaniciRolu rol) => new()
    {
        Unvan = unvan,
        Ad = ad,
        Soyad = soyad,
        Eposta = eposta,
        PersonelNo = personelNo,
        SifreHash = BCrypt.Net.BCrypt.HashPassword(DemoSifresi(eposta, personelNo)),
        Rol = rol,
        SifreDegistirmeli = false,
    };

    /// <summary>İlk kurulumdaki sağlayıcı: Gemini anahtarı varsa Gemini, yoksa Claude anahtarı varsa Claude, ikisi de yoksa Deneme.</summary>
    public static YzSaglayiciTuru VarsayilanSaglayici(IConfiguration yapilandirma) =>
        !string.IsNullOrWhiteSpace(yapilandirma[YapayZeka.GeminiSaglayici.AnahtarAyari]) ? YzSaglayiciTuru.Gemini
        : !string.IsNullOrWhiteSpace(yapilandirma[YapayZeka.ClaudeSaglayici.AnahtarAyari]) ? YzSaglayiciTuru.Claude
        : YzSaglayiciTuru.Deneme;
}
