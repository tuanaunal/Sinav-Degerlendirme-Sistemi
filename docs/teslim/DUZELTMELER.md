# Sınav Değerlendirme Sistemi (SDS) — Yapılan Düzeltmeler

**Proje:** Sınav Başarısı Analiz ve Değerlendirme Sistemi (Selçuk Üniversitesi Teknoloji Fakültesi, Bilgisayar Mühendisliği)
**Kaynak kod:** https://github.com/tuanaunal/Sinav-Degerlendirme-Sistemi
**Belgenin konusu:** "Proje Son Kontroller ve Teslim Gereksinimleri" yazısındaki ortak hususlar ve proje incelemesinde bize özel
iletilen eksiklikler için yapılan düzeltmeler. Her madde "Tespit edilen eksiklik – Yapılan düzeltme – Son durum" düzenindedir.
Düzeltmeler otomatik testlerle doğrulanır; GitHub Actions her gönderimde derlemeyi ve bütün testleri çalıştırır.

---

## A. Ortak hususlar

### 1. Kullanıcı rolleri ve yetkilendirme

**Tespit edilen eksiklik:** Rollerin görev ve yetki sınırları yönergeye göre netleştirilmeli; bölüm başkanı kendi bölümü dışına
yönetim yetkisiyle erişmemeli; yardımcı öğretim elemanı yalnızca atandığı derste çalışmalı; ekranda görünmeyen işlemler API
üzerinden de yapılamamalı.

**Yapılan düzeltme:**
- Üç akademik rol yönergedeki tanımlarla uygulandı. Ayrıca isteğe bağlı **Sistem Yöneticisi** rolü var (madde 12).
  - **Dekanlık:** dönem açma, kapatma ve arşivleme; bölüm başkanı atama; optik form ana şablonları; harf notu ve notlandırma
    kuralları. Fakülteye özel kural ve şablon tanımlanabilir; ortak ayarlar bütün bölümlere uygulanır.
  - **Bölüm başkanı:** Bologna'dan ders aktarma, derslere öğretim elemanı ve sorumlu atama, bölüm hesaplarını yönetme. Yalnızca
    kendi bölümünde çalışır.
  - **Öğretim elemanı:** yalnızca ekibinde olduğu derslerin sınav, not, çıktı eşleştirmesi ve raporlarını yönetir.
- Dersin sorumlusu derse **yardımcı öğretim elemanı** ekleyip çıkarabilir. Yardımcı o dersin sınav ve değerlendirme işlemlerinin
  tamamını yapar. Dersi/sınavı silmek, değerlendirme planı ve yardımcıları belirlemek sorumluya aittir.
- Yetki her uç noktada **sunucuda** denetlenir: rol politikaları, ders ekibi kontrolü, birim (bölüm/fakülte) kapsamı. Arşiv ve
  rapor kilidi ayrıca küresel filtrelerle uygulanır. Arayüzde gizlenen bir işlem API'ye doğrudan istek atılarak da yapılamaz
  (403/404 döner).

**Son durum:** Tamamlandı. Başka bölümün dersine/hesabına, başka öğretim elemanının dersine ve yardımcının başka derslere
erişememesi testlerle doğrulanıyor (`RolTestleri`, `YardimciTestleri`, `FakulteKapsamiTestleri`, `DekanlikYonetimiTestleri`, `HesapYonetimiTestleri`).
`YetkiKapsamiTestleri` ayrıca giriş denetimi olmayan uç nokta kalmadığını denetler.

### 2. Kullanıcı şifreleri ve ilk giriş

**Tespit edilen eksiklik:** Sistem kendi hesaplarını yönetmeli; ilk şifreler geçici ve tahmin edilemez olmalı; ilk girişte ve
şifre sıfırlamadan sonra şifre değiştirmek zorunlu olmalı.

**Yapılan düzeltme:**
- Kurumsal kimlik servisi olmadığı için sistem kendi hesaplarını yönetir. LDAP bağlantısı hazır ama varsayılan olarak kapalıdır.
- Yeni açılan her hesaba ve onaylanan her şifre sıfırlamaya **rastgele, tek kullanımlık geçici şifre** üretilir.
  - Geçici şifre yöneticiye yalnızca bir kez gösterilir; veritabanında yalnızca BCrypt özeti tutulur.
  - Ortak veya kurala dayalı tahmin edilebilir şifre kullanılmaz.
- Geçici şifreyle giren kullanıcı **şifre değiştirmeden hiçbir işlem yapamaz**. Bu kural sunucu politikasıyla uygulanır.
- İlk sistem yöneticisinin şifresi kurulumda rastgele üretilir ve ilk girişte değiştirilmesi zorunludur.
- "Şifremi unuttum" talebi yöneticiye/bölüm başkanına düşer; onaylanınca yine geçici şifre üretilir.

**Son durum:** Tamamlandı. Şifreler hiçbir işlem kaydına yazılmaz.

### 3. Soru kitapçığı ve cevap anahtarı

**Tespit edilen eksiklik:** Soru kitapçığı (PDF, Word) yüklenebilmeli. Cevap anahtarı üç yolla oluşturulabilmeli: yapay zekâyla
ayrıştırma, elle giriş ve optik verideki anahtar kaydı. Anahtar onaylanmadan değerlendirme başlamamalı.

**Yapılan düzeltme:**
- Soru dosyası (PDF veya Word .docx) sınav girişinin 1. adımında veya cevap anahtarı adımında yüklenir.
- Cevap anahtarı üç yolla oluşturulur:
  1. **Yapay zekâyla** soru dosyasından: soru, seçenek, doğru cevap ve puan önerilir. Belgede olmayan cevap uydurulmaz, boş
     bırakılır.
  2. **Elle**, cevap anahtarı düzenleyicisinden.
  3. **Optik dosyadaki cevap anahtarı satırından** ("Optikten yükle").
- Üç yolda da anahtar düzenleyicide öğretim elemanına gösterilir. Öğretim elemanı **kaydedip onaylamadan** öğrenci eşleştirmesi
  ve puanlama yapılmaz.
- Notlar hesaplandıktan sonra anahtar değişirse etkilenen öğrenciler listelenir ve gerekçe istenir. Anahtarın her hâli sürüm
  olarak saklanır.

**Son durum:** Tamamlandı.

### 4. Yapay zekâ API entegrasyonu

**Tespit edilen eksiklik:** Uygun bir yapay zekâ servisi kullanılmalı; anahtarlar koda ve GitHub'a girmemeli; servis yokken
manuel işlemler çalışmalı.

**Yapılan düzeltme:**
- Sağlayıcıdan bağımsız bir yapay zekâ katmanı kuruldu: **Google Gemini** (ücretsiz katman), Anthropic Claude ve anahtarsız yerel
  "Deneme" sağlayıcısı. Sistem yöneticisi sağlayıcıyı ekrandan seçer.
- Yapay zekâ şu işlerde kullanılır:
  - soru dosyasından soru ve cevap anahtarı ayrıştırma,
  - soru–öğrenme çıktısı eşleştirme önerisi,
  - sınav değerlendirme metni taslağı,
  - iyileştirme önerileri,
  - dönem değerlendirmesi yorumu.
- Öğrenci adı/numarası ve öğretim elemanı adları gönderilmeden önce takma adlarla değiştirilir (kimliksizleştirme).
- Taslaktaki sayılar analizle karşılaştırılır; uyuşmayanlar işaretlenir.
- Her çağrı model ve sürümüyle değiştirilemez kayda yazılır.
- API anahtarları koda ve veritabanına yazılmaz: geliştirmede `dotnet user-secrets`, sunucuda ortam değişkeni kullanılır. Yapay
  Zekâ Ayarları ekranı anahtarın tanımlı olup olmadığını gösterir ve bağlantıyı test eder.
- Servise ulaşılamazsa anlaşılır bir mesaj gösterilir. Bütün işlemler (elle anahtar, elle eşleştirme, kendi metnini yazma)
  yapay zekâ olmadan çalışmaya devam eder.

**Son durum:** Tamamlandı.

### 5. Bologna sistemi entegrasyonu

**Tespit edilen eksiklik:** Ders bilgileri elle girilmek yerine Bologna'dan aktarılmalı. Bunlar: kod, ad, dönem/tür, öğrenme
çıktıları, öğretim elemanı. Aktarım için bir buton olmalı, güncellemeler kontrol edilebilmeli.

**Yapılan düzeltme:**
- Bölüm başkanı **"Bologna'dan Dersleri Getir"** düğmesiyle bölümün ders listesini Selçuk Bologna Bilgi Paketi'nden canlı okur.
  Site ulaşılamazsa aynı akış Excel şablonuyla yapılır.
- Aktarılan bilgiler:
  - kod, ad, yarıyıl (güz/bahar), zorunlu/seçmeli,
  - kredi, AKTS, teorik/uygulama saatleri,
  - öğrenme çıktıları ve program çıktısı ilişkileri,
  - **dersin öğretim elemanı (koordinatör)**.
- Her ders mevcut kayıtla alan alan karşılaştırılır: Yeni, Değişen (eski → yeni), Aynı. Yalnızca onaylanan dersler açılır veya
  güncellenir.
- Bologna'daki öğretim elemanı sistemdeki hesapla eşleştirilir; ekibi olmayan derse **sorumlu olarak önerilir** ve onayla atanır.
  Bulunamazsa ya da adı belirsizse eşleştirmeyi bölüm başkanı Bölüm Panosu'ndaki "Ekibi düzenle" ile yapar.

**Son durum:** Tamamlandı. Not: canlı aktarım Bologna sitesinin erişilebilir olmasına bağlıdır; ulaşılamadığında sistem Excel
yolunu önerir.

### 6. İyi, orta ve düşük başarı düzeyindeki kâğıtlar

**Tespit edilen eksiklik:** Her başarı grubundan yalnızca bir örnek değil, öğretim elemanının belirlediği sayıda kâğıt raporda
gösterilmeli ve indirilebilmeli.

**Yapılan düzeltme:**
- Analiz ekranında her gruptan kaç kâğıt seçileceği **1–5 arasında** belirlenir.
  - Yüksek ve düşük grup uçlardan, orta grup medyana en yakın öğrencilerden seçilir.
  - Gruplar birbiriyle örtüşmez.
- Her kâğıtta öğrencinin cevapları, doğru/yanlış/boş durumu, soru puanları ve toplam puan görünür.
- **Örnek Kâğıtlar Raporu** PDF, Word ve Excel olarak indirilir.

**Son durum:** Tamamlandı.

### 7. Bonus, proje, ödev ve kısa sınav katkıları

**Tespit edilen eksiklik:** Ek bileşenler ara sınav %40 / final %60 dağılımını bozmamalı. Bileşenler grup içinde ağırlıklandırılmalı,
ağırlık toplamı denetlenmeli, bonus ayrı ve sınırlı olmalı.

**Yapılan düzeltme:**
- Değerlendirme planı iki gruptan oluşur: **Ara Sınav Grubu** ve **Dönem Sonu Grubu**. Grup ağırlıkları (ör. %40 / %60) ayrıca
  tanımlanır.
- Grup içi ağırlıklar ayrı ayrı girilir (ör. vize %70, proje %20, kısa sınav %10). Önce grup puanı hesaplanır, sonra grup
  ağırlığıyla dönem notuna yansır.
- Grup içi toplamların %100 olduğu sunucuda denetlenir. Final dönem sonu grubunda, vize ara sınav grubunda olmak zorundadır.
- **Bonus** ayrı bir ek puandır (en fazla 20 puan). Her öğrencinin bonusu tanımlı üst sınırla, nihai not 100 ile sınırlanır.
- Hangi bileşenin hangi grupta olduğu, grup içi ve dönem notuna etkisi plan kartında, dönem değerlendirmesinde ve raporlarda
  açıkça gösterilir.

**Son durum:** Tamamlandı. Eski (grupsuz) planlar aynı sonucu verecek şekilde geriye uyumludur.

### 8. İşlem kayıtları ve yetki hiyerarşisi

**Tespit edilen eksiklik:** Önemli işlemler kullanıcı, işlem türü, ders/kayıt, tarih ve gerektiğinde önceki/sonraki bilgiyle
kaydedilmeli; kayıtlar görüntülenip filtrelenip indirilebilmeli; hiyerarşiye göre görülmeli.

**Yapılan düzeltme:**
- Bütün önemli işlemler değiştirilemez ve silinemez biçimde kaydedilir: işlemi yapan, tür, ders/sınav, tarih, IP, ayrıntı.
  Değiştirme/silme hem uygulamada hem veritabanı tetikleyicisinde engellenir.
- Puan, cevap anahtarı, değerlendirme planı, ders yardımcıları, rapor durumu, kullanıcı ve kurum değişikliklerinde **önceki ve
  yeni değer ayrı alanlarda** tutulur ve ekranda yan yana gösterilir.
- Yeni **İşlem Geçmişi** ekranı (kullanıcı menüsü ve ders sayfası):
  - Öğretim elemanı kendi işlemlerini ve sorumlusu olduğu derslerdeki yardımcı işlemlerini görür.
  - Bölüm başkanı bölümünün derslerindeki ve hesaplarındaki işlemleri görür.
  - Dekanlık fakültesindeki işlemleri görür.
  - Kategori, tarih, arama ve "yalnızca değişiklikler" süzgeçleri vardır; Excel'e indirilir.
- Yardımcının işlemleri kendi kullanıcı kimliğiyle kaydedilir.

**Son durum:** Tamamlandı.

### 9. Birden fazla soru kitapçığı

**Tespit edilen eksiklik:** Kitapçıklar arasında yalnızca soru sırası değil şık sırası da değişebilir; eşleştirme yapılmalı,
son onay öğretim elemanında olmalı, analizler tek soru üzerinden yapılmalı.

**Yapılan düzeltme:**
- Her kitapçığın sorusu A kitapçığındaki karşılığıyla eşlenir.
- Şıklar karıştırıldıysa **şık eşlemesi** girilir (ör. CABDE).
- Sistem uyuşmayan doğru cevapları kırmızıyla işaretler; "Anahtardan öner" cevap anahtarından önerilen eşlemeyi getirir.
  Eşlenen sorunun doğru cevabı A'nınkiyle uyuşmazsa kayıt reddedilir.
- Son kayıt ve onay öğretim elemanındadır.
- Puanlama her öğrencinin kendi kitapçık anahtarıyla yapılır. Cevaplar A kitapçığı şıklarına çevrilerek saklanır; böylece soru
  analizi, şık dağılımı ve öğrenme çıktısı raporu bütün kitapçıklar için tek soru üzerinden hesaplanır.

**Son durum:** Tamamlandı. Öneri yapay zekâyla değil cevap anahtarından yapılır, çünkü kitapçıkların ayrı soru metinleri sisteme
yüklenmez. Öneri yalnızca doğru şıkkın yerini bildiğinden diğer şıkların kâğıttan kontrolü ekranda hatırlatılır.

### 10. Sınavın genel yapay zekâ destekli değerlendirmesi

**Tespit edilen eksiklik:** Soru analizlerine ek olarak sınavın tamamını kapsayan, düzenlenebilir bir genel değerlendirme
bölümü olmalı.

**Yapılan düzeltme:**
- Analiz ekranında **"Sınavın Değerlendirmesi"** bölümü var. "Yapay zekâ ile taslak oluştur" 5 paragraflık bir taslak yazar:
  genel başarı, zorlanılan konular ve sorular, başarılı ve eksik kalan öğrenme çıktıları, iyileştirme önerileri.
- Taslaktaki sayılar analizle denetlenir. Taslak kaydedilmez; öğretim elemanı istediği gibi düzenler, ekler, çıkarır veya kendi
  metnini yazar.
- Kaydedilen metin resmî sınav raporuna girer; taslağın yapay zekâdan geldiği ve modeli raporda belirtilir.
- Dönem değerlendirmesi için de aynı yapı vardır.

**Son durum:** Tamamlandı.

### 11. Raporların bölüm başkanlığına gönderilmesi

**Tespit edilen eksiklik:** Raporlar oluşturulduğu anda bölüm başkanına açılmamalı; "Bölüm Başkanlığına Gönder" ile açılmalı,
durumlarıyla izlenmeli.

**Yapılan düzeltme:**
- Sınav analiz raporu ve dönem değerlendirme raporu için **Bölüm Başkanlığına Gönder** eklendi.
- Durumlar: Taslak → Gönderildi → Revizyon İstendi → Onaylandı. Bölüm başkanı gerekçeyle revizyon ister veya onaylar.
- Bölüm başkanlığı ve dekanlık yalnızca gönderilmiş raporları görür; bölüm/fakülte ortalamaları yalnızca gönderilmiş raporlardan
  hesaplanır. Karşılaştırma, sürekli iyileştirme ve soru bankası ekranları da gönderilmemiş raporun sonuçlarını göstermez.
- Gönderilmiş raporu etkileyen her değişiklik sunucuda engellenir (önce gönderim geri çekilir). Her geçiş geçmişe ve işlem kaydına
  yazılır.

**Son durum:** Tamamlandı.

### 12. İsteğe bağlı Sistem Yöneticisi (Bilgi İşlem)

**Tespit edilen eksiklik:** İsteğe bağlı teknik yönetici rolü: dekanlık hesapları, yönetici şifre sıfırlama, teknik ayarlar,
API anahtarı yönetim ekranı. Akademik değerlendirme yetkisi olmamalı.

**Yapılan düzeltme:**
- **Sistem Yöneticisi** rolü fakülte ve dekanlık hesaplarını oluşturur, yönetici şifrelerini sıfırlar.
- Teknik ayarları yönetir: yapay zekâ sağlayıcısı, yedekleme/geri yükleme, KVKK araçları, çöp kutusu, hata kayıtları.
- Ders açamaz, not giremez, akademik raporları düzenleyemez.
- Yapay Zekâ Ayarları ekranı sağlayıcıyı seçer, anahtarın tanımlı olup olmadığını gösterir ve bağlantıyı test eder.

**Son durum:** Tamamlandı. Güvenlik gereği **anahtarın kendisi ekrandan girilmez**: anahtar veritabanına yazılmaz, sunucunun gizli
yapılandırmasında (user-secrets / ortam değişkeni) tutulur. Böylece veritabanı yedeğiyle veya ekran üzerinden sızamaz.

---

## B. Proje incelemesinde bize özel iletilen eksiklikler

> Bu bölüm, hocamızın bireysel geri bildirimi geldiğinde aynı düzende doldurulacaktır.

| Tespit edilen eksiklik | Yapılan düzeltme | Son durum |
|---|---|---|
| … | … | … |

---

## C. Teslim gereksinimleri

| Gereksinim | Durum |
|---|---|
| GitHub bağlantısı, README (kurulum, teknolojiler, yapılandırma, entegrasyonlar) | Hazır |
| Canlı sistem bağlantısı | Render için hazır (`render.yaml`, `docs/teslim/CANLI_YAYIN.md`); bağlantı teslim e-postasında |
| Düzeltmelerin açıklanması | Bu belge |
| Sesli tanıtım videosu | Senaryo hazır (`VIDEO_SENARYOSU.md`); kayıt Google Drive'da paylaşılacak |
| Rol bazlı kullanıcı kılavuzları | `kilavuzlar/` klasöründe PDF |
| Temiz sistem | Canlı sistemde demo verisi kurulmaz (üretim ortamında demo hesap/veri oluşturulmaz) |
| İlk yönetici hesapları, ilk girişte şifre değiştirme | Teslim e-postasında; şifre değiştirme zorunlu |

## D. Tamamlanamayan veya sınırlı işlevler

- **Yapay zekâ API anahtarının ekrandan girilmesi:** Bilinçli olarak yapılmadı. Anahtar sunucu yapılandırmasında tutulur;
  ekran durumunu gösterir ve test eder (madde 12).
- **Kitapçık şık eşlemesinde yapay zekâ önerisi:** Kitapçıkların ayrı soru metinleri sisteme yüklenmediği için öneri cevap
  anahtarından yapılır (madde 9).
- **Canlı Bologna aktarımı:** Bologna sitesine erişime bağlıdır; erişilemezse Excel şablonuyla aynı akış kullanılır.
- **Kurumsal kimlik doğrulama (LDAP):** Bağlantı hazırdır ama üniversitenin servis bilgisi olmadığından kapalıdır.
