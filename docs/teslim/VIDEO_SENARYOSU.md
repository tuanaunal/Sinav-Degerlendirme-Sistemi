# Sesli tanıtım videosu senaryosu

Hedef süre: 15–20 dakika. Ekran kaydı + sesli anlatım. Her sahnede **ekranda ne yapılacağı** ve **ne söyleneceği** yazılıdır.
Hoca yalnızca ekranlar arasında gezinmeyi değil, işlemlerin ne işe yaradığının anlatılmasını istiyor; o yüzden her işlemden
önce "neden" cümlesi var.

**Hazırlık**
- Canlı sistemde kayıt yapılacaksa öğretim elemanı için boş bir sınav ve `ornek-veriler` klasöründeki dosyalar hazır olsun
  (OBİS listesi, optik dosya, soru kâğıdı).
- Tarayıcı penceresi 1920×1080, yakınlaştırma %100–110. Bildirimler kapalı.
- Kayıt aracı: Windows'ta Xbox Game Bar (Win+G) veya OBS Studio. Mikrofon sesi kayıttan önce denensin.
- Rol sırası: Sistem Yöneticisi → Dekanlık → Bölüm Başkanı → Öğretim Elemanı → Yardımcı → Bölüm Başkanı (onay).
- Video Google Drive'a yüklenip "bağlantıya sahip olan herkes görüntüleyebilir" yapılır ve gizli pencerede açılarak denenir.

---

## 1. Açılış (1 dk) — Giriş ekranı
**Ekran:** Canlı adres, giriş sayfası.
**Söylenecek:** "Bu video, Selçuk Üniversitesi Teknoloji Fakültesi için geliştirdiğimiz Sınav Başarısı Analiz ve Değerlendirme
Sisteminin son hâlini anlatıyor. Sistem optik okuyucu çıktısından başlayıp puanlama, soru ve öğrenme çıktısı analizi, yapay zekâ
destekli değerlendirme ve bölüm başkanlığına gönderilen resmî rapora kadar bütün süreci yönetiyor. Dört akademik rol ve bir teknik
yönetici rolü var; her rolün yapabildikleri sunucuda denetleniyor. Önce ilk giriş kuralını göstereyim."

## 2. İlk giriş ve şifre değiştirme (1 dk)
**Ekran:** Geçici şifreyle giriş → şifre değiştirme ekranına zorunlu yönlendirme.
**Söylenecek:** "Hesaplara rastgele, tek kullanımlık geçici şifre verilir. Geçici şifreyle giren kullanıcı şifresini
değiştirmeden hiçbir işlem yapamaz; bu kural API'de de uygulanır. Şifre sıfırlamadan sonra da aynı kural geçerlidir."

## 3. Sistem Yöneticisi (2 dk)
**Ekran:** Sistem Yönetimi → Kullanıcı İşlemleri → Yapay Zekâ Ayarları → Yedekleme → Hata Kayıtları.
**Söylenecek:**
- "Bilgi işlem yöneticisi fakülte ve dekanlık hesaplarını açar, yönetici şifrelerini sıfırlar. Akademik değerlendirme yetkisi
  yoktur: ders açamaz, not giremez."
- "Yapay zekâ ayarlarında sağlayıcı seçilir, anahtarın tanımlı olup olmadığı görülür ve bağlantı test edilir. Anahtar güvenlik
  gereği veritabanına ya da koda yazılmaz, sunucu yapılandırmasında tutulur."
- "Yedekleme, KVKK araçları ve hata kayıtları da teknik yönetimin parçası."

## 4. Dekanlık (2 dk)
**Ekran:** Dekanlık Yönetimi → Kurum ve Dönemler (dönem ekle, güncel yap, kapat/arşivle) → bölüm başkanı atama → Notlandırma
Yönetmeliği → Optik Form → İşlem Kayıtları → Fakülte Panosu.
**Söylenecek:**
- "Dekanlık akademik dönemleri açar, kapatır ve arşivler. Arşivlenen dönemde hiçbir kayıt değiştirilemez ama raporlar okunur."
- "Bölüm başkanını dekanlık atar. Harf notu aralıkları, sınav ağırlıkları ve optik form ana şablonu burada tanımlanır; ortak
  ayarlar bütün bölümlere uygulanır, gerekirse fakülteye özel sürüm oluşturulur."
- "Fakülte panosunda bölümlerin sonuçları ve değerlendirmelerin tamamlanma durumu izlenir."

## 5. Bölüm Başkanı — Bologna ve ekip (3 dk)
**Ekran:** Bölüm Panosu → Bologna'dan Dersleri Getir → önizleme → öğretim elemanı önerisi → Seçilenleri Aktar → Ekibi düzenle →
Hesap Yönetimi.
**Söylenecek:**
- "Dersler elle girilmiyor. 'Bologna'dan Getir' bölümün ders listesini Bologna Bilgi Paketi'nden okuyor: kod, ad, yarıyıl,
  kredi, AKTS, öğrenme çıktıları ve program çıktısı ilişkileri, dersin öğretim elemanı."
- "Her ders mevcut kayıtla karşılaştırılıyor: yeni, değişen veya aynı. Değişenlerde eski ve yeni değer görünüyor; yalnızca
  onayladığım dersler aktarılıyor."
- "Bologna'daki öğretim elemanı sistemdeki hesapla eşleşirse derse sorumlu olarak öneriliyor. Bulunamazsa eşleştirmeyi buradan,
  'Ekibi düzenle' ile ben yapıyorum."
- "Bölüm başkanı yalnızca kendi bölümünü yönetir; başka bölümün derslerine ve hesaplarına erişemez."

## 6. Öğretim Elemanı — Sınav girişi (5 dk)
**Ekran:** Derslerim → ders sayfası → değerlendirme planı → Ara Sınav (Vize) → 6 adım.
**Söylenecek:**
- **Değerlendirme planı:** "Ara sınav grubu %40, dönem sonu grubu %60. Grup içinde vize %70, proje %20, kısa sınav %10 gibi
  ağırlıklar ayrı tanımlanır; toplamlar sistemce denetlenir. Bonus ayrı bir ek puan, nihai not 100'ü aşamaz."
- **Yardımcı atama:** "Dersin sorumlusu olarak yardımcı öğretim elemanı ekliyorum; yardımcı yalnızca bu derste benimle aynı
  sınav işlemlerini yapar."
- **1. Dosya yükleme:** "OBİS sınıf listesi, optik okuyucu dosyası ve soru kâğıdı (PDF/Word)."
- **2. Cevap anahtarı:** "Üç yol var: yapay zekâ soru kâğıdından ayrıştırır, elle girerim ya da optikteki anahtar satırından
  yüklerim. Hangisi olursa olsun anahtar bana gösterilir; kaydedip onaylamadan değerlendirme başlamaz."
- **3. Eşleştirme:** "Optik kâğıtlar sınıf listesiyle eşleştirilir; eşleşmeyenler elle düzeltilir."
- **4. Not düzenleme:** "Puan düzeltmesi gerekçe ister ve geçmişe önceki ve yeni değerle yazılır."
- **5. Öğrenme çıktıları:** "Her soru bir veya birden çok öğrenme çıktısına eşlenir; yapay zekâ öneri verir, son karar benim.
  Birden çok kitapçık varsa B kitapçığının soru ve şık eşlemesi burada yapılır; analiz A'ya göre tek soru üzerinden yürür."

## 7. Öğretim Elemanı — Analiz ve rapor (3 dk)
**Ekran:** Analiz Raporu → istatistikler → madde analizi → öğrenme çıktısı başarısı → Örnek Kâğıtlar (sayı seç) → Sınavın
Değerlendirmesi (yapay zekâ taslağı, düzenle, kaydet) → Rapor indir → Bölüm Başkanlığına Gönder.
**Söylenecek:**
- "Ortalama, medyan, standart sapma, başarı oranı; her soru için güçlük ve ayırt edicilik; her öğrenme çıktısının başarısı."
- "Örnek kâğıtlar: her başarı grubundan kaç kâğıt alınacağını ben seçiyorum, örneğin 3. Cevaplar, doğru-yanlış ve puanlar
  raporla indiriliyor."
- "Sınavın genel değerlendirmesi: yapay zekâ analizdeki sayılara dayanan bir taslak yazıyor, sayılar analizle denetleniyor.
  Ben düzenliyorum, ekliyorum veya tamamen kendim yazıyorum. Yapay zekâ karar vermiyor, destekliyor."
- "Rapor hazır olduğunda 'Bölüm Başkanlığına Gönder' diyorum. Göndermeden önce bölüm başkanı raporu göremez; gönderdikten
  sonra da rapor değiştirilemez, değişiklik için gönderimi geri çekmem gerekir."

## 8. Yardımcı Öğretim Elemanı (1 dk)
**Ekran:** Yardımcı hesabıyla giriş → yalnızca atandığı ders → bir not düzeltmesi → İşlem Geçmişi.
**Söylenecek:** "Yardımcı yalnızca atandığı dersi görüyor ve aynı sınav işlemlerini yapabiliyor. Yaptığı işlem kendi adıyla
kaydediliyor; sorumlu öğretim elemanı bunu kendi İşlem Geçmişi'nde görüyor. Ders silme, plan ve yardımcı belirleme sorumluda."

## 9. Bölüm Başkanı — Rapor onayı ve işlem kayıtları (1,5 dk)
**Ekran:** Bölüm Panosu → gönderilen rapor → Revizyon iste / Onayla → İşlem Geçmişi (yalnızca değişiklikler) → Bölüm Raporu.
**Söylenecek:** "Gönderilen raporu inceliyorum; eksik varsa gerekçeyle revizyon istiyorum, uygunsa onaylıyorum. İşlem geçmişinde
bölümümdeki işlemleri önceki ve yeni değerleriyle görüyor, Excel'e indirebiliyorum. Dekanlık aynı ekranı fakülte kapsamında
görür."

## 10. Kapanış (30 sn)
**Söylenecek:** "Her ekranda sağ üstteki Rehber düğmesi o sayfanın tanıtım turunu açıyor; kullanıcı kılavuzları rol rol ayrıca
hazırlandı. Kaynak kod, kurulum ve düzeltmelerin listesi GitHub deposunda. Dinlediğiniz için teşekkür ederiz."
