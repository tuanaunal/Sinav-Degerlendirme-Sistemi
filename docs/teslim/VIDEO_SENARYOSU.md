# Sesli tanıtım videosu senaryosu

Hedef süre: 15–20 dakika. Ekran kaydı + sesli anlatım. Her sahnede **ekranda ne yapılacağı** ve **ne söyleneceği** yazılıdır.
Hoca yalnızca ekranlar arasında gezinmeyi değil, işlemlerin ne işe yaradığının anlatılmasını istiyor; o yüzden her işlemden
önce "neden" cümlesi var.

**Hazırlık**
- **Hazır örnek ders (yerel sistemde):** 3301751 Bilgisayar Mühendisliği Uygulamaları, 2026-2027 Güz, **İÖ** (ikinci öğretim). Sorumlusu
  Züleyha Yılmaz Acar, yardımcısı İlker Ali Özkan. Öğrencileri kurgusaldır.
  - *Vize:* 25 soru, A/B kitapçığı; soru dosyaları, yapay zekâ anahtarı ve eşleştirmesi, gerekçeli bir puan düzeltmesi ve
    değerlendirme metni kayıtlı. Rapor **taslak**: İncele ve Gönder'i kayıtta siz gösterin.
  - *İyileştirme önerileri:* 2 kabul, 1 düzenlenmiş, 1 ret; **3 öneri** kararınızı bekliyor (kayıtta karar verin).
  - *Final:* notlar ve öğrenme çıktıları hazır, değerlendirme metni boş; yapay zekâ taslağını **canlı** göstermek için uygundur.
  - *Plan:* vize %70, proje %20, kısa sınav %10 (ara grup %40), final %60, bonus 5; dönem değerlendirmesi açık.
- Canlı sistemde kayıt yapılacaksa öğretim elemanı için boş bir sınav ve `ornek-veriler` klasöründeki dosyalar hazır olsun
  (OBİS listesi, optik dosya, A ve B kitapçığının soru dosyaları).
- Tarayıcı penceresi 1920×1080, yakınlaştırma %100–110. Bildirimler kapalı.
- Kayıt aracı: Windows'ta Xbox Game Bar (Win+G) veya OBS Studio. Mikrofon sesi kayıttan önce denensin.
- Rol sırası: Bilgi İşlem → Dekanlık → Bölüm Başkanı → Öğretim Elemanı → Yardımcı → Bölüm Başkanı (onay).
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

## 3. Bilgi İşlem (2 dk)
**Ekran:** Sistem Yönetimi → Dekanlık Hesapları → Fakülteler → Yapay Zekâ (API Anahtarları) → Yedekleme → Hata Kayıtları.
**Söylenecek:**
- "Yetkiler basamak basamak ilerliyor: herkes yalnızca bir altının hesabını yönetiyor. Bilgi işlem fakülteleri ve dekanlık
  hesaplarını açar. Ders, öğrenci ve not görmez."
- "Yapay zekâ sağlayıcısı ve API anahtarı buradan girilir, değiştirilir ve denenir. Anahtar şifreli saklanır; ekranda yalnızca
  son dört karakteri görünür." (Kayıt sırasında gerçek anahtar yazmayın.)
- "Yedekleme, işlem ve hata kayıtları da teknik yönetimin parçası."

## 4. Dekanlık (2 dk)
**Ekran:** Dekanlık İşlemleri → Bölüm Başkanları → Bölümler ve Dönemler (dönem ekle, güncel yap, kapat/arşivle) →
KVKK → Ekran Tercihi → Bölümleri İzleme → Fakülte Raporu.
**Söylenecek:**
- "Dekanlık ekranı iki bölümden oluşuyor: kendi işlemleri ve bölümleri izleme. İsteyen dekanlık izleme bölümünü kapatabilir."
- "Dekanlık akademik dönemleri açar, kapatır ve arşivler. Arşivlenen dönemde hiçbir kayıt değiştirilemez ama raporlar okunur."
- "Bölüm başkanını dekanlık atar."
- "Bölümleri İzleme'de bölüm başkanının gördüğü ekranı salt okunur açıyorum. Öğretim elemanının göndermediği raporun sonucunu
  dekanlık da göremez, yalnızca durumunu görür."

## 5. Bölüm Başkanı — Bologna ve ekip (3 dk)
**Ekran:** Bölüm Panosu → Bologna'dan Dersleri Getir → önizleme → öğretim elemanı önerisi → Seçilenleri Aktar → Ekibi düzenle →
Bölüm Yönetimi → Notlandırma Kuralları → Optik Form Ayarları.
**Söylenecek:**
- "Dersler elle girilmiyor. 'Bologna'dan Getir' bölümün ders listesini Bologna Bilgi Paketi'nden okuyor: kod, ad, yarıyıl,
  kredi, AKTS, öğrenme çıktıları ve program çıktısı ilişkileri, dersin öğretim elemanı."
- "Her ders mevcut kayıtla karşılaştırılıyor: yeni, değişen veya aynı. Değişenlerde eski ve yeni değer görünüyor; yalnızca
  onayladığım dersler aktarılıyor."
- "Bologna'daki öğretim elemanı sistemdeki hesapla eşleşirse derse sorumlu olarak öneriliyor. Bulunamazsa eşleştirmeyi buradan,
  'Ekibi düzenle' ile ben yapıyorum."
- "Harf notu aralıkları, sınav ağırlıkları ve optik form şablonları derslerle ilgili olduğu için bölüm başkanında. Burada yaptığım
  değişiklik yalnızca bölümümün derslerinde geçerli olur."
- "Bölüm başkanı yalnızca kendi bölümünü yönetir; başka bölümün derslerine ve hesaplarına erişemez."

## 6. Öğretim Elemanı — Sınav girişi (5 dk)
**Ekran:** Derslerim → ders sayfası → değerlendirme planı → Ara Sınav (Vize) → 5 adım ve analiz.
**Söylenecek:**
- **Değerlendirme planı:** "Ara sınav grubu %40, dönem sonu grubu %60. Grup içinde vize %70, proje %20, kısa sınav %10 gibi
  ağırlıklar ayrı tanımlanır; toplamlar sistemce denetlenir. Bonus ayrı bir ek puan, nihai not 100'ü aşamaz."
- **Yardımcı atama:** "Dersin sorumlusu olarak yardımcı öğretim elemanı ekliyorum; yardımcı yalnızca bu derste benimle aynı
  sınav işlemlerini yapar."
- **1. Dosya yükleme:** "Sınav tarihi, OBİS sınıf listesi, optik okuyucu dosyası ve soru kâğıdı (PDF/Word)."
- **2. Cevap anahtarı:** "Üç yol var: yapay zekâ soru kâğıdından ayrıştırır, elle girerim ya da optikteki anahtar satırından
  yüklerim. Hangisi olursa olsun anahtar bana gösterilir; kaydedip onaylamadan değerlendirme başlamaz."
- **Kitapçık eşleştirme (aynı adımda):** "A ve B kitapçığında sorular ve şıklar farklı sırada. B'nin soru dosyasını yüklüyorum;
  yapay zekâ her sorunun ve şıkkın A'daki karşılığını buluyor. Yanlış bulursa satırı elle değiştiriyorum. 'Anahtarını A'dan
  Çıkar' B'nin doğru cevaplarını hesaplıyor. Ben onaylamadan hiçbir eşleştirme kaydedilmiyor."
- **3. Eşleştirme:** "Optik kâğıtlar sınıf listesiyle eşleştirilir; eşleşmeyenler elle düzeltilir."
- **4. Not düzenleme:** "Puan düzeltmesi gerekçe ister ve geçmişe önceki ve yeni değerle yazılır."
- **5. Öğrenme çıktıları:** "Her soru bir veya birden çok öğrenme çıktısına eşlenir; yapay zekâ öneri verir, son karar benim.
  Birden çok kitapçık olsa da analiz A kitapçığına göre tek soru üzerinden yürür."

## 7. Öğretim Elemanı — Analiz ve rapor (3 dk)
**Ekran:** Analiz Raporu → istatistikler → madde analizi → öğrenme çıktısı başarısı → Örnek Kâğıtlar (sayı seç) → Sınavın
Değerlendirmesi (yapay zekâ taslağı, düzenle, kaydet) → bir bölümün "İndir" düğmesi → Sınav Raporu → **Önizle** → PDF veya Word indir → İncele ve Gönder.
**Söylenecek:**
- "Ortalama, medyan, standart sapma, başarı oranı; her soru için güçlük ve ayırt edicilik; her öğrenme çıktısının başarısı."
- "Örnek kâğıtlar: her başarı grubundan kaç kâğıt alınacağını ben seçiyorum, 1 ile 10 arasında. Cevaplar, doğru-yanlış ve puanlar
  raporla indiriliyor."
- "Sınavın genel değerlendirmesi: yapay zekâ analizdeki sayılara dayanan bir taslak yazıyor, sayılar analizle denetleniyor.
  Ben düzenliyorum, ekliyorum veya tamamen kendim yazıyorum. Yapay zekâ karar vermiyor, destekliyor."
- "Her belgeyi indirmeden önce 'Önizle' ile ekranda görüyorum."
- "Raporun tamamını veya yalnızca istediğim bölümü PDF, Word ya da Excel olarak indiriyorum. Belge resmî yazı düzeninde:
  üniversite başlığı, numaralı bölümler, imza alanı."
- "Rapor bölüm başkanına kendiliğinden gitmiyor. 'İncele ve Gönder' raporun gidecek hâlini ve sistemin bulduğu eksikleri
  gösteriyor. Düzeltmem gereken bir şey varsa kapatıp düzeltiyorum. 'Raporu inceledim' demeden gönderemiyorum."
- "Göndermeden önce bölüm başkanı ve dekanlık raporu göremez. Gönderdikten sonra rapor kilitlenir; değişiklik için gönderimi
  geri çekmem gerekir."

## 8. Yardımcı Öğretim Elemanı (1 dk)
**Ekran:** Yardımcı hesabıyla giriş → yalnızca atandığı ders → bir not düzeltmesi → İşlem Geçmişi.
**Söylenecek:** "Yardımcı yalnızca atandığı dersi görüyor ve aynı sınav işlemlerini yapabiliyor. Yaptığı işlem kendi adıyla
kaydediliyor; sorumlu öğretim elemanı bunu kendi İşlem Geçmişi'nde görüyor. Dersi silmek ve yardımcı belirlemek sorumluda."

## 9. Bölüm Başkanı — Rapor onayı ve işlem kayıtları (1,5 dk)
**Ekran:** Bölüm Panosu → gönderilen rapor → Revizyon iste / Onayla → İşlem Geçmişi (yalnızca değişiklikler) → Bölüm Raporu.
**Söylenecek:** "Gönderilen raporu inceliyorum; eksik varsa gerekçeyle revizyon istiyorum, uygunsa onaylıyorum. İşlem geçmişinde
bölümümdeki işlemleri önceki ve yeni değerleriyle görüyor, PDF, Word veya Excel olarak indirebiliyorum. Dekanlık aynı
kayıtları fakülte kapsamında görür."

## 10. Kapanış (30 sn)
**Söylenecek:** "Her ekranda sağ üstteki Rehber düğmesi o sayfanın tanıtım turunu açıyor; kullanıcı kılavuzları rol rol ayrıca
hazırlandı. Kaynak kod, kurulum ve düzeltmelerin listesi GitHub deposunda. Dinlediğiniz için teşekkür ederiz."
