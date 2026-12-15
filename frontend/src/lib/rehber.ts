import type { Rol } from './roller'

/**
 * Sayfa rehberleri: her ekranın tanıtım turu ve Sistem Rehberi sayfasının içeriği tek yerde tutulur.
 * Bir adımın "hedef"i sayfadaki data-rehber="…" öğesidir; o anda ekranda olmayan öğeler turda atlanır.
 */
export interface RehberAdimi {
  hedef?: string
  baslik: string
  aciklama: string
}

export interface SayfaRehberi {
  baslik: string
  /** Sayfanın ne için var olduğu (giriş kartı ve Sistem Rehberi) */
  aciklama: string
  /** Bu sayfayı kullanan roller (Sistem Rehberi'nde gruplamak için) */
  roller: Rol[]
  adimlar: RehberAdimi[]
}

const DERS_VERENLER: Rol[] = ['OgretimUyesi', 'BolumBaskani', 'Dekanlik']
const BIRIM: Rol[] = ['BolumBaskani', 'Dekanlik']

const UST_BAR: RehberAdimi[] = [
  {
    hedef: 'rehber-dugmesi', baslik: 'Rehber',
    aciklama: 'Her sayfada bulunan bu düğme, bulunduğunuz ekranın tanıtım turunu yeniden başlatır veya dört rolün bütün ekranlarını anlatan Sistem Rehberi\'ni açar.',
  },
  {
    hedef: 'kullanici-menusu', baslik: 'Kullanıcı menüsü',
    aciklama: 'Adınız ve rolünüz burada görünür. Menüden ana sayfanıza, bölüm panosuna, işlem geçmişine, yetkiniz varsa yönetim ekranlarına geçer, şifrenizi değiştirir veya güvenli çıkış yaparsınız.',
  },
]

export const SAYFA_REHBERLERI: Record<string, SayfaRehberi> = {
  // ───────────────────────────── Öğretim elemanı
  panom: {
    baslik: 'Derslerim',
    aciklama: 'Öğretim elemanının ana sayfası. Seçilen akademik yılda sorumlusu veya yardımcısı olduğunuz bütün dersler kart olarak listelenir; sınav girişine, analizlere ve dönem raporlarına buradan ulaşılır.',
    roller: DERS_VERENLER,
    adimlar: [
      ...UST_BAR,
      { hedef: 'panom-baslik', baslik: 'Derslerim', aciklama: 'Bu sayfa sizin çalışma masanızdır: sistemde yaptığınız her işlem bir dersin içinden başlar.' },
      { hedef: 'panom-bolum-panosu', baslik: 'Bölüm Panosu bağlantısı', aciklama: 'Bölüm başkanları kendi derslerinin yanında bölümün bütün derslerini, sınav sonuçlarını ve tamamlanma durumunu Bölüm Panosu\'nda izler.' },
      { hedef: 'panom-cop-kutusu', baslik: 'Çöp Kutusu', aciklama: 'Kendi derslerinizde silinen kayıtları geri aldığınız yer. Bütün rollerde Çöp Kutusu\'na bu düğmeyle ulaşılır.' },
      { hedef: 'panom-yil', baslik: 'Akademik yıl seçimi', aciklama: 'Geçmiş yılların derslerine buradan dönersiniz. Arşivlenmiş dönemlerin dersleri salt okunur açılır: analizler ve raporlar incelenebilir, notlar değiştirilemez.' },
      { hedef: 'ders-karti', baslik: 'Ders kartı', aciklama: 'Dersin kodu, adı, dönemi, sınıfı ve öğretim türü görünür. Karta tıklayınca dersin sayfası açılır; sınav girişi ve raporlar oradan yapılır.' },
      { hedef: 'ders-karti-sinavlar', baslik: 'Sınav durumları', aciklama: 'Vize, Final ve Bütünleme etiketleri sınavın durumunu renkle gösterir: yeşil girildi, sarı girişi devam ediyor, gri henüz girilmedi.' },
      { hedef: 'ders-karti-sil', baslik: 'Dersi sil', aciklama: 'Yalnızca dersin sorumlu öğretim elemanı görür. Silinen ders çöp kutusuna taşınır ve gerekirse oradan geri alınır.' },
      { hedef: 'yeni-ders', baslik: 'Yeni Ders Ekle', aciklama: 'Bologna aktarımında olmayan bir dersi elle açmak içindir: kod, ad, dönem, sınıf ve öğretim türü girilir. Dersi açan kişi otomatik olarak sorumlu öğretim elemanı olur.' },
    ],
  },

  ders: {
    baslik: 'Ders Sayfası',
    aciklama: 'Bir dersin bütün işleri bu sayfada toplanır: ders ekibi, Bologna bilgileri, soru bankası, vize, final ve bütünleme girişi, dönem değerlendirmesi, değerlendirme planı, önceki dönemlerle karşılaştırma ve MÜDEK sürekli iyileştirme kayıtları.',
    roller: DERS_VERENLER,
    adimlar: [
      { hedef: 'ders-ekip', baslik: 'Ders ekibi', aciklama: 'Lacivert etiket dersin sorumlu öğretim elemanıdır, açık mavi etiketler yardımcılardır. Yardımcılar sınav girişinin bütün adımlarını yapabilir; değerlendirme planını düzenleyip değerlendirme metnini yazabilir ve raporu da gönderebilirler. Dersi silmek ve yardımcıları belirlemek sorumluya aittir. Kalabalık ekiplerde "+N yardımcı" ile tamamı açılır.' },
      { hedef: 'ders-bologna', baslik: 'Bologna Bilgileri', aciklama: 'Dersin AKTS, kredi, haftalık saatleri, öğrenme çıktıları ve her öğrenme çıktısının bölümün program çıktılarına katkı düzeyi (1-5). Sınav analizindeki program çıktısı başarısı bu katkılarla hesaplanır.' },
      { hedef: 'ders-soru-bankasi', baslik: 'Soru Bankası', aciklama: 'Dersin sınavlarında sorulan sorular dönemler boyunca burada birikir. Her sorunun hangi sınavlarda kullanıldığı ve güçlük, ayırt edicilik istatistikleri görülür; tekrar kullanılan sorular işaretlenir.' },
      { hedef: 'ders-islem-gecmisi', baslik: 'İşlem Geçmişi', aciklama: 'Bu dersteki işlemlerin kaydı: kim, ne zaman, neyi değiştirdi. Puan, cevap anahtarı, plan, ekip ve rapor durumu değişikliklerinde önceki ve yeni değer yan yana görülür. Sorumlu öğretim elemanı yardımcılarının işlemlerini de görür.' },
      { hedef: 'ders-yardimcilar', baslik: 'Yardımcıları düzenle', aciklama: 'Sorumlu öğretim elemanı derse yardımcı (ör. araştırma görevlisi) ekler veya çıkarır. Bölüm başkanı da Bölüm Panosu\'ndan ders ekibini düzenleyebilir.' },
      { hedef: 'sinav-karti-Vize', baslik: 'Ara Sınav (Vize)', aciklama: 'Karta tıklayınca menü açılır: yeni sınav girişi başlatılır, yarım kalan girişe devam edilir, girilmiş sınav düzenlenir veya analiz raporu açılır. Girişte çoktan seçmeli (optik), açık uçlu veya karma biçim seçilir.' },
      { hedef: 'sinav-karti-Final', baslik: 'Final', aciklama: 'Vize ile aynı adımlarla girilir. Vize ve final girilince dönem değerlendirmesi açılır.' },
      { hedef: 'sinav-karti-Butunleme', baslik: 'Bütünleme', aciklama: 'Yalnızca bütünleme hakkı olan öğrencilerin listesiyle girilir. Bütünleme notu, dönem notunda finalin yerine geçer.' },
      { hedef: 'donem-karti', baslik: 'Dönem Değerlendirme', aciklama: 'Vize ve final (veya bütünleme) girilince açılır. Öğrencilerin ağırlıklı dönem notları, harf notları, öğrenme çıktılarının dönem başarısı ve resmî dönem raporu buradadır.' },
      { hedef: 'degerlendirme-plani', baslik: 'Değerlendirme Planı', aciklama: 'Dönem notu iki gruptan oluşur: Ara Sınav Grubu ve Dönem Sonu Grubu. Her bileşenin grup içi payı ve dönem notuna etkisi ayrı gösterilir; varsa bonus (ek puan) ayrı kutudadır. Plan tanımlanmamışsa yönetmelikteki vize ve final ağırlıkları kullanılır.' },
      { hedef: 'degerlendirme-plani-indir', baslik: 'Planı İndir', aciklama: 'Değerlendirme planını PDF, Word veya Excel belgesi olarak indirir. Menüdeki "Önizle" belgeyi indirmeden ekranda gösterir.' },
      { hedef: 'degerlendirme-plani-duzenle', baslik: 'Plan oluştur / düzenle', aciklama: 'Bileşenler ara sınav veya dönem sonu grubuna eklenir; her grubun içindeki ağırlıklar %100 olur, ara sınav grubunun dönem notuna etkisi belirlenir (dönem sonu = kalan). İsteğe bağlı bonus, dönem notuna en fazla belirlenen puan kadar ek puan verir. Ek bileşenlerin notları kendi not giriş ekranından girilir.' },
      { hedef: 'donem-karsilastirma', baslik: 'Önceki Dönemlerle Karşılaştırma', aciklama: 'Aynı dersin geçmiş dönemleri yan yana gelir: ortalama, başarı oranı, sınav sonuçları ve öğrenme çıktısı başarıları ile değişim okları. Karşılaştırma raporu PDF, Word veya Excel olarak indirilir.' },
      { hedef: 'surekli-iyilestirme', baslik: 'Sürekli İyileştirme (MÜDEK)', aciklama: 'Başarısı düşük çıktılar için alınan önlemler, uygulandıkları dönem ve sonraki dönemdeki etkileri (önceki ve sonraki başarı) kayıt altına alınır. MÜDEK akreditasyonunun istediği "kapalı döngü" kanıtıdır.' },
      { hedef: 'iyilestirme-rapor', baslik: 'Sürekli İyileştirme Raporu', aciklama: 'Kabul edilmiş iyileştirme önerilerini, önlemleri ve önlemlerin sonraki dönemdeki etkilerini tek belgede PDF, Word veya Excel olarak indirir; akreditasyon (MÜDEK) dosyasına doğrudan eklenebilir. Excel\'in ilk sayfası bölümün çok sütunlu MÜDEK kayıt formudur. Menüdeki "Önizle" belgeyi indirmeden ekranda gösterir.' },
      { hedef: 'iyilestirme-yeni', baslik: 'Yeni Önlem', aciklama: 'Hedef öğrenme veya program çıktısı, görülen sorun ve alınacak önlem yazılarak kaydedilir. Analiz ekranında kabul edilen yapay zekâ önerileri de tek tıkla önleme dönüştürülebilir.' },
    ],
  },

  // ───────────────────────────── Sınav girişi (5 adım + analiz)
  'sinav-1': {
    baslik: 'Sınav Girişi · 1. Adım: Dosya Yükleme',
    aciklama: 'Sınav girişi beş adımlı bir sihirbazdır; her adım tamamlanmadan sonrakine geçilmez. İlk adımda optik okuyucunun ürettiği cevap dosyası ve OBİS\'ten alınan sınıf listesi yüklenir (açık uçlu sınavda yalnızca sınıf listesi).',
    roller: DERS_VERENLER,
    adimlar: [
      { hedef: 'sinav-adimlar', baslik: 'Adım göstergesi', aciklama: 'Beş adım ve durumları: yeşil tamamlandı, altın şu anki adım, gri henüz sırası gelmedi. Tamamlanmış adımlara buradan geri dönülür.' },
      { hedef: 'sinav1-tarih', baslik: 'Sınav tarihi', aciklama: 'Sınavın yapıldığı gün girilir; bütün raporlarda bu tarih yer alır. Sonradan buradan düzeltilebilir, notlar etkilenmez.' },
      { hedef: 'sinav1-sablon', baslik: 'Optik form şablonu', aciklama: 'Optik dosyasındaki her satırın hangi sütununda öğrenci numarası, kitapçık türü ve cevapların bulunduğunu tanımlar. Bölümün varsayılan şablonu hazır seçili gelir; farklı form kullanıldıysa bölüm başkanının tanımladığı başka şablon seçilir.' },
      { hedef: 'sinav1-optik', baslik: 'Optik dosyası', aciklama: 'Optik okuyucunun ürettiği .txt veya .dat dosyası seçilir. Dosya hemen okunur ve kaç kâğıt bulunduğu, hatalı kodlamalar önizlemede gösterilir.' },
      { hedef: 'sinav1-okunan', baslik: 'Okunan kâğıtlar', aciklama: 'Dosyadan okunan her kâğıdın öğrenci numarası, kitapçığı ve cevapları satır satır görünür. Boş veya bozuk kodlanmış alanlar renkle işaretlenir; yüklemeden önce dosyanın doğru okunduğunu buradan denetlersiniz.' },
      { hedef: 'sinav1-liste', baslik: 'Sınıf listesi', aciklama: 'OBİS\'ten indirilen orijinal Excel listesi doğrudan yüklenir; sistem başlık satırını kendisi bulur. İki şube varsa iki liste yüklenir ve birleştirilir.' },
      { hedef: 'sinav1-soru-dosyasi', baslik: 'Soru dosyası (isteğe bağlı)', aciklama: 'Sınavın Word veya PDF soru kâğıdı yüklenirse yapay zekâ soruları okur: cevap anahtarını ve soru–öğrenme çıktısı eşleştirmesini öneri olarak hazırlar. Birden fazla kitapçık varsa "B Kitapçığının Soru Dosyasını Ekle" ile her kitapçığın dosyası ayrı yüklenir; yapay zekâ bu dosyalardan soruların A kitapçığındaki karşılığını bulur. Öneriler siz onaylamadan uygulanmaz.' },
      { hedef: 'sinav1-ileri', baslik: 'İleri', aciklama: 'Dosyalar kaydedilir ve uyarılar (listede olmayan numaralar, mükerrer kâğıtlar gibi) gösterilir. Uyarıları gördükten sonra cevap anahtarı adımına geçilir.' },
    ],
  },
  'sinav-2': {
    baslik: 'Sınav Girişi · 2. Adım: Cevap Anahtarı',
    aciklama: 'Çoktan seçmeli sınavda her kitapçığın doğru cevapları, açık uçlu sınavda soru sayısı ve soru puanları, karma sınavda ikisi birden tanımlanır. Puanlama bu bilgilerle yapılır.',
    roller: DERS_VERENLER,
    adimlar: [
      { hedef: 'sinav-adimlar', baslik: 'Adım göstergesi', aciklama: 'Şu anda ikinci adımdasınız; birinci adıma dönüp dosyaları değiştirebilirsiniz.' },
      { hedef: 'sinav2-soru-dosyasi', baslik: 'Soru dosyasından ayrıştır (yapay zekâ)', aciklama: 'Yüklenen soru kâğıdından cevap anahtarı çıkarılır ve öneri olarak gösterilir. Öğrenci bilgisi gönderilmez; yalnızca soru metni işlenir. Aktarılan cevapları kontrol edip kaydettiğinizde anahtar kesinleşir.' },
      { hedef: 'sinav2-ayarlar', baslik: 'Sınav ayarları', aciklama: 'Toplam puan, soru sayısı ve kitapçık sayısı (A, B, …) belirlenir. "Puanları Dinamik Dağıt" toplam puanı sorulara eşit böler; işaret kaldırılırsa her soruya ayrı puan verilir. "Birden fazla şıkkı doğru kabul et" bir soruda birden çok doğru şık tanımlamayı sağlar.' },
      { hedef: 'sinav2-kitapcik', baslik: 'Kitapçık anahtarı', aciklama: 'Her soru için doğru şık işaretlenir. Bir soru iptal edilirse puanı bütün öğrencilere verilir. Sayaç kaç cevabın girildiğini gösterir.' },
      { hedef: 'sinav2-eslestirme', baslik: 'Kitapçık eşleştirme', aciklama: 'B, C… kitapçığındaki her sorunun ve şıkkın A kitapçığındaki karşılığı belirlenir. Kitapçığın soru dosyasını yüklerseniz yapay zekâ eşleştirmeyi önerir; her satırı elle değiştirebilirsiniz. Kontrol isteyen satırlar sarı, cevabı uyuşmayanlar kırmızı görünür. Önerilen eşleştirme siz onaylamadan kaydedilmez.' },
      { hedef: 'sinav2-anahtar-cikar', baslik: 'Anahtarı A kitapçığından çıkar', aciklama: 'Eşleştirme tamamlanınca bu kitapçığın doğru cevapları A kitapçığının anahtarından hesaplanır; ikinci bir anahtar girmeniz gerekmez.' },
      { hedef: 'sinav2-klasik', baslik: 'Klasik sorular (karma sınav)', aciklama: 'Karma sınavda test kısmının yanında klasik soruların sayısı ve puanları tanımlanır; klasik puanlar not düzenleme adımında Excel şablonuyla yüklenir.' },
      { hedef: 'sinav2-acik-ayar', baslik: 'Soru sayısı ve maksimum puan (açık uçlu)', aciklama: 'Açık uçlu sınavın soru sayısı ve her sorunun puanı girilir; toplam sınav puanına eşit olmalıdır.' },
      { hedef: 'sinav2-acik-kaydet', baslik: 'Kaydet ve ilerle', aciklama: 'Soru ayarları kaydedilir ve not yükleme adımına geçilir.' },
      { hedef: 'sinav2-kaydet', baslik: 'Kaydet ve İleri', aciklama: 'Bütün cevaplar girildiğinde etkinleşir. Kâğıtlar anahtara göre puanlanır ve veri eşleştirme adımına geçilir.' },
    ],
  },
  'sinav-3': {
    baslik: 'Sınav Girişi · 3. Adım: Veri Eşleştirme',
    aciklama: 'Optik kâğıtlar sınıf listesindeki öğrencilerle eşleştirilir. Numarası birebir tutanlar kendiliğinden eşleşir; yanlış kodlanmış numaralar için sistem benzer numaralı öğrenciyi önerir ve onayınızı bekler. Açık uçlu sınavda bu adım not yüklemedir.',
    roller: DERS_VERENLER,
    adimlar: [
      { hedef: 'sinav-adimlar', baslik: 'Adım göstergesi', aciklama: 'Üçüncü adım: kâğıtlar öğrencilere bağlanmadan notlar oluşmaz.' },
      { hedef: 'sinav3-sayaclar', baslik: 'Sayaçlar', aciklama: 'Sınıf mevcudu, okunan kâğıt sayısı ve eşleşen kâğıt sayısı. Eşleşen sayısı kâğıt sayısına ulaştığında adım tamamlanabilir.' },
      { hedef: 'sinav3-oneriler', baslik: 'Onay bekleyen eşleşmeler', aciklama: 'Öğrenci numarasını bir iki hane yanlış kodlamış kâğıtlar için sistemin önerdiği öğrenciler. Uygun olanları tek tek veya toplu onaylarsınız; hiçbir öneri onaysız uygulanmaz.' },
      { hedef: 'sinav3-elle', baslik: 'Elle eşleştirme', aciklama: 'Eşleşmemiş kâğıtlar ve eşleşmemiş öğrenciler yan yana listelenir. Bir kâğıt ve bir öğrenci seçip eşleştirirsiniz; kime ait olmadığı anlaşılan kâğıt göz ardı edilebilir.' },
      { hedef: 'sinav3-tamam', baslik: 'Bütün kâğıtlar eşleşti', aciklama: 'Bekleyen kâğıt kalmadığında bu onay görünür ve bir sonraki adıma geçilebilir.' },
      { hedef: 'sinav3-eslesenler', baslik: 'Eşleşen kâğıtlar', aciklama: 'Yapılan bütün eşleşmelerin listesi. Yanlış yapılmış bir eşleşme buradan kaldırılarak düzeltilir.' },
      { hedef: 'sinav3-sifirla', baslik: 'Sıfırla', aciklama: 'Elle yapılan bütün eşleşmeleri ve göz ardı etmeleri geri alır, otomatik eşleştirmeyi baştan çalıştırır.' },
      { hedef: 'sinav3-acik-sablon', baslik: 'Not şablonunu indir (açık uçlu)', aciklama: 'Sınıf listesinden üretilen Excel şablonu indirilir: her öğrenci bir satır, her soru bir sütundur. Soru puanları bu şablona girilir.' },
      { hedef: 'sinav3-acik-yukle', baslik: 'Doldurulmuş şablonu yükle', aciklama: 'Doldurulan dosya yüklenir; geçersiz puanlar ve listede olmayan numaralar ayrıca bildirilir.' },
      { hedef: 'sinav3-acik-ileri', baslik: 'İleri', aciklama: 'Notlar yüklendikten sonra not düzenleme adımına geçilir.' },
      { hedef: 'sinav3-ileri', baslik: 'İleri', aciklama: 'Bütün kâğıtlar eşleşince etkinleşir ve notlar oluşturulur.' },
    ],
  },
  'sinav-4': {
    baslik: 'Sınav Girişi · 4. Adım: Not Düzenleme',
    aciklama: 'Hesaplanan notlar gözden geçirilir. Bir notu değiştirmek, bonus vermek veya proje puanı eklemek gerekçe ister; her değişiklik eski ve yeni değeriyle, kimin yaptığıyla birlikte geçmişe yazılır.',
    roller: DERS_VERENLER,
    adimlar: [
      { hedef: 'sinav-adimlar', baslik: 'Adım göstergesi', aciklama: 'Dördüncü adım: tamamlanmış bir sınav düzenlenmek istendiğinde de doğrudan bu adım açılır.' },
      { hedef: 'sinav4-klasik-not', baslik: 'Klasik not dosyası (karma sınav)', aciklama: 'Klasik soruların not şablonu indirilir, doldurulur ve yüklenir; test puanıyla toplanarak sınav notu oluşur.' },
      { hedef: 'sinav4-proje', baslik: 'Proje Notları Yükle', aciklama: 'Sınav notuna eklenecek proje veya ödev puanları Excel dosyasıyla toplu yüklenir.' },
      { hedef: 'sinav4-bonus', baslik: 'Bonus Ekle', aciklama: 'Seçilen öğrencilere gerekçesiyle ek puan verilir (ör. hatalı bir soru için).' },
      { hedef: 'sinav4-gecmis', baslik: 'Değişiklik Geçmişi', aciklama: 'Bu sınavda yapılan bütün not değişiklikleri: öğrenci, eski not, yeni not, gerekçe, yapan kişi ve tarih. Kayıtlar silinemez.' },
      { hedef: 'sinav4-arama', baslik: 'Öğrenci arama', aciklama: 'Tablo öğrenci numarası veya adla anında süzülür.' },
      { hedef: 'sinav4-tablo', baslik: 'Öğrenci not tablosu', aciklama: 'Her öğrencinin doğru/yanlış/boş sayıları, ham puanı, eklemeleri, düzeltilmiş puanı ve harf notu. Sütun başlığına tıklanarak sıralanır; kalem simgesiyle not gerekçe yazılarak değiştirilir veya ham puana döndürülür. Satırlar seçilerek toplu bonus verilebilir.' },
      { hedef: 'sinav4-ozet', baslik: 'Özet istatistikler', aciklama: 'Giren öğrenci sayısı, ortalama, medyan, standart sapma, en düşük ve en yüksek not. Değişiklik yaptıkça anında güncellenir.' },
      { hedef: 'sinav4-excel', baslik: 'Not Listesi', aciklama: 'Öğrenci notlarını ve gerekçeli not değişikliklerini PDF, Word veya Excel olarak indirir. Excel dosyası OBİS aktarımına uygundur; indirme işlem kaydına yazılır. Menüdeki "Önizle" belgeyi indirmeden ekranda gösterir.' },
      { hedef: 'sinav4-sil', baslik: 'Sınavı sil', aciklama: 'Dersin sorumlusu ve yardımcıları silebilir. Silinen sınav çöp kutusuna taşınır ve oradan geri alınabilir.' },
      { hedef: 'sinav4-ileri', baslik: 'İleri', aciklama: 'Notlar onaylanır ve öğrenme çıktıları adımına geçilir.' },
    ],
  },
  'sinav-5': {
    baslik: 'Sınav Girişi · 5. Adım: Öğrenme Çıktıları',
    aciklama: 'Her soru, ölçtüğü öğrenme çıktısıyla ilişkilendirilir. Bu eşleştirme sayesinde sınav yalnızca not üretmez; dersin hangi çıktısının ne kadar kazanıldığını da ölçer ve Bologna\'daki katkı düzeyleriyle program çıktısı başarısı hesaplanır.',
    roller: DERS_VERENLER,
    adimlar: [
      { hedef: 'sinav-adimlar', baslik: 'Adım göstergesi', aciklama: 'Son adım: kaydettiğinizde sınav tamamlanır ve analiz raporu açılır.' },
      { hedef: 'sinav5-kitapcik', baslik: 'Kitapçık eşleştirmesi', aciklama: 'Birden çok kitapçık varsa eşleştirmenin tamamlanıp tamamlanmadığını gösterir. Eşleştirme Cevap Anahtarı adımında yapılır; düğme o adımı açar. Öğrenme çıktıları A kitapçığının soru numaralarıyla eşlenir.' },
      { hedef: 'sinav5-yeni-cikti', baslik: 'Öğrenme çıktısı ekle', aciklama: 'Dersin öğrenme çıktıları Bologna bilgilerinden tek tıkla getirilir; gerekirse yeni bir çıktı açıklaması yazılarak eklenir.' },
      { hedef: 'sinav5-yz', baslik: 'Yapay zekâ önerisi', aciklama: 'Yapay zekâ soru metinlerini ve çıktı açıklamalarını karşılaştırarak her sorunun hangi çıktıyı ölçtüğünü önerir. Önerileri tek tek kabul eder, düzenler veya silersiniz; kabul edilenler matrise işlenir.' },
      { hedef: 'sinav5-matris', baslik: 'Çıktı – soru matrisi', aciklama: 'Hücreye tıklayarak soruyu çıktıyla ilişkilendirirsiniz: B birincil (sorunun asıl ölçtüğü), İ ikincil çıktıdır. Bir soru birden çok çıktıyı ölçüyorsa puanı paylara bölünür; aynı puan iki kez sayılmaz.' },
      { hedef: 'sinav5-analiz', baslik: 'Kaydet ve Analizi Gör', aciklama: 'Eşleştirme kaydedilir, sınav tamamlanır ve sınav analiz raporu açılır.' },
    ],
  },

  analiz: {
    baslik: 'Sınav Analiz Raporu',
    aciklama: 'Tamamlanan sınavın bütün istatistikleri tek sayfada: genel sonuçlar, puan ve harf notu dağılımları, soru ve şık analizleri, madde analizi, öğrenme ve program çıktısı başarıları, yapay zekâ destekli iyileştirme önerileri ve resmî değerlendirme formu.',
    roller: DERS_VERENLER,
    adimlar: [
      { hedef: 'rapor-gonderim', baslik: 'Bölüm Başkanlığına Gönderim', aciklama: 'Rapor oluşturulduğu anda bölüm başkanlığına açılmaz. Durum rozeti raporun nerede olduğunu gösterir: Taslak (yalnızca ders ekibi görür), Onay bekliyor, Revizyon istendi, Onaylandı. Gönderim geçmişinde kimin ne zaman ne yaptığı ve notları görünür.' },
      { hedef: 'rapor-gonder', baslik: 'İncele ve Gönder', aciklama: 'Açılan pencerede raporun bölüm başkanlığına gidecek hâli ve otomatik kontroller (eksik metin, analizle uyuşmayan sayılar, eşleştirilmemiş sorular) görünür. Düzeltme gerekiyorsa pencere kapatılıp düzeltilir; "Raporu inceledim" kutusu işaretlenmeden rapor gönderilemez. Bölüm başkanı ve dekanlık raporu ancak gönderildikten sonra görür. Gönderilmiş raporun içeriği kilitlenir; değişiklik için "Gönderimi Geri Çek" kullanılır.' },
      { hedef: 'rapor-onayla', baslik: 'Onayla (bölüm başkanı)', aciklama: 'Bölüm başkanı gönderilen raporu inceleyip onaylar; rapor resmî değerlendirme raporu olur ve artık değiştirilemez.' },
      { hedef: 'rapor-revizyon', baslik: 'Revizyon İste (bölüm başkanı)', aciklama: 'Bölüm başkanı gerekçesini yazarak düzeltme ister; rapor öğretim elemanına döner, gerekçe kartta görünür. Öğretim elemanı düzeltip yeniden gönderir.' },
      { hedef: 'analiz-yazdir', baslik: 'Yazdır', aciklama: 'Sayfayı düğmeler ve menüler olmadan, yazıcıya uygun düzenle yazdırır.' },
      { hedef: 'analiz-sinav-raporu', baslik: 'Sınav Raporu', aciklama: 'Kurumsal üst bilgili, grafikli ve imza alanlı sınav raporunu PDF, Word veya Excel olarak indirir. Yalnızca bir bölüm gerekiyorsa o bölümün başlığındaki "İndir" düğmesi kullanılır. Öğrenci kimlikleri gizlidir. Menüdeki "Önizle" belgeyi indirmeden ekranda gösterir.' },
      { hedef: 'analiz-resmi-form', baslik: 'Resmî Form', aciklama: 'Bölümün "Sınav Başarısı Analiz ve Değerlendirme Formu"nu kendiliğinden doldurulmuş olarak PDF, Word veya Excel biçiminde indirir. Menüdeki "Önizle" belgeyi indirmeden ekranda gösterir.' },
      { hedef: 'analiz-kimlikli-form', baslik: 'Kimlikli Form', aciklama: 'Yalnızca dersin öğretim elemanları görür. Öğrenci adlarıyla birlikte indirilir (örnek kâğıtları bulmak ve arşiv için); her indirme işlem kaydına yazılır.' },
      { hedef: 'analiz-kartlar', baslik: 'Genel sonuçlar', aciklama: 'Toplam ve sınava giren öğrenci sayısı, katılım oranı, ortalama, başarı oranı (geçme sınırı ve üstü) ve soru sayısı veya dağılım ölçüleri.' },
      { hedef: 'analiz-genel-bilgiler', baslik: 'Genel bilgiler', aciklama: 'Sınavın biçimi, kitapçık sayısı, okunan ve eşleşen kâğıt sayıları gibi künye bilgileri.' },
      { hedef: 'analiz-ogrenci', baslik: 'Öğrenci performans incelemesi', aciklama: 'Bir öğrenci seçildiğinde soru soru cevapları, aldığı puanlar ve öğrenme çıktısı başarıları görünür. Öğrenciye özel performans raporu buradan indirilir.' },
      { hedef: 'analiz-puan-dagilimi', baslik: 'Puan dağılımı grafiği', aciklama: 'Öğrencilerin 10\'ar puanlık aralıklara dağılımı ile en düşük, en yüksek, medyan ve standart sapma. Sınavın zorluğunu ve ayırt ediciliğini bir bakışta gösterir.' },
      { hedef: 'analiz-soru-basarisi', baslik: 'Soru bazlı başarı', aciklama: 'Her sorunun doğru, yanlış ve boş oranları. Herkesin yanıldığı veya herkesin bildiği sorular kolayca fark edilir.' },
      { hedef: 'analiz-sik-dagilimi', baslik: 'Şık dağılımı', aciklama: 'Her sorunun her şıkkının kaç kez işaretlendiği. Hiç seçilmeyen çeldiriciler ve doğru cevaptan daha çok seçilen yanlış şıklar anahtar hatasını ortaya çıkarır.' },
      { hedef: 'analiz-ornek-kagitlar', baslik: 'Örnek kâğıtlar', aciklama: 'Yüksek, orta (medyana en yakın) ve düşük başarı gruplarından örnek kâğıtlar seçilir; her kâğıtta öğrencinin cevapları, doğru cevaplar, doğru/yanlış/boş ve puanı görülür. MÜDEK ve kalite süreçleri bu örnekleri ister.' },
      { hedef: 'analiz-ornek-sayisi', baslik: 'Grup başına kâğıt sayısı', aciklama: 'Her gruptan kaç kâğıt seçileceği 1 ile 10 arasında belirlenir; seçim sınava kaydedilir ve Sınav Raporu\'nda da kullanılır. Bir öğrenci yalnızca bir grupta yer alır; sınava girenler azsa sayı kendiliğinden kısalır.' },
      { hedef: 'analiz-ornek-raporu', baslik: 'Örnek Kâğıt Raporu', aciklama: 'Seçim kuralı, özet tablo ve her kâğıdın soru soru dökümü PDF, Word veya Excel olarak indirilir; ders dosyasına eklenir. Menüdeki "Önizle" belgeyi indirmeden ekranda gösterir.' },
      { hedef: 'analiz-harf-notu', baslik: 'Harf notu dağılımı', aciklama: 'Sınav puanının Selçuk Üniversitesi mutlak değerlendirme sistemine göre harf notlarına (AA … FF) dağılımı.' },
      { hedef: 'analiz-madde', baslik: 'Madde analizi', aciklama: 'Her sorunun güçlük indeksi (p), ayırt edicilik indeksi (D; üst ve alt %27\'lik gruplar) ve sınavın güvenirlik katsayısı (Cronbach alfa). Ayırt ediciliği düşük sorular gözden geçirilmek üzere işaretlenir.' },
      { hedef: 'analiz-ogrenme-ciktilari', baslik: 'Öğrenme çıktıları ve soru eşleşmeleri', aciklama: 'Her öğrenme çıktısının ilişkili soruları, toplam puanı ve başarı oranı. %50 eşiğinin altında kalan veya yeterli öğrencinin ölçülmediği çıktılar işaretlenir. Satıra tıklayınca ayrıntı açılır.' },
      { hedef: 'analiz-program-ciktilari', baslik: 'Program çıktısı başarısı', aciklama: 'Bölümün program çıktılarının bu sınavdaki başarısı: katkı veren öğrenme çıktılarının başarıları, Bologna\'daki katkı düzeyleriyle ağırlıklandırılarak hesaplanır.' },
      { hedef: 'analiz-oneriler', baslik: 'İyileştirme önerileri', aciklama: 'Başarısı düşük çıktılar ve sorunlu sorular için iyileştirme önerileri. Her öneri kabul edilir, düzenlenir veya reddedilir; kabul edilen öneri MÜDEK sürekli iyileştirme önlemine dönüştürülebilir.' },
      { hedef: 'analiz-oneri-uret', baslik: 'Yapay zekâ ile öneri üret', aciklama: 'Yapay zekâ sınavın istatistiklerini (öğrenci kimlikleri olmadan) inceler ve somut öneriler yazar. Önerideki sayılar analizle karşılaştırılır; tutarsızlık varsa uyarı verilir.' },
      { hedef: 'analiz-kendi-oneri', baslik: 'Kendi önerim', aciklama: 'Öğretim elemanı kendi gözlemine dayanan bir öneriyi de aynı listeye ekleyebilir.' },
      { hedef: 'analiz-soru-bankasi', baslik: 'Soru bankasına ekle', aciklama: 'Bu sınavın soruları istatistikleriyle birlikte dersin soru bankasına eklenir; sonraki dönemlerde tekrar kullanım izlenir.' },
      { hedef: 'analiz-degerlendirme', baslik: 'Sınavın değerlendirmesi', aciklama: 'Resmî formun son bölümündeki değerlendirme metni. Boş bırakılırsa sistemin istatistiklerden ürettiği otomatik metin kullanılır.' },
      { hedef: 'analiz-yz-taslak', baslik: 'Yapay zekâ ile taslak oluştur', aciklama: 'Yapay zekâ sınav sonuçlarını yorumlayan bir değerlendirme taslağı yazar; taslaktaki her sayı analizle denetlenir. Kaydetmeden önce dilediğiniz gibi düzenlersiniz; hangi modelin yazdığı kayda geçer.' },
      { hedef: 'analiz-otomatik-metin', baslik: 'Otomatik metni kullan', aciklama: 'Yapay zekâ kullanmadan, kurallarla üretilen standart değerlendirme metnini düzenleme alanına getirir.' },
    ],
  },

  donem: {
    baslik: 'Dönem Değerlendirmesi',
    aciklama: 'Dersin dönem sonu tablosu: vize, final ve bütünleme notlarından ağırlıklı dönem notu ve harf notu hesaplanır; öğrenme çıktılarının dönem başarısı, yapay zekâ dönem yorumu ve resmî raporlar bu sayfadadır.',
    roller: DERS_VERENLER,
    adimlar: [
      { hedef: 'rapor-gonderim', baslik: 'Bölüm Başkanlığına Gönderim', aciklama: 'Rapor oluşturulduğu anda bölüm başkanlığına açılmaz. Durum rozeti raporun nerede olduğunu gösterir: Taslak (yalnızca ders ekibi görür), Onay bekliyor, Revizyon istendi, Onaylandı. Gönderim geçmişinde kimin ne zaman ne yaptığı ve notları görünür.' },
      { hedef: 'rapor-gonder', baslik: 'İncele ve Gönder', aciklama: 'Açılan pencerede raporun bölüm başkanlığına gidecek hâli ve otomatik kontroller (eksik metin, analizle uyuşmayan sayılar, eşleştirilmemiş sorular) görünür. Düzeltme gerekiyorsa pencere kapatılıp düzeltilir; "Raporu inceledim" kutusu işaretlenmeden rapor gönderilemez. Bölüm başkanı ve dekanlık raporu ancak gönderildikten sonra görür. Gönderilmiş raporun içeriği kilitlenir; değişiklik için "Gönderimi Geri Çek" kullanılır.' },
      { hedef: 'rapor-onayla', baslik: 'Onayla (bölüm başkanı)', aciklama: 'Bölüm başkanı gönderilen raporu inceleyip onaylar; rapor resmî değerlendirme raporu olur ve artık değiştirilemez.' },
      { hedef: 'rapor-revizyon', baslik: 'Revizyon İste (bölüm başkanı)', aciklama: 'Bölüm başkanı gerekçesini yazarak düzeltme ister; rapor öğretim elemanına döner, gerekçe kartta görünür. Öğretim elemanı düzeltip yeniden gönderir.' },
      { hedef: 'donem-rapor', baslik: 'Dönem Raporu', aciklama: 'Dönem sonuçlarının resmî raporunu PDF, Word veya Excel olarak indirir; öğrenci kimlikleri gizlidir. Tek bir bölüm için o bölümün başlığındaki "İndir" düğmesi kullanılır. Menüdeki "Önizle" belgeyi indirmeden ekranda gösterir.' },
      { hedef: 'donem-cikti-raporu', baslik: 'Çıktı Raporu', aciklama: 'Öğrenme ve program çıktılarının dönem başarısını anlatan rapor; akreditasyon dosyası için hazırlanmıştır. Menüdeki "Önizle" belgeyi indirmeden ekranda gösterir.' },
      { hedef: 'donem-kimlikli', baslik: 'Kimlikli rapor', aciklama: 'Öğrenci adlarıyla birlikte dönem raporu; yalnızca dersin öğretim elemanları indirebilir ve indirme kayda geçer.' },
      { hedef: 'donem-excel', baslik: 'Ayrıntılı Excel', aciklama: 'Dört sayfalık ayrıntılı dönem analizi: öğrenci notları, sınav özetleri, harf dağılımı ve çıktı başarıları.' },
      { hedef: 'donem-kartlar', baslik: 'Dönem özeti', aciklama: 'Öğrenci sayısı, ağırlıklı ortalama, başarı oranı ve kullanılan sınav ağırlıkları veya değerlendirme planı.' },
      { hedef: 'donem-sinav-ortalamalari', baslik: 'Sınav ortalamaları', aciklama: 'Vize, final ve bütünleme ortalamalarının karşılaştırması.' },
      { hedef: 'donem-basari-ozeti', baslik: 'Dönem başarı özeti', aciklama: 'Geçen, kalan ve bütünlemeye kalan öğrencilerin sayıları ve oranları.' },
      { hedef: 'donem-harf-notu', baslik: 'Harf notu dağılımı', aciklama: 'Dönem notlarının harf notlarına dağılımı (Selçuk Üniversitesi mutlak değerlendirme).' },
      { hedef: 'donem-puan-dagilimi', baslik: 'Ağırlıklı puan dağılımı', aciklama: 'Ağırlıklı dönem puanlarının aralıklara göre dağılımı.' },
      { hedef: 'donem-ogrenme-ciktilari', baslik: 'Öğrenme çıktıları dönem başarısı', aciklama: 'Her çıktının dönem boyunca bütün sınavlardaki başarısı; hedefin altında kalanlar işaretlenir.' },
      { hedef: 'analiz-program-ciktilari', baslik: 'Program çıktısı dönem başarısı', aciklama: 'Bölümün program çıktılarının bu dersteki dönem başarısı; öğrenme çıktısı başarıları Bologna katkı düzeyleriyle ağırlıklandırılır. %50 hedefinin altında kalanlar işaretlenir.' },
      { hedef: 'donem-yz', baslik: 'Yapay zekâ dönem değerlendirmesi', aciklama: 'Yapay zekâ dönemin sonuçlarını, önceki dönemlerle karşılaştırarak yorumlar ve gerekçeli öneriler sunar. Sayılar denetlenir; öneriler tek tıkla MÜDEK önlemine dönüştürülebilir.' },
      { hedef: 'donem-yz-uret', baslik: 'Yorum üret', aciklama: 'Yeni bir dönem yorumu ister. Öğrenci kimlikleri yapay zekâya gönderilmez.' },
      { hedef: 'donem-ogrenci-listesi', baslik: 'Tüm öğrenci listesi', aciklama: 'Her öğrencinin sınav notları, ağırlıklı dönem notu ve harf notu. Sütun başlıklarına tıklanarak sıralanır.' },
    ],
  },

  bologna: {
    baslik: 'Bologna Bilgileri',
    aciklama: 'Dersin Bologna Bilgi Paketi\'ndeki kimliği: kredi, AKTS, saatler, öğrenme çıktıları ve çıktıların program çıktılarına katkı düzeyleri. Sınav analizindeki program çıktısı hesabı bu tabloya dayanır.',
    roller: DERS_VERENLER,
    adimlar: [
      { hedef: 'bologna-form', baslik: 'Ders Bilgi Formu', aciklama: 'Ders bilgilerini, öğrenme çıktılarını ve program çıktılarına katkı matrisini PDF, Word veya Excel belgesi olarak indirir. Menüdeki "Önizle" belgeyi indirmeden ekranda gösterir.' },
      { hedef: 'bologna-excel-indir', baslik: 'Excel Şablonu', aciklama: 'Dersin Bologna bilgilerini, düzenleyip geri yükleyebileceğiniz Excel şablonu olarak indirir.' },
      { hedef: 'bologna-excel-yukle', baslik: 'Excel\'den yükle', aciklama: 'Düzenlenmiş şablon yüklenince bilgiler forma aktarılır; kaydetmeden önce gözden geçirebilirsiniz.' },
      { hedef: 'bologna-kaydet', baslik: 'Kaydet', aciklama: 'Yapılan değişiklikleri kaydeder. Sınav sorusuyla ilişkilendirilmiş bir öğrenme çıktısı silinemez.' },
      { hedef: 'bologna-ders-bilgileri', baslik: 'Ders bilgileri', aciklama: 'Yarıyıl, ulusal kredi, AKTS, haftalık teorik ve uygulama saatleri ile zorunlu/seçmeli bilgisi.' },
      { hedef: 'bologna-ciktilar', baslik: 'Öğrenme çıktıları ve katkı matrisi', aciklama: 'Her öğrenme çıktısının her program çıktısına katkı düzeyi (1 çok düşük … 5 çok yüksek) seçilir.' },
      { hedef: 'bologna-oc-ekle', baslik: 'Öğrenme çıktısı ekle', aciklama: 'Derse yeni bir öğrenme çıktısı ekler (en fazla 30).' },
      { hedef: 'bologna-program-ciktilari', baslik: 'Program çıktıları', aciklama: 'Bölümün program çıktılarının tam metni; matristeki PÇ numaralarının ne anlama geldiğini gösterir.' },
    ],
  },

  'soru-bankasi': {
    baslik: 'Soru Bankası',
    aciklama: 'Dersin bütün dönemlerdeki sınav soruları ve istatistikleri. Sınav güvenliği için soru metinleri yalnızca dersin öğretim elemanlarına açıktır; bölüm başkanı ve dekanlık istatistikleri görür.',
    roller: DERS_VERENLER,
    adimlar: [
      { hedef: 'banka-ozet', baslik: 'Özet ve filtre', aciklama: 'Bankadaki soru sayısı ve tekrar kullanılan soru sayısı. "Yalnızca tekrar kullanılanlar" ile farklı sınavlarda yeniden sorulan sorular süzülür.' },
      { hedef: 'banka-indir', baslik: 'Soru Bankası Raporu', aciklama: 'Soruları ve her kullanımdaki başarılarını PDF, Word veya Excel olarak indirir. Menüdeki "Önizle" belgeyi indirmeden ekranda gösterir.' },
      { hedef: 'banka-tablo', baslik: 'Soru listesi', aciklama: 'Her sorunun metni, konusu, kullanıldığı sınavlar ve her kullanımdaki güçlük ve ayırt edicilik değerleri. Bir soruya tıklayınca ayrıntısı açılır, kalem simgesiyle düzenlenir.' },
    ],
  },

  bilesen: {
    baslik: 'Bileşen Not Girişi',
    aciklama: 'Değerlendirme planına eklenen ödev, proje, kısa sınav gibi bileşenlerin notları burada girilir ve dönem notuna planlanan ağırlıkla katılır.',
    roller: DERS_VERENLER,
    adimlar: [
      { hedef: 'bilesen-liste', baslik: 'Not Listesi', aciklama: 'Kaydedilmiş notların listesini PDF, Word veya Excel belgesi olarak indirir. Menüdeki "Önizle" belgeyi indirmeden ekranda gösterir.' },
      { hedef: 'bilesen-sablon', baslik: 'Excel şablonu', aciklama: 'Sınıf listesiyle doldurulmuş not şablonunu indirir.' },
      { hedef: 'bilesen-excel-yukle', baslik: 'Excel\'den oku', aciklama: 'Doldurulan şablon yüklenir; önizlemede kontrol edip "Tabloya uygula" ile notlar tabloya aktarılır.' },
      { hedef: 'bilesen-tablo', baslik: 'Not tablosu', aciklama: 'Notlar doğrudan tabloya da yazılabilir. Daha önce kaydedilmiş bir notu değiştirmek gerekçe ister.' },
      { hedef: 'bilesen-kaydet', baslik: 'Kaydet', aciklama: 'Değişen notları kaydeder.' },
      { hedef: 'bilesen-gecmis', baslik: 'Not değişikliği geçmişi', aciklama: 'Bu bileşende yapılmış bütün not değişiklikleri, gerekçeleri ve yapan kişiler.' },
    ],
  },

  // ───────────────────────────── Bölüm başkanı ve dekanlık
  birim: {
    baslik: 'Bölüm Panosu / Bölümleri İzleme',
    aciklama: 'Bölüm başkanı bölümünün bütün derslerini ve sınav sonuçlarını tek tabloda izler. Dekanlık aynı ekranı fakültenin tamamı veya seçtiği bölüm için salt okunur görür. Sonuçlar salt okunurdur: not girişi ve değişikliği dersin öğretim elemanına aittir.',
    roller: BIRIM,
    adimlar: [
      ...UST_BAR,
      { hedef: 'birim-baslik', baslik: 'Pano', aciklama: 'Bölüm başkanı için bölüm, dekanlık için fakülte kapsamındaki bütün dersler.' },
      { hedef: 'birim-bologna', baslik: 'Bologna\'dan Dersleri Getir', aciklama: 'Bölüm başkanı bölümün ders listesini Bologna Bilgi Paketi\'nden veya Excel şablonundan toplu olarak açar ya da günceller.' },
      { hedef: 'birim-pano-indir', baslik: 'Ders Listesi', aciklama: 'Ekrandaki ders, öğretim elemanı ve sınav sonuçları tablosunu PDF, Word veya Excel olarak indirir. Menüdeki "Önizle" belgeyi indirmeden ekranda gösterir.' },
      { hedef: 'birim-rapor', baslik: 'Rapor ve Tamamlanma Takibi', aciklama: 'Hangi dersin değerlendirmesinin eksik olduğunu, ders sonuçlarını ve program çıktısı başarılarını gösteren birim raporuna geçer.' },
      { hedef: 'birim-bolum-secimi', baslik: 'Bölüm seçimi', aciklama: 'Dekanlık tek bir bölümü seçerek o bölümün başkanının gördüğü ekranı salt okunur açar.' },
      { hedef: 'birim-yil', baslik: 'Akademik yıl', aciklama: 'Panoyu geçmiş yıllara göre görüntüler.' },
      { hedef: 'birim-ozet', baslik: 'Pano menüsü', aciklama: 'Soldaki menü panonun dört görünümüdür; her birinin yanında sayısı yazar. Dersler: bölümün bütün dersleri ve sınav sonuçları tablosu. Tamamlanan sınavlar: girişi biten sınavlar, ortalama, başarı ve rapor durumuyla. Girişi devam eden: öğretim elemanının henüz tamamlamadığı sınavlar. Onay bekleyen raporlar: öğretim elemanlarının gönderdiği sınav analizleri ve dönem raporları; satıra basınca rapor açılır, sayfanın üstündeki "Bölüm Başkanlığına Gönderim" kartından onaylanır veya gerekçe yazılarak revizyon istenir.' },
      { hedef: 'birim-bolum-tablosu', baslik: 'Ders tablosu', aciklama: 'Her ders için eğitmenler ve vize, final, bütünleme sonuçları (ortalama, başarı oranı, giren öğrenci sayısı).' },
      { hedef: 'birim-program-ciktilari', baslik: 'Program Çıktıları', aciklama: 'Bölüm başkanı bölümün program çıktılarını tanımlar ve düzenler; dekanlık okur.' },
      { hedef: 'birim-hocalar', baslik: 'Öğretim Elemanları', aciklama: 'Bölümün öğretim elemanları ve seçilen yıldaki dersleri.' },
      { hedef: 'birim-ekip', baslik: 'Ekibi gör / düzenle', aciklama: 'Dersin sorumlu ve yardımcı öğretim elemanları. Bölüm başkanı derse öğretim elemanı atar.' },
      { hedef: 'birim-sinav-hucresi', baslik: 'Sınav sonucu', aciklama: 'Rapor bölüm başkanlığına gönderildiyse ortalama ve başarı görünür; hücreye tıklayınca analiz salt okunur açılır (öğrenci kimlikleri gizli), bölüm başkanı oradan raporu onaylar veya revizyon ister. Gönderilmemiş raporun yalnızca durumu görünür.' },
      { hedef: 'birim-donem-raporu', baslik: 'Dönem raporu', aciklama: 'Gönderilmiş dönem raporunu salt okunur açar ve durumunu (onay bekliyor, onaylandı) gösterir; bölüm başkanı raporu oradan onaylar veya revizyon ister.' },
    ],
  },

  'birim-rapor': {
    baslik: 'Birim Raporu',
    aciklama: 'Bölüm veya fakülte düzeyinde değerlendirmelerin tamamlanma takibi, ders sonuçları ve program çıktısı başarıları. Öğrenci kimliği içermez; kalite komisyonu ve MÜDEK raporları için hazırlanmıştır.',
    roller: BIRIM,
    adimlar: [
      { hedef: 'rapor-filtreler', baslik: 'Filtreler', aciklama: 'Akademik yıl, dönem (güz, bahar veya ikisi) ve dekanlık için bölüm seçilir; bütün tablo ve sayılar seçime göre yenilenir.' },
      { hedef: 'rapor-indir', baslik: 'Rapor İndir', aciklama: 'Raporun tamamını PDF, Word veya Excel olarak indirir; tek bir bölüm için o bölümün başlığındaki "İndir" düğmesi kullanılır. Menüdeki "Önizle" belgeyi indirmeden ekranda gösterir.' },
      { hedef: 'rapor-ozet', baslik: 'Özet', aciklama: 'Değerlendirmesi tamamlanan ders sayısı, dönem sonucu olan öğrenci sayısı, ağırlıklı ortalama ve başarı, hedefin altında kalan öğrenme çıktısı sayısı.' },
      { hedef: 'rapor-bolumler', baslik: 'Bölümlere göre', aciklama: 'Dekanlık görünümünde her bölümün tamamlanma oranı ve sonuçları; bölüm adına tıklayınca rapor o bölüme süzülür.' },
      { hedef: 'rapor-takip', baslik: 'Tamamlanma takibi', aciklama: 'Her ders için zorunlu adımlar: öğretim elemanı atanması, sınavların girilmesi, soru–çıktı eşleştirmesi ve dönem değerlendirmesi. Eksik adımlar sarı ünlemle gösterilir.' },
      { hedef: 'rapor-eksikler', baslik: 'Yalnızca eksik olanlar', aciklama: 'Tabloyu değerlendirmesi tamamlanmamış derslerle sınırlar; takip edilecek dersler bir bakışta görülür.' },
      { hedef: 'rapor-program-ciktilari', baslik: 'Program çıktıları', aciklama: 'Her program çıktısının katkı veren derslerdeki ortalama başarısı; eşiğin altında kalanlar işaretlenir.' },
    ],
  },

  'bologna-aktarim': {
    baslik: 'Bologna\'dan Dersleri Getir',
    aciklama: 'Bölüm başkanı bölümün ders listesini, öğrenme çıktılarını ve program çıktısı ilişkilerini Selçuk Bologna Bilgi Paketi\'nden canlı olarak veya Excel şablonuyla toplu aktarır. Her ders önce mevcut kayıtla karşılaştırılır; yalnızca onaylanan dersler açılır veya güncellenir.',
    roller: ['BolumBaskani'],
    adimlar: [
      { hedef: 'bologna-aktarim-donem', baslik: 'Dönem ve öğretim türü', aciklama: 'Derslerin aktarılacağı açık dönem ve öğretim türü seçilir. Tek yarıyıllar güz, çift yarıyıllar bahar dönemine aittir.' },
      { hedef: 'bologna-aktarim-canli', baslik: 'Bologna sisteminden (canlı)', aciklama: 'Bölümün Bologna adresi bir kez kaydedilir; sistem yalnızca üniversitenin Bologna sunucusuna bağlanır.' },
      { hedef: 'bologna-aktarim-getir', baslik: 'Bologna\'dan Getir', aciklama: 'Ders listesi ve her dersin ayrıntı sayfası okunur, birkaç saniyede karşılaştırma tablosu hazırlanır.' },
      { hedef: 'bologna-aktarim-hazir', baslik: 'Hazır ders listesiyle', aciklama: 'Bologna sitesi açılmıyorsa sitenin sistemdeki kopyası kullanılır; dosya yüklemeden aynı karşılaştırma ekranı gelir.' },
      { hedef: 'bologna-aktarim-excel', baslik: 'Excel şablonuyla', aciklama: 'Bologna sitesine ulaşılamazsa aynı karşılaştırma Excel şablonuyla yapılır; şablon bölümün en güncel bilgileriyle dolu iner.' },
      { hedef: 'bologna-aktarim-karsilastirma', baslik: 'Karşılaştırma', aciklama: 'Her ders Yeni, Değişen (alan alan eski → yeni), Kilitli, Aynı, Başka dönem, Hatalı veya Çakışma olarak gösterilir. Değişen dersler hazır seçili gelir. Bir sınav raporu veya dönem raporu bölüm başkanlığına gönderilmiş ya da onaylanmış ders Kilitli görünür ve güncellenmez: öğrenme çıktıları ve katkı düzeyleri o raporun sonuçlarını belirler. Önce öğretim elemanı gönderimi geri çekmeli veya onaylanmış raporda revizyon istenmelidir.' },
      { hedef: 'bologna-aktarim-ekip', baslik: 'Öğretim elemanı önerisi', aciklama: "Bologna'daki dersin öğretim elemanı sistemdeki hesapla eşleşirse ve dersin ekibi yoksa sorumlu olarak önerilir. Seçenek işaretliyken onaylanan derslere atanır; mevcut ekip değiştirilmez, bulunamayan adlar için ekibi Bölüm Panosu'ndan atayın." },
      { hedef: 'bologna-aktarim-uygula', baslik: 'Seçilenleri uygula', aciklama: 'Onaylanan dersler açılır veya güncellenir. Sınav sorusuyla ilişkili öğrenme çıktısı silinmez, geçmiş dönemler değişmez; aktarım işlem kaydına yazılır.' },
    ],
  },

  // ───────────────────────────── Yönetim
  'yonetim-sifre-sifirlama': {
    baslik: 'Şifre Sıfırlama Talepleri',
    aciklama: 'Şifresini unutan kullanıcıların giriş ekranından gönderdiği talepler burada onaylanır. Her talep bir üst kademeye düşer: öğretim elemanınınki bölüm başkanına, bölüm başkanınınki dekanlığa, dekanlığınki bilgi işleme.',
    roller: ['Admin', 'BolumBaskani', 'Dekanlik'],
    adimlar: [
      { hedef: 'yonetim-menu', baslik: 'Yönetim menüsü', aciklama: 'Yönetim ekranları arasında geçiş yapılır. Menüde yalnızca rolünüzün yetkili olduğu bölümler görünür.' },
      { hedef: 'yonetim-sifre-sekmeler', baslik: 'Talep durumları', aciklama: 'Bekleyen, onaylanan ve reddedilen talepler ayrı sekmelerdedir.' },
      { hedef: 'yonetim-sifre-tablo', baslik: 'Talepler', aciklama: 'Onaylanan talep için sistem rastgele bir geçici şifre üretir ve yalnızca bir kez gösterir; kullanıcı ilk girişte kendi şifresini belirler.' },
    ],
  },
  'yonetim-kullanicilar': {
    baslik: 'Hesaplar',
    aciklama: 'Her kademe yalnızca bir altının hesaplarını yönetir: bilgi işlem dekanlık hesaplarını, dekanlık bölüm başkanlarını, bölüm başkanı bölümünün öğretim elemanlarını açar, düzenler, pasif yapar ve şifrelerini sıfırlar.',
    roller: ['Admin', 'BolumBaskani', 'Dekanlik'],
    adimlar: [
      { hedef: 'yonetim-menu', baslik: 'Yönetim menüsü', aciklama: 'Yönetim ekranları arasında geçiş yapılır.' },
      { hedef: 'yonetim-baskan-atama', baslik: 'Bölüm başkanı atama', aciklama: 'Dekanlık her bölümün başkanını görür ve görevi bölümün öğretim elemanlarından birine verir. Önceki başkan öğretim elemanı olarak kalır, dersleri etkilenmez.' },
      { hedef: 'yonetim-yeni-kullanici', baslik: 'Yeni hesap', aciklama: 'Unvan, ad, soyad, kurumsal e-posta, personel numarası ve birim girilerek hesap açılır. Sistem geçici şifre üretir; kullanıcı ilk girişte şifresini değiştirmek zorundadır.' },
      { hedef: 'yonetim-kullanici-tablo', baslik: 'Hesap listesi', aciklama: 'Ad ve e-posta, personel numarası, hesap durumu ve verdiği dersler. Arama kutusuyla ad, e-posta veya personel numarasına göre süzülür.' },
      { hedef: 'yonetim-kullanici-sifre', baslik: 'Şifre', aciklama: 'Talep beklemeden kullanıcıya yeni geçici şifre üretir.' },
      { hedef: 'yonetim-kullanici-duzenle', baslik: 'Düzenle', aciklama: 'Kullanıcının bilgilerini veya durumunu (aktif/pasif) değiştirir. Pasif kullanıcı giriş yapamaz, kayıtları korunur.' },
    ],
  },
  'yonetim-kurum': {
    baslik: 'Fakülteler, Bölümler ve Dönemler',
    aciklama: 'Bilgi işlem fakülteleri; dekanlık kendi fakültesinin bölümlerini ve akademik dönemleri tanımlar. Dönemlerin Açık, Kapalı ve Arşiv durumları hangi derslerde not girilebileceğini belirler.',
    roller: ['Admin', 'Dekanlik'],
    adimlar: [
      { hedef: 'yonetim-kurum-fakulteler', baslik: 'Fakülteler ve bölümler', aciklama: 'Bilgi işlem fakülte, dekanlık bölüm ekler ve adlarını düzenler. Bölüm başkanları ve dersler bölümlere bağlıdır.' },
      { hedef: 'yonetim-kurum-donemler', baslik: 'Akademik dönemler', aciklama: 'Yeni dönem açılır ve durumu değiştirilir. Açık dönemde sınav girilir; kapalı dönemde yalnızca gerekçeli düzeltme yapılır; arşivlenen dönem salt okunurdur.' },
    ],
  },
  'yonetim-notlandirma': {
    baslik: 'Notlandırma Kuralları',
    aciklama: 'Bölüm başkanı vize ve final ağırlıklarını, harf notlarını (katsayı, puan aralığı, anlamı ve sonucu), geçme sınırlarını ve öğrenme çıktısı başarı eşiğini yönetmeliğe göre bölümü için tanımlar. Bölümün kendi sürümü yoksa ortak kurallar geçerlidir. Kurallar sürümlüdür: her sürüm yürürlüğe girdiği dönemden itibaren uygulanır, geçmiş dönemlerin hesapları değişmez.',
    roller: ['BolumBaskani'],
    adimlar: [
      { hedef: 'yonetim-not-yeni', baslik: 'Yeni Sürüm Oluştur', aciklama: 'Yürürlükteki kurallardan yeni bir sürüm taslağı açılır. Harf notlarının katsayısı, puan aralığı, anlamı ve sonucu değiştirilebilir, harf eklenip çıkarılabilir; "Selçuk Üniversitesi Varsayılanları" yönetmelikteki tabloyu getirir. Yürürlük dönemi ve gerekçe girilerek kaydedilir.' },
      { hedef: 'yonetim-not-surumler', baslik: 'Sürümler', aciklama: 'Bütün kural sürümleri, yürürlük dönemleri ve gerekçeleriyle listelenir. Bir sürüme basınca harf notlarının hangi puan aralığına, katsayıya ve anlama karşılık geldiği görünür. Ortak kurallar doğrudan değişmez; "Değiştirerek bölümüme uygula" o tabloyu düzenlenebilir hâlde açar ve bölümün yeni sürümü olarak kaydeder. Henüz yürürlüğe girmemiş sürüm silinebilir.' },
    ],
  },
  'yonetim-optik-form': {
    baslik: 'Optik Form Ayarları',
    aciklama: 'Optik okuyucunun ürettiği dosyalardaki alanların yerleri (öğrenci numarası, ad, kitapçık, cevaplar) bölüm başkanı tarafından bölüm şablonu olarak tanımlanır. Farklı optik formlar için birden çok şablon tutulabilir.',
    roller: ['BolumBaskani'],
    adimlar: [
      { hedef: 'yonetim-optik-liste', baslik: 'Şablonlar', aciklama: 'Tanımlı şablonlar ve alan özetleri. Varsayılan şablon sınav girişinde hazır seçili gelir.' },
      { hedef: 'yonetim-optik-yeni', baslik: 'Yeni Şablon', aciklama: 'Yeni bir optik form şablonu tanımlamaya başlar.' },
      { hedef: 'yonetim-optik-alanlar', baslik: 'Alan tanımları', aciklama: 'Her alanın satırdaki başlangıç sütunu ve uzunluğu girilir. Şablon değiştiğinde yeni sürüm oluşur; eski sınavlar kendi sürümüyle okunmaya devam eder.' },
      { hedef: 'yonetim-optik-dene', baslik: 'Dosyayla dene', aciklama: 'Gerçek bir optik dosyası yüklenip bir satır seçilir; alanların doğru okunup okunmadığı renkli olarak gösterilir.' },
    ],
  },
  'yonetim-yapay-zeka': {
    baslik: 'Yapay Zekâ Ayarları',
    aciklama: 'Analiz ve değerlendirmede kullanılan yapay zekâ sağlayıcısı (Gemini veya Claude) ve modeli seçilir, bağlantı denenir, yapılan bütün çağrılar kayıt altında izlenir. Öğrenci kimlikleri hiçbir çağrıda gönderilmez.',
    roller: ['Admin'],
    adimlar: [
      { hedef: 'yonetim-yz-saglayici', baslik: 'Sağlayıcı', aciklama: 'Yapay zekâ özelliklerinin açık olup olmadığı, sağlayıcı ve model seçimi.' },
      { hedef: 'yonetim-yz-anahtar', baslik: 'API anahtarları', aciklama: 'Sağlayıcının verdiği anahtar buraya yapıştırılır, değiştirilir veya silinir. Şifreli saklanır; kaydedildikten sonra yalnızca son dört karakteri görünür.' },
      { hedef: 'yonetim-yz-test', baslik: 'Bağlantı ve kimliksizleştirme testi', aciklama: 'Örnek bir istek gönderilir; bağlantının çalıştığı ve gönderilen metinde öğrenci kimliği bulunmadığı gösterilir.' },
      { hedef: 'yonetim-yz-kayitlar', baslik: 'Çağrı kayıtları', aciklama: 'Her yapay zekâ çağrısının zamanı, yapan kişi, amacı, modeli, süresi ve sonucu. Denetim ve maliyet takibi içindir.' },
    ],
  },
  'yonetim-islem-kayitlari': {
    baslik: 'İşlem Kayıtları',
    aciklama: 'Kimin, ne zaman, neyi değiştirdiği. Bilgi işlem girişleri, hesap, kurum ve sistem işlemlerini; dekanlık fakültesindeki bütün işlemleri (sınav girişi ve not düzeltmeleri dahil) görür. Kayıtlar değiştirilemez ve silinemez.',
    roller: ['Admin', 'Dekanlik'],
    adimlar: [
      { hedef: 'yonetim-islem-excel', baslik: 'Kayıtları İndir', aciklama: 'Süzülen kayıtları denetim için PDF, Word veya Excel olarak indirir. PDF ve Word en yeni 1.000 kaydı içerir. Menüdeki "Önizle" belgeyi indirmeden ekranda gösterir.' },
      { hedef: 'yonetim-islem-filtre', baslik: 'Arama ve filtreler', aciklama: 'Kullanıcı, işlem, ders veya ayrıntıya göre arama; kategori, tarih aralığı, yalnızca başarısız işlemler ve yalnızca değişiklikler (önceki/yeni değeri olan kayıtlar) süzgeçleri.' },
      { hedef: 'yonetim-islem-tablo', baslik: 'Kayıtlar', aciklama: 'Tarih, kullanıcı, kategori, işlem, hedef ve ayrıntı. Değişikliklerde önceki değer (kırmızı) ve yeni değer (yeşil) ayrı gösterilir. Şifreler hiçbir kayda yazılmaz.' },
    ],
  },
  'islem-gecmisi': {
    baslik: 'İşlem Geçmişi',
    aciklama: 'İşlem kayıtlarının akademik hiyerarşiye göre görünümü. Öğretim elemanı kendi işlemlerini ve sorumlusu olduğu derslerdeki işlemleri (yardımcılarının yaptıkları dahil), bölüm başkanı bölümünün derslerindeki ve hesaplarındaki işlemleri, dekanlık fakültesininkileri görür. Kayıtlar değiştirilemez.',
    roller: DERS_VERENLER,
    adimlar: [
      { hedef: 'islem-gecmisi-kapsam', baslik: 'Gördüğünüz kayıtlar', aciklama: 'Rolünüze göre hangi işlemleri gördüğünüzün açıklaması. Başkalarının oturum kayıtları ve IP adresleri yalnızca sistem yönetiminde görülür.' },
      { hedef: 'islem-gecmisi-filtre', baslik: 'Arama ve filtreler', aciklama: 'Kullanıcı, işlem, ders veya değere göre arama; kategori ve tarih aralığı. "Yalnızca değişiklikler" önceki ve yeni değeri kayıtlı işlemleri listeler.' },
      { hedef: 'islem-gecmisi-tablo', baslik: 'Kayıtlar', aciklama: 'Her değişiklikte önceki değer (kırmızı, üstü çizili) ve yeni değer (yeşil) yan yana; altında gerekçe ve ayrıntı.' },
      { hedef: 'islem-gecmisi-excel', baslik: 'Kayıtları İndir', aciklama: 'Süzülen kayıtlar önceki ve yeni değer sütunlarıyla PDF, Word veya Excel olarak indirilir. Menüdeki "Önizle" belgeyi indirmeden ekranda gösterir.' },
    ],
  },
  'yonetim-hata-kayitlari': {
    baslik: 'Hata Kayıtları',
    aciklama: 'Sunucuda oluşan beklenmeyen hatalar, hangi istekte ve hangi kullanıcıda oluştuğuyla birlikte tutulur; sorunların hızla bulunup giderilmesi içindir.',
    roller: ['Admin', 'Dekanlik'],
    adimlar: [
      { hedef: 'yonetim-hata-tablo', baslik: 'Hatalar', aciklama: 'Bir satıra tıklayınca hatanın ayrıntısı açılır.' },
    ],
  },
  'yonetim-yedekleme': {
    baslik: 'Yedekleme ve Veri Kurtarma',
    aciklama: 'Veritabanının tam yedeği alınır, bilgisayara indirilir veya yüklenen bir yedekten geri dönülür. Geri dönme işlemi teyit metni ve gerekçe ister; işlem kaydına yazılır.',
    roller: ['Admin'],
    adimlar: [
      { hedef: 'yonetim-yedek-islemler', baslik: 'Yedek al / yükle', aciklama: '"Yedek al" o anki veritabanının tam kopyasını oluşturur; "Yedek yükle" başka yerde saklanan bir yedek dosyasını sisteme ekler.' },
      { hedef: 'yonetim-yedek-tablo', baslik: 'Yedekler', aciklama: 'Alınan yedekler tarih ve boyutlarıyla listelenir. "İndir" ile yedek dosyası veya içerik raporu (PDF, Word, Excel) alınır, "Doğrula" ile geçici bir veritabanında açılıp canlı veriye dokunmadan denetlenebilir veya geri dönmek için kullanılabilir.' },
    ],
  },
  'yonetim-ekran-tercihi': {
    baslik: 'Ekran Tercihi',
    aciklama: 'Dekanlık yalnızca Dekanlık İşlemleri bölümünü veya Bölümleri İzleme ile birlikte ikisini kullanmayı seçer.',
    roller: ['Dekanlik'],
    adimlar: [
      { hedef: 'dekanlik-sekmeler', baslik: 'İki bölüm', aciklama: 'Dekanlık İşlemleri: fakültenin yönetimi. Bölümleri İzleme: bölüm başkanlarının gördüğü içerik, salt okunur.' },
      { hedef: 'yonetim-ekran-secenekler', baslik: 'Tercih', aciklama: 'Seçim hesapta saklanır ve istendiği zaman değiştirilir; yetkileri değiştirmez.' },
    ],
  },
  'yonetim-kvkk': {
    baslik: 'KVKK Araçları',
    aciklama: '6698 sayılı Kişisel Verilerin Korunması Kanunu kapsamındaki öğrenci talepleri karşılanır: kişisel veri dökümü, kimliğin anonimleştirilmesi ve saklama süresi dolan kayıtların toplu anonimleştirilmesi.',
    roller: ['Dekanlik'],
    adimlar: [
      { hedef: 'yonetim-kvkk-ogrenci', baslik: 'Öğrenci bilgi ve silme talebi', aciklama: 'Öğrenci numarasıyla bulunur; sistemdeki bütün kişisel verileri Excel olarak indirilir veya kimliği anonimleştirilir. Notlar istatistik için korunur.' },
      { hedef: 'yonetim-kvkk-saklama', baslik: 'Saklama süresi dolanlar', aciklama: 'Bütün kayıtları arşivlenmiş dönemlerde olan ve seçilen süreden eski öğrencilerin kimlikleri toplu olarak anonimleştirilir.' },
    ],
  },
  'cop-kutusu': {
    baslik: 'Çöp Kutusu',
    aciklama: 'Sildiğiniz dersler ve sınavlar önce buraya taşınır. Yanlışlıkla silinen kaydı bütün notları ve eşleştirmeleriyle geri alabilirsiniz.',
    roller: DERS_VERENLER,
    adimlar: [
      { hedef: 'cop-tablo', baslik: 'Silinen kayıtlar', aciklama: 'Kaydın türü, dersi, dönemi, silinme tarihi ve silen kişi. "Geri Al" kaydı eski yerine döndürür; "Kalıcı Sil" geri alınamaz ve yalnızca dersin sorumlusuna görünür.' },
    ],
  },
}

/** Adres çubuğundan sayfanın rehber anahtarı */
export function rehberAnahtari(yol: string): string | null {
  const p = yol.replace(/\/+$/, '')
  if (p === '/panom') return 'panom'
  if (p === '/cop-kutusu') return 'cop-kutusu'
  if (p === '/islem-gecmisi') return 'islem-gecmisi'
  if (p === '/birim') return 'birim'
  if (p === '/birim/rapor') return 'birim-rapor'
  if (p === '/birim/bologna') return 'bologna-aktarim'
  const y = p.match(/^\/yonetim\/([a-z-]+)$/)
  if (y) return SAYFA_REHBERLERI[`yonetim-${y[1]}`] ? `yonetim-${y[1]}` : null
  if (/^\/dersler\/\d+$/.test(p)) return 'ders'
  if (/^\/dersler\/\d+\/sinav\/[^/]+\/analiz$/.test(p)) return 'analiz'
  if (/^\/dersler\/\d+\/sinav\/[^/]+(\/yeni|\/duzenle)?$/.test(p)) return 'sinav-1'
  if (/^\/dersler\/\d+\/donem$/.test(p)) return 'donem'
  if (/^\/dersler\/\d+\/bologna$/.test(p)) return 'bologna'
  if (/^\/dersler\/\d+\/soru-bankasi$/.test(p)) return 'soru-bankasi'
  if (/^\/dersler\/\d+\/bilesen\/\d+$/.test(p)) return 'bilesen'
  return null
}

/** Sistem Rehberi'nde her rolün sayfaları, kullanım sırasıyla */
export const ROL_REHBERLERI: { rol: Rol; ad: string; ozet: string; sayfalar: string[] }[] = [
  {
    rol: 'OgretimUyesi', ad: 'Öğretim Elemanı',
    ozet: 'Derslerinin sınavlarını sisteme girer, sonuçları analiz eder, öğrenme çıktılarının başarısını ölçer, dönem raporunu hazırlar ve MÜDEK iyileştirme önlemlerini kaydeder. Dersin sorumlusu veya yardımcısı olabilir.',
    sayfalar: ['panom', 'ders', 'sinav-1', 'sinav-2', 'sinav-3', 'sinav-4', 'sinav-5', 'analiz', 'donem', 'bologna', 'soru-bankasi', 'bilesen', 'islem-gecmisi', 'cop-kutusu'],
  },
  {
    rol: 'BolumBaskani', ad: 'Bölüm Başkanı',
    ozet: 'Kendi derslerini veren bir öğretim elemanıdır; buna ek olarak bölümünün öğretim elemanlarının hesaplarını yönetir, Bologna\'dan ders listesini aktarır, derslere öğretim elemanı atar, program çıktılarını, harf notu kurallarını ve optik form şablonlarını tanımlar, gönderilen raporları onaylar ve bölüm raporunu alır.',
    sayfalar: ['birim', 'birim-rapor', 'bologna-aktarim', 'islem-gecmisi', 'yonetim-sifre-sifirlama', 'yonetim-kullanicilar', 'yonetim-notlandirma', 'yonetim-optik-form'],
  },
  {
    rol: 'Dekanlik', ad: 'Dekanlık',
    ozet: 'Ekranı iki bölümdür. Dekanlık İşlemleri: bölümleri, bölüm başkanlarını ve akademik dönemleri yönetir, öğrencilerin KVKK taleplerini karşılar. Bölümleri İzleme: bölüm başkanlarının gördüğü sonuç ve raporları salt okunur izler, fakülte raporunu alır; isteyen dekanlık bu bölümü kapatabilir. Dekan ders veriyorsa öğretim elemanı ekranlarını da kullanır.',
    sayfalar: ['yonetim-kullanicilar', 'yonetim-kurum', 'yonetim-sifre-sifirlama', 'yonetim-kvkk', 'yonetim-islem-kayitlari', 'yonetim-hata-kayitlari', 'yonetim-ekran-tercihi', 'birim', 'birim-rapor'],
  },
  {
    rol: 'Admin', ad: 'Bilgi İşlem',
    ozet: 'Sistemin teknik yönetimini yapar: fakülteleri ekler, dekanlık hesaplarını açar ve şifrelerini sıfırlar, yapay zekâ bağlantısını ve yedeklemeyi yönetir, sistem kayıtlarını izler. Ders, öğrenci ve not görmez.',
    sayfalar: ['yonetim-sifre-sifirlama', 'yonetim-kullanicilar', 'yonetim-kurum', 'yonetim-yapay-zeka', 'yonetim-yedekleme', 'yonetim-islem-kayitlari', 'yonetim-hata-kayitlari'],
  },
]
