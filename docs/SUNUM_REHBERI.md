# SDS Sunum Rehberi

Sınav Değerlendirme Sistemi'nin hocaya dört rolle anlatımı ve canlı deneme planı. Her bölümde **ne açılacağı**, **nereye
tıklanacağı** ve **ne söyleneceği** sırasıyla yazılıdır. Toplam süre yaklaşık 25-30 dakikadır.

> Giriş şifreleri `yerel/hesaplar.md` dosyasındadır (git'e eklenmez). Masaüstündeki "SDS Canlı Deneme" klasöründeki kopyada
> sunumda kullanılacak dört hesabın şifreleri de yazılıdır.

---

## Sunumdan önce (10 dakika önce)

1. Masaüstündeki **SDS - Sınav Değerlendirme Sistemi** kısayoluna çift tıklayın. Siyah pencere veritabanını, API'yi ve arayüzü
   sırayla başlatır (20-40 saniye), ardından sistem adres çubuğu olmayan bir uygulama penceresinde giriş ekranıyla açılır.
2. Masaüstündeki **SDS Canlı Deneme** klasörünü açık tutun. Her sınav türü için ayrı bir alt klasör vardır; hepsi Züleyha Yılmaz
   Acar'ın derslerinin boş bütünlemesine girilir ve her klasörde adımları anlatan `OKU_BENI - Adimlar.txt` bulunur:
   - `1 - Çoktan Seçmeli - 3301751 Bilgisayar Mühendisliği Uygulamaları`: OBİS listesi (30 öğrenci), optik dosyası (20 soru,
     25 kâğıt, cevap anahtarı satırı), Word soru kâğıdı
   - `2 - Karma - 3301753 Veri Bilimi`: OBİS listesi (33 öğrenci), optik dosyası (20 test sorusu, 29 kâğıt), klasik notlar Excel'i
     (2 soru × 10 puan), Word soru kâğıdı
   - `3 - Açık Uçlu - 3301573 Doğal Dil İşleme Temelleri`: OBİS listesi (17 öğrenci), notlar Excel'i (5 soru × 20 puan), Word soru kâğıdı
   Word soru kâğıtlarının sonundaki cevap anahtarı optik dosyasındaki anahtarla aynıdır.
3. İnternet bağlantısı olsun (yapay zekâ ve Bologna canlı bağlantısı için). Yapay zekâ ücretsiz katmanda model başına günde
   20 istekle sınırlıdır; sunum günü yapay zekâyı denemelerde harcamayın.
4. Sunumdan sonra sistemi masaüstündeki **SDS - Durdur** kısayoluyla kapatın.

**Rol sırası (en az giriş-çıkış):** Öğretim Elemanı → Yardımcı Öğretim Elemanı → Bölüm Başkanı → Dekanlık → Bilgi İşlem. Rol değiştirirken sağ üstteki
menüden **Çıkış Yap**, sonra diğer hesapla giriş.

**Her ekranda:** sağ üstteki altın renkli **Rehber** düğmesi o ekranın vurgulamalı turunu açar; kullanıcı menüsündeki
**Sistem Rehberi** bütün rollerin bütün ekranlarını ve düğmelerini tek sayfada anlatır. Takıldığınız an buradan okuyabilirsiniz.

---

## 0. Açılış (1-2 dakika) · Giriş ekranı

**Söylenecek:**
- "Sınav Değerlendirme Sistemi, Selçuk Üniversitesi Teknoloji Fakültesi Bilgisayar Mühendisliği için yaptığımız uçtan uca bir
  ölçme-değerlendirme platformu. Sınavın optik okuyucudan çıkan dosyasından başlayıp notlara, istatistiklere, öğrenme ve program
  çıktısı başarısına, resmî analiz formuna ve MÜDEK sürekli iyileştirme kaydına kadar bütün süreci yönetiyor."
- "Sol taraftaki sayılar sistemin özeti: **6 adımlı** sınav süreci, **3 sınav biçimi** (çoktan seçmeli, açık uçlu, karma),
  **4 kullanıcı rolü** (öğretim elemanı, bölüm başkanı, dekanlık, bilgi işlem)."
- "Sistemdeki kadro, dersler, öğrenme çıktıları ve program çıktıları gerçek: Bologna Bilgi Paketi'nden alındı. Öğrenciler ve
  notlar yönergenin istediği gibi sentetik."
- "Yapay zekâ analiz ve değerlendirmede aktif olarak kullanılıyor; öğrenci kimlikleri hiçbir zaman yapay zekâya gönderilmiyor."

---

## 1. Öğretim Elemanı (12-15 dakika) · Canlı deneme burada

**Giriş:** Dr. Öğr. Üyesi Züleyha Yılmaz Acar (`zuleyhayilmaz@selcuk.edu.tr`)

### 1.1 Derslerim
- Sağ altta "Bu sayfaya hoş geldiniz" kartı çıkar: "Sistemi ilk kez gören biri için her ekranda tanıtım turu var" deyip
  **Turu başlat**'a basın, 2-3 adım ilerleyip **Esc** ile kapatın.
- "Öğretim elemanı sorumlusu veya yardımcısı olduğu bütün dersleri görüyor. Etiketlerin rengi sınavların durumunu gösteriyor:
  yeşil girildi, sarı devam ediyor, gri girilmedi. Akademik yıl seçilerek geçmiş dönemlere dönülüyor; arşivlenmiş dönemler salt okunur."

### 1.2 Ders sayfası: Bilgisayar Mühendisliği Uygulamaları (3301751)
- "Ders ekibi: sorumlu öğretim elemanı ve yardımcılar. Yardımcılar sorumluyla aynı sınav ve değerlendirme işlemlerini
  yapabiliyor; dersi silmek ve ekibi belirlemek sorumluya ait."
- **Bologna Bilgileri** düğmesini kısaca gösterin: "AKTS, kredi, öğrenme çıktıları ve her çıktının program çıktılarına katkı
  düzeyi. Program çıktısı başarısı bu katkılarla hesaplanıyor." Geri dönün.
- Vize ve Final yeşil (girilmiş), **Bütünleme gri**: "Şimdi bütünleme sınavını sizin önünüzde canlı gireceğiz."

### 1.3 CANLI DENEME: Bütünleme sınavı girişi
**Bütünleme** kartına tıklayın → **Yeni Sınav Girişi** → **Çoktan Seçmeli**.

**1. Adım · Dosya Yükleme**
- Optik form şablonu: **Standart Optik Form (varsayılan)** seçili kalsın.
- **Optik Okuyucu Dosyası → Dosya Seç** → masaüstü `SDS Canlı Deneme` → `1 - Çoktan Seçmeli …` → `Optik_3301751_Butunleme.txt`
- **Sınıf Listesi → Dosya Ekle** → `OBIS_Sinif_Listesi_3301751_Butunleme.xlsx`
- Söylenecek: "Dosya yüklenir yüklenmez okunuyor: 25 öğrenci kâğıdı, 1 cevap anahtarı satırı, 20 soru. Aşağıda her kâğıt satır satır
  görünüyor; boş bırakılan sorular ␣, iki şık işaretlenenler * ile gösteriliyor. OBİS'in orijinal listesini doğrudan okuyoruz,
  başlık satırını sistem kendisi buluyor."
- **İleri**.

**2. Adım · Cevap Anahtarı**
- **Kitapçık A → Optikten seç** açılır listesinden **(A Kitapçık) CEVAP ANAHTARI** seçin → "20/20 cevap" olur.
- Söylenecek: "Optik okuyucuya cevap anahtarı da okutulduğu için anahtarı elle girmiyoruz. Soru kâğıdı Word veya PDF olarak
  yüklenirse yapay zekâ anahtarı oradan da önerebiliyor. Bir soru iptal edilirse puanı herkese veriliyor."
- (Sorulursa) "Birden çok kitapçık varsa aynı adımda **Kitapçık Eşleştirme** açılıyor: B'nin soru dosyası yüklenince yapay zekâ
  soruları, şıkları ve doğru cevapları A ile eşleştiriyor; her satır elle değiştirilebiliyor, onaylamadan kaydedilmiyor."
  Göstermek için `ornek-veriler/Vize_Sorulari_3301751.docx` ve `Vize_Sorulari_3301751_B_Kitapcigi.docx` kullanılabilir.
- **Kaydet ve İleri**.

**3. Adım · Veri Eşleştirme** (sunumun en etkileyici anı)
- Ekranda: Sınıf mevcudu 30, optik kâğıdı 25, eşleşen 23 ve **Onay Bekleyen Eşleşmeler (2)**.
- Söylenecek: "İki öğrenci numarasını optik forma bir hane yanlış kodlamış. Sistem bunu fark edip listedeki en olası öğrenciyi
  öneriyor ve hangi hanenin farklı olduğunu işaretliyor. Onaylamadığımız hiçbir öneri uygulanmıyor."
- **Tümünü Onayla (2)** → **İleri**.

**4. Adım · Not Düzenleme**
- Söylenecek: "Notlar hesaplandı: ortalama 65,2. Bir notu değiştirmek, bonus vermek veya proje puanı eklemek gerekçe istiyor;
  her değişiklik eski ve yeni değeriyle, kimin yaptığıyla değiştirilemez geçmişe yazılıyor."
- (İsteğe bağlı) bir öğrencinin kalem simgesine basıp gerekçe alanını gösterin, **Vazgeç**.
- **İleri**.

**5. Adım · Öğrenme Çıktıları**
- Matriste her soru için bir hücreye tıklayın. Hızlı yol: 1-4. sorular ÖÇ1, 5-8 ÖÇ2, 9-12 ÖÇ3, 13-16 ÖÇ4, 17-20 ÖÇ5 satırı.
  Hücreye bir kez tıklamak **B** (birincil) yapar.
- Söylenecek: "Her soruyu ölçtüğü öğrenme çıktısıyla eşliyoruz. Bir soru birden çok çıktıyı ölçebilir; puanı paylara bölünüyor,
  aynı puan iki kez sayılmıyor. Soru kâğıdı yüklenmişse yapay zekâ bu eşleştirmeyi de öneriyor."
- **Kaydet ve Analizi Gör**.

### 1.4 Sınav Analiz Raporu (az önce girilen bütünleme)
Yukarıdan aşağı kaydırarak:
- Kartlar: toplam 30, giren 25, ortalama 65,2, başarı oranı %88.
- **Puan dağılımı**, **soru bazlı başarı**, **şık dağılımı**: "Doğru cevaptan daha çok seçilen yanlış şık cevap anahtarı hatasını
  gösterir."
- **Örnek kâğıtlar**: grup başına kâğıt sayısını değiştirin: "Yüksek, orta ve düşük gruptan kaç kâğıt gösterileceğini hoca
  seçiyor, 1 ile 10 arasında; rapora da aynı sayı giriyor."
- **Madde analizi**: "Her sorunun güçlük ve ayırt edicilik indeksi, sınavın Cronbach alfa güvenirliği."
- **Öğrenme çıktıları** ve **program çıktısı başarısı**: "%50 eşiğinin altındakiler işaretleniyor."
- **İyileştirme önerileri → Öneri Üret** (bir kez; daha önce üretildiyse düğme "Yeniden Üret" yazar): "Yapay zekâ istatistikleri yorumlayıp öneri yazıyor, sayılar
  analizle karşılaştırılıyor. Kabul edilen öneri tek tıkla MÜDEK önlemine dönüşüyor."
- **Sınavın Değerlendirmesi → Yapay zekâ ile taslak oluştur**. Yapay zekâ yanıt vermezse **Otomatik metni kullan**:
  "Kurallarla üretilen metin her zaman hazır."
- Üstte **Resmî Form** ve **Sınav Raporu**: "Bölümün Sınav Başarısı Analiz ve Değerlendirme Formu kendiliğinden dolu iniyor.
  Raporlar resmî yazı düzeninde PDF, Word ve Excel olarak iniyor; yalnızca bir bölüm gerekiyorsa başlığındaki **İndir** yeterli."
  Menüden **Önizle** deyip belgeyi ekranda gösterin: "Her belge indirilmeden önce burada görülebiliyor."
- **İncele ve Gönder**: "Rapor bölüm başkanına kendiliğinden gitmiyor. Önce gidecek hâlini ve sistemin bulduğu eksikleri
  görüyorum; 'Raporu inceledim' demeden gönder düğmesi açılmıyor." Denemeyi sürdürecekseniz **Vazgeç** ile kapatın; gönderirseniz
  rapor kilitlenir (**Gönderimi Geri Çek** ile açılır).

### 1.5 Dönem Değerlendirmesi
Üstteki gezinti yolundan derse dönün → **Dönem Değerlendirme**.
- Söylenecek: "Bütünleme notu finalin yerine geçti; bütünlemeye giren öğrencilerin dönem notları ve harf notları yeniden hesaplandı, başarısız öğrenci sayısı azaldı. Harf notları Selçuk
  Üniversitesi mutlak değerlendirme sistemiyle hesaplanıyor."
- **Yapay Zekâ Dönem Değerlendirmesi → Yapay zekâ ile yorumla** (bir yapay zekâ isteği): "Yapay zekâ dönemi önceki dönemle
  karşılaştırarak yorumluyor; her öneri gerekçesiyle geliyor ve tek tıkla MÜDEK önlemine dönüşüyor."
- **Dönem Raporu** (PDF/Word/Excel) menüsünü açıp gösterin.

### 1.6 Karşılaştırma ve MÜDEK (ders sayfasının altı)
- **Önceki Dönemlerle Karşılaştırma**: "2025-2026 ile 2026-2027 yan yana; öğrenme çıktısı başarılarının değişimi."
- **Sürekli İyileştirme (MÜDEK)**: "Geçen yıl ÖÇ3 %42,6 ile eşiğin altındaydı; önlem alındı, bu yıl %66,3. MÜDEK'in istediği
  kapalı döngü kanıtı. **MÜDEK Kaydı** PDF, Word veya Excel olarak iniyor."

---

## 1b. Yardımcı Öğretim Elemanı (2 dakika)

**Giriş:** Arş. Gör. Ahmet Erharman (`ahmet.erharman@selcuk.edu.tr`)

- **Derslerim**: üç ders görünür (Makine Öğrenmesi, İşletim Sistemleri, Bilgisayar Mimarisi ve Organizasyonu); her kartta
  "Yardımcı öğretim elemanısınız" etiketi var. "Yalnızca ekibinde olduğu dersleri görüyor; başka hocaların derslerine erişemiyor."
- **Makine Öğrenmesi** (sorumlusu Dekan Prof. Dr. Humar Kahramanlı Örnek): ders sayfasındaki mavi bilgi kutusunu gösterin:
  "Yardımcı sınav girişinin bütün adımlarını yapabiliyor, notları düzenleyebiliyor."
- Farkı gösterin: kartta **çöp kutusu simgesi yok**, ders sayfasında **Yardımcıları düzenle yok**.
  "Dersi silmek ve ekibi değiştirmek sorumlu öğretim elemanına ait; yetkiler sunucuda da denetleniyor."
- Bir sınavın **Analiz** raporunu açın: "Yardımcı da analizleri ve öğrenci kimliklerini görüyor, çünkü dersin ekibinde."

---

## 2. Bölüm Başkanı (5 dakika)

**Giriş:** Prof. Dr. Fatih Başçiftçi (`basciftci@selcuk.edu.tr`)

- **Derslerim**: "Bölüm başkanı da ders veren bir öğretim üyesi; kendi dersleri burada. Ek olarak Bölüm Panosu var."
- **Bölüm Panosu**: "Bölümün bütün dersleri, eğitmenleri ve vize, final, bütünleme sonuçları tek tabloda. Sonuçlar salt okunur;
  hücreye tıklayınca analiz açılıyor, öğrenci kimlikleri gizli."
  - "Hocanın göndermediği raporun sonucu burada görünmüyor; yalnızca **Taslak** yazıyor. Gönderilen raporu ben onaylıyorum veya
    gerekçesini yazıp revizyon istiyorum."
  - **Ekibi düzenle**: "Derse öğretim elemanı atama bölüm başkanında."
  - **Program Çıktıları**: "Bölümün program çıktılarını bölüm başkanı tanımlıyor."
- **Bologna'dan Dersleri Getir → Bologna'dan Getir**: "Selçuk Bologna Bilgi Paketi'ne canlı bağlanıyor. Bu dönemin 36 dersi
  sistemdekiyle birebir aynı, açılmamış 31 seçmeli 'Yeni' görünüyor. Değişen ders olsaydı alan alan eski → yeni gösterilirdi.
  Onaylamadan hiçbir şey değişmez." **Seçilenleri Aktar'a basmayın.**
- **Bölüm Raporu ve Tamamlanma Takibi**: "Hangi dersin değerlendirmesinin eksik olduğu adım adım. **Yalnızca eksik olanlar** ile takip
  listesi çıkıyor; rapor PDF, Word, Excel iniyor."
- (Kısaca) kullanıcı menüsü → **Bölüm Yönetimi → Şifre Sıfırlama**: "Bölümündeki hocaların şifre taleplerini bölüm başkanı onaylıyor."
- **Bölüm Yönetimi → Notlandırma Kuralları**: "Vize-final ağırlıkları, harf aralıkları, eşikler yönetmeliğe göre ve sürümlü: yeni sürüm yürürlük
  döneminden itibaren uygulanıyor, geçmiş dönemlerin hesabı değişmiyor. Yalnızca bu bölümü etkiliyor."
- **Optik Form Ayarları**: "Farklı optik formlar şablon olarak tanımlanıyor; dosyayla denenip alanların doğru okunduğu görülüyor."

---

## 3. Dekanlık (4 dakika)

**Giriş:** Prof. Dr. Humar Kahramanlı Örnek (`hkahramanli@selcuk.edu.tr`)

- "Dekanlık ekranı iki bölüm: **Dekanlık İşlemleri** ve **Bölümleri İzleme**. İsteyen dekanlık **Ekran Tercihi**'nden izleme
  bölümünü kapatabiliyor."
- **Dekanlık İşlemleri → Bölüm Başkanları**: "Dekanlık bölüm başkanını belirliyor; bölüm başkanı da öğretim elemanlarını. Herkes
  yalnızca bir altını yönetiyor."
- **KVKK**: "Öğrencinin kişisel veri dökümü, kimliğin anonimleştirilmesi ve saklama süresi dolanların toplu anonimleştirilmesi."
- **Bölümleri İzleme**: "Bölüm başkanının gördüğü ekran, salt okunur. Gönderilmeyen raporun sonucu dekanlığa da görünmüyor."
- **Fakülte Raporu ve Tamamlanma Takibi**: "Hangi dersin raporunun gönderildiği adım adım; ağırlıklı ortalama, hedefin altında
  kalan öğrenme çıktıları ve program çıktısı başarıları yalnızca gönderilmiş raporlardan. Kalite komisyonu ve MÜDEK için hazır."
- **Derslerim**: "Dekanımız Makine Öğrenmesi dersini veriyor; dekan da ders verebiliyor."
- **İşlem Kayıtları**: "Kim, ne zaman, neyi değiştirdi; değiştirilemez ve silinemez. Az önce girdiğimiz bütünleme de burada."

---

## 4. Bilgi İşlem (3 dakika)

**Giriş:** Bilgi İşlem (`admin@selcuk.edu.tr`)

- "Bilgi işlem yalnızca teknik işleri görüyor: ders, öğrenci ve not ekranı yok."
- **Dekanlık Hesapları** ve **Fakülteler**: "Bilgi işlem yalnızca fakülteleri ve dekanlık hesaplarını açıyor. Yeni hesaba rastgele
  geçici şifre üretiliyor, ilk girişte değiştirmek zorunlu."
- **Yapay Zekâ**: "Sağlayıcı Gemini veya Claude seçilebiliyor. **API anahtarı** buradan girilip değiştiriliyor; şifreli saklanıyor,
  yalnızca son dört karakteri görünüyor. **Bağlantı ve kimliksizleştirme testi** gönderilen metinde öğrenci
  kimliği olmadığını gösteriyor. **Çağrı kayıtları**: her yapay zekâ isteğinin kimden, ne amaçla, hangi modelle, kaç saniyede
  yapıldığı." Az önceki çağrıları gösterin.
- **Yedekleme**: "Tam yedek alınıyor, **Doğrula** canlı veriye dokunmadan yedeği geçici bir veritabanında açıp denetliyor."
- **İşlem Kayıtları** ve **Hata Kayıtları**: "Girişler, hesap ve sistem işlemleri; beklenmeyen hatalar koduyla bulunuyor."

---

## 5. Kapanış (1 dakika)

- "Sistem ASP.NET Core 8, PostgreSQL ve React ile yazıldı; **233 otomatik test** ve yönergedeki **kabul kriterlerinin her biri
  için testler** var (docs/KABUL_KRITERLERI.md). Docker ile tek komutla kurulabiliyor."
- "Güvenlik: rol ve ders bazında yetki, şifrelerin hiçbir kayda yazılmaması, değiştirilemez işlem kaydı, gerekçeli not değişikliği,
  yapay zekâya kimliksiz veri."
- "Her ekranın tanıtım turu ve Sistem Rehberi sayesinde sistemi ilk kez gören biri de kullanabiliyor."

---

## Hoca kendisi denemek isterse

- **En sorunsuz yol:** hoca hangi sınav türünü görmek isterse `SDS Canlı Deneme` klasöründeki o alt klasörü açın ve içindeki
  `OKU_BENI - Adimlar.txt` dosyasını izleyin. Karma için Veri Bilimi, açık uçlu için Doğal Dil İşleme Temelleri bütünlemesi hazır;
  üçü de Züleyha Yılmaz Acar hesabıyla girilir ve provası yapılmıştır.
- **Hocanın kendi örnek dosyaları:** `ornek-veriler/hoca-ornegi/` (`Sinif_Listesi.xlsx`, `ornek_optik_cikti.txt`). Bu optik
  çıktısı için 1. adımda şablon olarak **Yönerge Örnek Formu (25 soru)** seçilmelidir.
- **Başka örnekler:** `ornek-veriler/` klasöründe vize optiği, açık uçlu final notları, karma sınavın klasik notları, proje notları,
  Word soru dosyası ve Bologna ders listesi var; ne işe yaradıkları `ornek-veriler/README.md` dosyasında.
- Bütünleme bir kez girildikten sonra ikinci kez "Yeni Sınav Girişi" yapılamaz. Önceden prova yaptıysanız sunumdan önce ders
  sayfasında bütünleme → **Sınavı Düzenle** → 4. adım → **Sınavı Sil**, ardından **Çöp Kutusu → Kalıcı Sil** ile kaldırın.
- Dosyaları yeniden üretmek gerekirse (veritabanı değişirse):
  `dotnet run --project araclar/Sds.FakulteVerisi -- --canli-deneme`

## Bir şey ters giderse

| Durum | Ne yapılır |
| --- | --- |
| Kısayol "API ... başlamadı" dedi | Küçültülmüş "SDS API" penceresine bakın; çoğunlukla PostgreSQL kapalıdır: kısayolu bir kez daha çalıştırın. |
| Yapay zekâ "günlük kota doldu" veya "yoğun" dedi | "Otomatik metni kullan" / kural tabanlı öneriler her zaman çalışır; "Yapay zekâ kotası bu gün için doldu, sistem kurallarla devam ediyor" deyin. |
| Bologna sitesine ulaşılamadı | Aynı karşılaştırma **Excel şablonuyla** yapılır: "Şablonu İndir" → "Dosya Seç" → "Karşılaştır". |
| Pencere kapandı | Kısayola yeniden çift tıklayın; çalışan bölümler yeniden başlatılmaz, yalnızca pencere açılır. |
