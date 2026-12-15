# Sınav Değerlendirme Sistemi (SDS)

**Selçuk Üniversitesi · Teknoloji Fakültesi · Bilgisayar Mühendisliği Uygulamaları**

Hazırlayan: Tuana Ünal · Danışman: Doç. Dr. İlkay Çınar

Ölçme ve değerlendirme işlemlerinin yönetilmesini ve takibini kolaylaştıran platform. Öğretim üyesi yalnızca
sınıf listesini (OBİS `.xlsx`) ve optik okuyucu dosyasını (`.txt`) yükler; eşleştirme, puanlama, harf notu,
öğrenme çıktısı analizi ve AMÜDEK için resmî "Sınav Başarısı Analiz ve Değerlendirme Formu" sistem tarafından üretilir.

## Kullanılan teknolojiler

| Katman | Teknoloji |
|---|---|
| Sunucu | ASP.NET Core 8 (C#), Entity Framework Core, PostgreSQL, JWT |
| Arayüz | React + TypeScript, Vite, Tailwind CSS, TanStack Query |
| Yapay zekâ | Google Gemini (varsayılan), Anthropic Claude; anahtarsız Deneme sağlayıcısı |
| Raporlar | QuestPDF (PDF), OpenXML (Word), ClosedXML (Excel) |
| Dağıtım ve test | Docker + Nginx, Render (canlı yayın), GitHub Actions (CI), xUnit |

Arayüz, Selçuk Üniversitesi kurumsal kimliğine göre hazırlanmıştır: lacivert `#0D2D5E`, kurumsal mavi `#1C458B`,
altın `#FFC90D`, Montserrat yazı tipi ve resmî amblem.

## Klasör yapısı

```
backend/Sds.Api      ASP.NET Core 8 Web API
backend/Sds.Tests    xUnit testleri
frontend/            React + TypeScript arayüzü
docs/                Yol haritası, kabul kriterleri, KVKK ve veritabanı belgeleri
docs/teslim/         Teslim belgeleri: düzeltmeler, kullanıcı kılavuzları, canlı yayın, video senaryosu
ornek-veriler/       Gerçekçi örnek optik ve sınıf listesi dosyaları (Aşama 5)
araclar/             Gerçek fakülte verisiyle kurulum ve sunum için canlı deneme dosyaları aracı
scripts/             Gizli ayarlar, veritabanı başlatma ve masaüstü kısayolları
```

## Geliştirme ortamında çalıştırma

Gerekenler: .NET 8 SDK, Node.js 22+, PostgreSQL 16.

JWT imza anahtarı ve veritabanı şifresi repoda tutulmaz; .NET User Secrets ile bilgisayarda saklanır.
Yeni bir bilgisayarda ilk çalıştırmadan önce bir kez:

```bash
powershell -ExecutionPolicy Bypass -File scripts/gizli-ayarlari-kur.ps1 -VeritabaniSifresi <postgres-sifresi>
```

```bash
# Veritabanı (bilgisayar yeniden başladıysa)
powershell -ExecutionPolicy Bypass -File scripts/veritabani-baslat.ps1

# Sunucu: http://localhost:5080 (Swagger: /swagger)
dotnet run --project backend/Sds.Api

# Arayüz: http://localhost:5173
cd frontend
npm install
npm run dev
```

### Masaüstünden tek tıkla başlatma (Windows)

`scripts\kisayol-olustur.ps1` bir kez çalıştırılınca masaüstüne iki kısayol eklenir:

- **SDS - Sınav Değerlendirme Sistemi**: `scripts\SDS-Baslat.ps1` ile veritabanını, API'yi ve arayüzü sırayla başlatır, hazır
  olunca sistemi Edge/Chrome'un uygulama penceresinde (adres çubuğu olmadan) açar. Çalışan bölümleri yeniden başlatmaz.
- **SDS - Durdur**: API ve arayüz süreçlerini kapatır.

```powershell
powershell -ExecutionPolicy Bypass -File scripts\kisayol-olustur.ps1
```

Sunumda canlı denenecek üç bütünleme sınavının (çoktan seçmeli, karma, açık uçlu) dosyaları aktarılmış veritabanındaki derslerden
üretilir ve masaüstündeki "SDS Canlı Deneme" klasöründe her biri ayrı bir alt klasöre yazılır: OBİS sınıf listesi, optik dosyası,
klasik puanların Excel'i, Word soru kâğıdı (cevap anahtarı optikle aynı) ve adım adım giriş notu. Sunum akışı `docs/SUNUM_REHBERI.md`:

```powershell
dotnet run --project araclar/Sds.FakulteVerisi -- --canli-deneme
```

## Docker ile çalıştırma

Gerekenler: Docker Desktop (veya Docker Engine + Compose eklentisi). PostgreSQL, API ve Nginx üç ayrı konteynerde çalışır;
Nginx arayüzü sunar ve `/api` isteklerini API konteynerine iletir.

```bash
cp .env.example .env        # POSTGRES_PASSWORD, JWT_ANAHTAR ve GEMINI_API_KEY değerlerini yazın
docker compose up -d --build
docker compose logs api | grep "sistem yöneticisi hesabı"   # ilk yöneticinin rastgele şifresi
```

Uygulama: http://localhost:8080 — ilk açılışta veritabanı tabloları, notlandırma kuralları, optik şablonlar ve kurum iskeleti
oluşturulur. Docker üretim ortamında (Production) çalıştığı için tahmin edilebilir şifreli demo hesaplar **kurulmaz**; yalnızca
ilk sistem yöneticisi (`ILK_YONETICI_EPOSTA`) rastgele şifreyle oluşturulur, şifre bir kez API günlüğüne yazılır ve ilk girişte
değiştirilmesi istenir. Diğer hesapları (dekanlık, bölüm başkanı, öğretim elemanları) yönetici ve birimler arayüzden açar. Demo
hesaplarla denemek için uygulamayı geliştirme ortamında çalıştırın (yukarıdaki bölüm). `GEMINI_API_KEY` (veya `CLAUDE_API_KEY`)
tanımlıysa ilk kurulumda o sağlayıcı seçilir; boşsa yapay zekâ özellikleri anahtarsız Deneme sağlayıcısıyla çalışır.

```bash
docker compose logs -f api   # API günlükleri
docker compose down          # durdur (veriler sds-veri biriminde kalır)
docker compose down -v       # durdur ve veritabanını sil
```

## Canlı yayın (Render)

Canlı adres: **https://sinav-degerlendirme-sistemi.onrender.com** (ücretsiz sunucu uykudaysa ilk açılış yaklaşık bir dakika sürer).

Kökteki `Dockerfile`, React arayüzünü derleyip API ile **tek konteynerde** sunar. `render.yaml` (Blueprint) bu servisi ve bir
PostgreSQL 16 veritabanını Render'da kurar: Render panelinde **New → Blueprint** ile depo seçilir, istenirse Gemini anahtarı girilir.
Veritabanı bağlantısı `DATABASE_URL` (postgres://…) ortam değişkeninden okunur. JWT anahtarı Render'da rastgele üretilir. Canlı
sistem demo verisi olmadan kurulur; ilk sistem yöneticisinin geçici şifresi servis günlüğüne bir kez yazılır ve ilk girişte
değiştirilmesi zorunludur. Adım adım kurulum, ilk hesapların açılması ve ücretsiz planın sınırları:
[docs/teslim/CANLI_YAYIN.md](docs/teslim/CANLI_YAYIN.md).

## Sürekli entegrasyon

Her push'ta GitHub Actions ([.github/workflows/ci.yml](.github/workflows/ci.yml)) şunları çalıştırır:

1. **Backend:** derleme ve xUnit testleri (örnek veri dosyalarıyla uçtan uca sınav akışları dahil)
2. **Frontend:** ESLint ve üretim derlemesi
3. **Docker:** imajlar derlenir, `docker compose` ile ayağa kaldırılır ve Nginx üzerinden API ile arayüzün yanıt verdiği doğrulanır; ayrıca tek konteynerli yayın imajı (Render) boş bir veritabanında `DATABASE_URL` ile açılıp denenir

## Kabul kriterleri

Yönergenin 8. bölümündeki dokuz kabul kriterinin her biri otomatik testlerle doğrulanır ve `Kabul` etiketiyle çalıştırılır
(`dotnet test Sds.Tests --filter Kabul=K4`). Kriter → çözüm → test → arayüzde gösterim eşleştirmesi:
[docs/KABUL_KRITERLERI.md](docs/KABUL_KRITERLERI.md). Güvenlik ve kişisel veri: [docs/KVKK.md](docs/KVKK.md).

## Teslim belgeleri

- **Yapılan düzeltmeler** ("Tespit edilen eksiklik – Yapılan düzeltme – Son durum"): ekran görüntülü PDF
  [Bildirilen Eksiklikler ve Yapılan Düzeltmeler](docs/teslim/Bildirilen-Eksiklikler-ve-Yapilan-Duzeltmeler.pdf) ve metin hâli
  [docs/teslim/DUZELTMELER.md](docs/teslim/DUZELTMELER.md)
- **Rol bazlı kullanıcı kılavuzları** (resmî düzende, numaralandırılmış ekran görüntülü PDF):
  [Bilgi İşlem](docs/teslim/kilavuzlar/1-Bilgi-Islem-Kilavuzu.pdf), [Dekanlık](docs/teslim/kilavuzlar/2-Dekanlik-Kilavuzu.pdf),
  [Bölüm Başkanı](docs/teslim/kilavuzlar/3-Bolum-Baskani-Kilavuzu.pdf),
  [Öğretim Elemanı ve Yardımcı Öğretim Elemanı](docs/teslim/kilavuzlar/4-Ogretim-Elemani-ve-Yardimci-Kilavuzu.pdf).
  Ekran görüntüleri, gerçek kişi bilgileri yerine örnek adlar taşıyan deneme verisiyle alınmıştır.
- **Canlı yayın ve ilk hesaplar:** [docs/teslim/CANLI_YAYIN.md](docs/teslim/CANLI_YAYIN.md)
- **Tanıtım videosu senaryosu:** [docs/teslim/VIDEO_SENARYOSU.md](docs/teslim/VIDEO_SENARYOSU.md) · **Teslim e-postası taslağı:** [docs/teslim/TESLIM_EPOSTASI.md](docs/teslim/TESLIM_EPOSTASI.md)

## Gerçek fakülte verisiyle kurulum (Selçuk Teknoloji Fakültesi Bilgisayar Mühendisliği)

`araclar/Sds.FakulteVerisi` sistemi, bölümün herkese açık kaynaklarındaki gerçek işleyişle doldurur: akademik kadro ve unvanlar
(dekan Prof. Dr. Humar Kahramanlı Örnek dekanlık rolüyle, bölüm başkanı Prof. Dr. Fatih Başçiftçi), Bologna ders paketindeki
dersler (kod, ad, T/U, AKTS, öğrenme çıktıları, ÖÇ–PÇ matrisi, değerlendirme sistemi), resmî program çıktıları ve 2026-2027 Güz
haftalık ders programındaki ders–öğretim elemanı eşleşmesi. 2025-2026 Güz (arşivde) ve Bahar (kapalı) ile 2026-2027 Güz (açık)
dönemlerinin bütün derslerinin vize, final ve bir kısmının bütünleme sınavları analize kadar girilir; değerlendirme planları,
bileşen notları ve MÜDEK önlemleri (etkileri 2026-2027 verisiyle) oluşturulur. **Öğrenciler ve notlar sentetiktir.** Araştırma
görevlilerinin yardımcı olduğu dersler ve bölüm dışı öğretim elemanlarının e-postaları kamuya açık olmadığı için varsayımdır.
Veri dosyası ve kaynakları: `araclar/Sds.FakulteVerisi/veri/` (`hazirla.py` kaynakları belgeler).

```powershell
dotnet user-secrets set "Demo:Etkin" "false" --project backend/Sds.Api   # demo hesaplar oluşmasın
cd backend; dotnet ef database drop --force --project Sds.Api; dotnet ef database update --project Sds.Api; cd ..
# API'yi başlatın; günlükteki "İlk sistem yöneticisi ... Geçici şifre" değerini alın
dotnet run --project araclar/Sds.FakulteVerisi -- --admin-sifre <geçici şifre>
```

Araç bütün hesapların rastgele üretilen şifrelerini `yerel/hesaplar.md` dosyasına yazar (git'e eklenmez).

## Demo hesaplar

Bu hesaplar yalnızca tanıtım ve testler için, **geliştirme/test ortamında** ve `Demo:Etkin` ayarı açıkken (bkz.
`appsettings.Development.json`) veritabanı ilk oluşturulurken eklenir; şifreleri sabittir. Üretim ortamında demo hesaplar ayar açık
olsa bile asla kurulmaz: yalnızca ilk sistem yöneticisi (`IlkYonetici:Eposta`, varsayılan `admin@selcuk.edu.tr`) oluşturulur, şifresi
rastgele üretilip **bir kez sunucu günlüğüne** yazılır ve ilk girişte değiştirilmesi zorunludur.
Sistemin kendisi tahmin edilebilir şifre kullanmaz: yöneticinin eklediği her hesaba ve onaylanan her şifre sıfırlama
talebine rastgele, tek kullanımlık bir **geçici şifre** üretilir. Geçici şifre yöneticiye yalnızca bir kez gösterilir
(veritabanında yalnızca BCrypt özeti tutulur) ve kullanıcı ilk girişte kendi şifresini belirlemek zorundadır.

| Rol | E-posta | Şifre |
|---|---|---|
| Bilgi İşlem | `admin@selcuk.edu.tr` | `admin10001*` |
| Öğretim Elemanı | `elif.yildirim@selcuk.edu.tr` | `elif.yildirim20417*` |
| Öğretim Elemanı | `mehmet.kaya@selcuk.edu.tr` | `mehmet.kaya20533*` |
| Bölüm Başkanı (Bilgisayar Mühendisliği) | `ahmet.arslan@selcuk.edu.tr` | `ahmet.arslan20101*` |
| Dekanlık (Teknoloji Fakültesi) | `dekanlik.teknoloji@selcuk.edu.tr` | `dekanlik.teknoloji10002*` |

**Roller (merdiven yetkisi):** Herkes yalnızca bir alt kademenin hesaplarını açar, düzenler, pasif yapar ve şifrelerini sıfırlar;
geçici şifre bir kez gösterilir. Şifre sıfırlama talebi de bir üst kademeye düşer.

| Rol | Yönettiği hesaplar | Diğer işleri |
|---|---|---|
| Bilgi İşlem | Dekanlık | Fakülteler, yapay zekâ bağlantısı, yedekleme, sistem kayıtları. Ders, öğrenci ve not görmez |
| Dekanlık | Fakültesinin bölüm başkanları | Bölümler, akademik dönemler, KVKK; fakültenin sonuçlarını salt okunur izler |
| Bölüm Başkanı | Bölümünün öğretim elemanları | Bologna'dan ders aktarma, derslere öğretim elemanı atama, program çıktıları, notlandırma kuralları, optik form şablonları, gelen raporlar; kendi dersini de verir |
| Öğretim Elemanı | – | Kendi dersleri, sınavları ve raporları; derse yardımcı ekler |

Dekanlık ekranı iki bölümdür: **Dekanlık İşlemleri** (fakültenin yönetimi) ve **Bölümleri İzleme** (bölüm başkanının gördüğü
ders, sonuç ve raporlar, salt okunur). "Ekran Tercihi"nden yalnızca birincisi veya ikisi birden seçilir; seçim hesapta saklanır,
yetkileri değiştirmez.

Dekanlık, bölüm başkanını bölümün öğretim elemanları arasından seçer; önceki başkan öğretim elemanı olarak kalır. Not girme ve
değiştirme her zaman dersin öğretim elemanına aittir.

**Hata kayıtları:** Bir istek işlenirken beklenmeyen bir hata oluşursa kullanıcıya teknik ayrıntı gösterilmez; "Hata kodu: H12"
gibi bir kodla birlikte anlaşılır bir mesaj döner ve hata (zaman, kullanıcı, işlem adresi, hata türü, teknik ayrıntı) **Hata
Kayıtları**'na yazılır. Bilgi işlem tüm kayıtları, dekanlık fakültesindeki hesapların hatalarını görür; kullanıcının ilettiği kodla
kayıt aranır. Şifre, token ve form içeriği kaydedilmez.

**Yapay zekâ altyapısı:** Sağlayıcıdan bağımsız katman; yönetici Deneme (anahtarsız, ağa çıkmaz), Google Gemini veya
Anthropic Claude arasından seçer. Gönderilen metinlerde öğrenci adı, numarası ve e-postası ile dersin öğretim elemanlarının adları takma adlarla değiştirilir (cevap anahtarı, soru–çıktı ve iyileştirme önerilerinin hepsinde), yanıtta
geri açılır; her çağrı istenen ve yanıtı üreten model/sürümle değiştirilemez kayda yazılır. Yapay zekâ yalnızca öneri üretir,
notları değiştirmez; öneri ekranlarında "yapay zekâ yanılabilir, nihai karar sizindir" uyarısı gösterilir. 
**API anahtarı:** Bilgi işlem anahtarı **Yapay Zekâ → API Anahtarları** bölümünden girer, değiştirir veya siler. Anahtar AES-256-GCM ile
şifrelenip saklanır, kaydedildikten sonra yalnızca son dört karakteri gösterilir; yanıtlara ve işlem kayıtlarına yazılmaz. Şifreleme
anahtarı `Jwt:Anahtar` sunucu ayarından türetilir, veritabanı yedeği tek başına anahtarı açığa çıkarmaz (bu ayar değişirse API anahtarı
yeniden girilir). Ekrandan girilmemişse sunucu ayarındaki anahtar kullanılır:

```powershell
dotnet user-secrets set "Yz:Gemini:ApiKey" "<anahtar>" --project backend/Sds.Api
dotnet user-secrets set "Yz:Claude:ApiKey" "<anahtar>" --project backend/Sds.Api
```

**Soru dosyasından cevap anahtarı:** Soru dosyası (PDF veya Word) 1. adımda optik dosya ve sınıf listesiyle birlikte ya da cevap
anahtarı adımında yüklenir; yapay zekâ soru
numarası, metin, seçenek, cevap ve puanları önerir. Belgede olmayan cevap uydurulmaz, boş bırakılır ve bildirilir. Word
metni kimliksizleştirilerek, PDF (görsel/denklem/tablo korunsun diye) öğretim elemanının kişisel veri içermediğini onaylamasıyla
olduğu gibi gönderilir. "Anahtara Aktar" yalnızca düzenleyiciyi doldurur; anahtar öğretim elemanı kaydedince kesinleşir ve işlem
kaydına önerinin kaç soruda değiştirildiği yazılır. Deneme sağlayıcısında Word dosyası kural tabanlı yerel ayrıştırıcıyla okunur. Word
dosyasındaki görseller metne "[Görsel n]", denklemler kesir/üs/alt simge/kök korunarak "[Denklem: 1/(x^2)]" olarak girer; görseller
yapay zekâya gönderilmediği için görsel içeren sorular "kontrol edin" notuyla işaretlenir ve kullanıcı uyarılır (görseller önemliyse
PDF yüklenmesi önerilir). Ekranlarda ve raporlarda vize, yönergedeki adıyla "Ara Sınav (Vize)" olarak görünür.

**Soru–çıktı eşleştirmesi:** Her soru için tek birincil ve en fazla iki ikincil öğrenme çıktısı tanımlanır; bir soru birden
fazla çıktıyı ölçüyorsa puanı paylara bölünür (toplam %100) ve çıktı başarısı bu paylarla hesaplanır, böylece aynı puan iki
kez sayılmaz. Yapay zekâ, onaylanmış soru metinlerinden birincil/ikincil ilişki, pay ve kısa gerekçe önerir; öğretim elemanı
her öneriyi kabul eder, matriste düzenler veya siler. Deneme sağlayıcısında öneri, kelime örtüşmesine dayalı kurallarla üretilir. Öneri onaylanmış soru metinleriyle
yapılır; metni kaydedilmemiş sorular (cevap anahtarı elle girildiyse, açık uçlu sınav ve karma sınavın klasik soruları)
yüklenmiş soru dosyasından okunur: Word metni kimliksizleştirilip soru soru ayrılır, PDF öğretim elemanı kişisel veri içermediğini
onaylarsa olduğu gibi gönderilir. Açık uçlu sınava da soru dosyası yüklenebilir (1. adımda veya öğrenme çıktıları adımında).

**Yedekleme, veri kurtarma ve işlem geri alma:** Sistem Yönetimi → Yedekleme ekranında veritabanının tam yedeği (pg_dump) alınır,
indirilir veya başka bir sunucudaki kopya yüklenir; her gün otomatik yedek alınır ve son 14 otomatik yedek saklanır. "Doğrula"
yedeği geçici bir veritabanına açar, tablo sayılarını ve sürümünü raporlar, sonra geçici veritabanını siler (canlı veriye dokunmaz).
Geri yükleme yazılı teyit ("GERİ YÜKLE") ve gerekçe ister, önce otomatik güvenlik yedeği alır ve tek işlemde yapılır; hata olursa
veritabanı değişmez. Yedekler, dosyanın yanında kişisel veri içermeyen bir **içerik raporu** (PDF, Word, Excel) olarak da indirilir.
Silinen ders ve sınavlar 30 gün çöp kutusunda kalır ve tüm verileriyle geri alınabilir; süre dolunca kalıcı silinir. Çöp Kutusu'na
bütün rollerde **Derslerim** sayfasındaki düğmeyle ulaşılır. Yedek klasörü `Yedekleme:Klasor` ayarıyla (Docker'da `/yedekler` birimi) belirlenir.

**KVKK:** Alt bilgideki "KVKK Aydınlatma Metni" sayfası işlenen kişisel verileri, amaçları, erişimi ve saklama sürelerini gösterir
(ayrıntı: [docs/KVKK.md](docs/KVKK.md)). Dekanlık İşlemleri → KVKK ekranında öğrencinin kişisel veri dökümü (Excel) alınır, silme talebinde
kimliği anonimleştirilir veya saklama süresi dolan arşiv öğrencileri toplu anonimleştirilir. Numara ve ad tüm kopyalarda (sonuç,
optik kayıt, not geçmişi) değiştirilir; puanlar istatistikler için kimliksiz kalır.

**Soru bankası:** Sınav analizi ekranında sorular ders kodunun soru bankasına eklenir. Soru metni yoksa (ör. açık uçlu) eklerken
yazılır. Aynı metinli soru bankada varsa (numara ve noktalama farkı gözetilmez) yeni kayıt açılmaz, mevcut soruya kullanım olarak
bağlanır; benzer metinli soru eşleştirme önerisi olarak gösterilir. Dersin soru bankası sayfasında her sorunun tüm kullanımları
(dönem, sınav, soru no) ve her kullanımdaki başarı, güçlük ve ayırt edicilik o sınavın analizinden hesaplanarak listelenir;
ilk kullanıma göre değişim ve uyarılar (düşük ayırt edicilik, çok kolay/zor, başarı düşüşü) gösterilir. Gizlilik: soru metni
yalnızca o ders kodunun öğretim elemanlarına açıktır; bölüm başkanı ve dekanlık yalnızca istatistikleri görür.

**Dönem arşivi ve önceki dönemlerle karşılaştırma:** Dekanlık, fakültesinin akademik dönemlerini açar, kapatır ve arşivler. Kapalı döneme yeni ders
açılmaz; mevcut derslerde gerekçeli düzeltmeler sürer. Bölüm başkanının yeni notlandırma kuralı, arşivlenmiş veya onaylanmış raporu olan bir dönemi etkileyemez. Arşivleme, tüm sınav girişleri tamamlanmış kapalı bir dönemde yapılır ve geri
alınamaz: o dönemin derslerine ve sınavlarına yazan her istek sunucuda tek bir filtreyle reddedilir; analizler, raporlar ve
karşılaştırmalar okunmaya devam eder. Ders sayfasında aynı ders kodunun dönemleri yan yana karşılaştırılır: öğrenci sayısı, ağırlıklı
ortalama, başarı oranı ve bir önceki döneme göre fark, sınav ortalamaları, değerlendirme planı ve öğrenme çıktısı başarıları. Tanımı
değişen veya sonradan eklenen çıktılar ve farklı değerlendirme planları ayrıca belirtilir. Karşılaştırma PDF, Word ve Excel olarak
indirilir.

**Bölüm ve fakülte raporu, tamamlanma takibi:** Bölüm başkanı kendi bölümünün, dekanlık fakültenin tamamının veya seçtiği
bölümün raporunu yıl ve dönem süzgeciyle görür. Her ders için değerlendirme adımları izlenir: öğretim elemanı ataması, değerlendirme
planındaki her bileşen (sınav girişi veya not girişi), tamamlanan sınavlarda soru–çıktı eşleştirmesi ve dönem değerlendirmesi.
Eksik adımlar ayrıntısıyla gösterilir (ör. "Vize sınavı: giriş 2/5 adımda"). Rapor ayrıca derslerin dönem sonuçlarını (öğrenci
sayısıyla ağırlıklı ortalama ve başarı oranı, hedefin altındaki öğrenme çıktıları) ve program çıktılarının katkı veren derslerdeki
ortalama başarısını içerir. Öğrenci kimliği içermez; PDF, Word ve Excel olarak indirilir.

**Raporlar (PDF, Word, Excel):** Sınav raporu, öğrenci performans raporu, dönem değerlendirme raporu, ders öğrenme çıktısı
raporu, sürekli iyileştirme raporu ile bölüm ve fakülte raporları üç biçimde indirilir. Hepsinde aynı kurum başlığı (logo, üniversite, fakülte, bölüm) ve aynı üst bilgi
bulunur: akademik yıl, dönem, fakülte, bölüm, ders, öğretim elemanı, sınav türü, rapor tarihi. Rapor içeriği ekranın kullandığı
analiz servislerinden bir kez üretilir ve üç biçim aynı modeli çizer; bu yüzden değerler ekrandakilerle ve birbirleriyle aynıdır.
Toplu raporlarda öğrenci kimlikleri gizlidir; öğrenci performans raporu ve kimlikli dönem raporu yalnızca dersin öğretim elemanına
açıktır ve indirme işlem kaydına yazılır. Raporlar resmî yazı düzenindedir: Times New Roman (sunucuda ölçü uyumlu Liberation Serif),
numaralı bölümler, çizgili tablolar, dağılım ve başarı grafikleri, tarih, sayfa numarası ve imza alanı (hazırlayan, onaylayan).
Raporlarda ve indirilen işlem kayıtlarında yapay zekâ veya model adı geçmez (bilgi işlemin yapay zekâ ayarı kayıtları dışında); sayısı tutmayan yorum uyarıları yalnızca ekranda gösterilir. PDF için QuestPDF (Community lisansı), Word için OpenXML, Excel için ClosedXML kullanılır.

**Bölüm bölüm indirme ve diğer belgeler:** Sınav analizi, dönem değerlendirme ve birim raporu ekranlarında bölüm başlıklarının
yanındaki "İndir" düğmesi yalnızca o bölümü indirir (API'de `kisim`, ör. `soru-analizi`). Resmî form, sınav ve bileşen not listeleri,
değerlendirme planı, ders bilgi formu (Bologna), soru bankası, sürekli iyileştirme raporu, birim ders listesi ve işlem kayıtları da PDF, Word ve
Excel olarak iner. Kimlikli not listelerini yalnızca ders ekibi açık görür; işlem kayıtlarının PDF ve Word hâli en yeni 1.000 kayıttır.

**Önizleme:** Bütün indirme menülerinin ilk seçeneği "Önizle"dir; belge indirilmeden, PDF görünümüyle aynı sayfada açılır ve oradan
PDF, Word veya Excel olarak indirilebilir. Yüklenen PDF soru dosyaları da göz simgesiyle açılır. Kimlikli belgelerin önizlemesi de
işlem kaydına yazılır (API'de `onizleme=true`, kayıtta "önizlendi").

**Sürekli iyileştirme (MÜDEK):** Ders sayfasında, ders kodunun tüm dönemlerindeki önlemler listelenir: görülen sorun, hedef
(öğrenme çıktısı, program çıktısı veya genel), kararlaştırılan önlem, uygulama dönemi, önceki başarı ve uygulama dönemindeki dönem
analizinden otomatik okunan sonraki başarı ile fark. Çıktı tanımı dönemler arasında değiştiyse belirtilir. Öğretim elemanı durumu
(planlandı, uygulandı, değerlendirildi) ve etkiyi (etkili, kısmen etkili, etkisiz) kaydeder; kabul edilmiş iyileştirme önerileri tek
tıkla önleme dönüştürülür. MÜDEK kaydı ve kabul edilmiş iyileştirme önerileri tek **Sürekli İyileştirme Raporu**'nda PDF, Word veya
Excel olarak indirilir (Excel'de 1. sayfa MÜDEK kayıt formu, 2. sayfa öneriler); uygulanmış önlemler silinemez. Kayıtlar normal ve
ikinci öğretim için ayrı tutulur.

**İyileştirme önerileri:** Analiz ekranında yapay zekâ, sınavın soru ve çıktı istatistiklerine dayanarak öneri üretir (öğrenci
kimliği gönderilmez). Her öneri gerekçe sayılarıyla (ör. "S17 B şıkkı %78,3") gelir; bu sayılar gerçek analizle karşılaştırılır,
tutmayan veya gerekçesiz öneriler işaretlenir. Öğretim elemanı öneriyi kabul eder, düzenleyerek kabul eder, reddeder veya kendi
önerisini yazar; yeniden üretimde karar verilmiş öneriler korunur. Kabul edilenler resmî formda "İyileştirme Önerileri" sayfasına
girer; bölüm başkanı ve dekanlık yalnızca kabul edilenleri görür.

**Yapay zekâ ile değerlendirme metni:** Analiz ekranındaki "Sınavın Değerlendirmesi" bölümünde "Yapay zekâ ile taslak oluştur"
resmî formun son bölümü için 5 paragraflık taslak yazar (genel başarı, zorlanılan konular ve sorular, başarılı öğrenme
çıktıları, eksik kalan kazanımlar, iyileştirme önerileri). Taslaktaki sayılar (soru ve çıktı yüzdeleri, ortalama, medyan, standart sapma, başarı oranı) analizle
karşılaştırılır; uyuşmayanlar listelenir. Taslak kaydedilmez; öğretim elemanı düzenleyip kaydeder. Kaydedilen metin taslaktan
geldiyse taslağı üreten model yalnızca ekranda ve çağrı kayıtlarında belirtilir; indirilen raporlarda geçmez.

**Yapay zekâ ile dönem değerlendirmesi:** Dönem Analiz Raporu'ndaki "Yapay Zekâ Dönem Değerlendirmesi" bölümü dönemin bütün
sınavlarını, çıktıların dönem başarısını ve önceki değerlendirilmiş dönemi (tanımı değişen çıktılar belirtilerek) yorumlar ve en
fazla 6 gerekçeli dönem önerisi üretir; sayılar dönem analiziyle karşılaştırılır. Öneriler "Önleme dönüştür" ile Sürekli
İyileştirme (MÜDEK) önlemine eklenir; işlem kaydına model yazılır. Yorumu ders ekibi üretir, bölüm başkanı ve dekanlık okur.

**Sağlayıcı dayanıklılığı ve kota:** Sağlayıcının geçici hataları (yoğunluk, dakikalık istek sınırı, 5xx, bağlantı kopması) 3 ve
8 saniye beklenerek toplam 3 kez denenir; her deneme en fazla 90 saniye sürer. Kalıcı hatalar (geçersiz anahtar, model bulunamadı)
denenmez. Gemini ücretsiz katmanında her model için günlük istek sınırı vardır (deneme sırasında 20); sınır dolunca sistem
Türkçe uyarı verir, Sistem Yönetimi → Yapay Zekâ ekranından başka bir model (ör. `gemini-3.5-flash-lite`) seçilebilir veya Google AI
Studio'da faturalandırma açılabilir. Varsayılan model `gemini-3.5-flash`'tır.

**Kimlik gizleme ve öğrenci raporu:** Toplu raporlarda (resmî form, dönem raporu) öğrenci numarası kısmen yıldızlanır
(213****26), ad soyad yerine takma ad ("Öğrenci 001") yazılır. Bölüm başkanı ve dekanlık analiz ekranlarında da kimlik görmez.
Dersin öğretim elemanı kendi arşivi için kimlikli formu/raporu indirebilir; bu indirme işlem kaydına yazılır. Analiz ekranında
yüksek / orta / düşük başarıyı temsil eden örnek kâğıtlar gösterilir; öğrenci incelemesinden öğrenciye özel performans raporu
(puanlar, soru soru cevaplar ve sınıf karşılaştırması, öğrenme çıktısı başarısı) indirilir.

**Örnek kâğıtlar:** Her başarı grubundan kaç kâğıt seçileceği (1-10) analiz ekranında belirlenir;
seçim sınava kaydedilir ve Sınav Raporu ile Örnek Kâğıt Raporu bu sayıyla hazırlanır. Yüksek = en yüksek puanlı N,
düşük = en düşük puanlı N, orta = kalanlar arasından medyana en yakın N öğrenci; bir öğrenci tek grupta yer alır, sınava girenler
azsa sayı kısalır. Her kâğıtta soru soru verilen cevap, doğru cevap, doğru/yanlış/boş (açık uçluda tam/kısmi/puan yok) ve puan
görülür. **Örnek Kâğıt Raporu** (PDF, Word, Excel) seçim kuralını, özet tabloyu ve her kâğıdın dökümünü içerir; eğitmen için
kimlikli (indirme işlem kaydına yazılır), bölüm başkanı ve dekanlık için kimlikler gizlidir.

**Öğrenme çıktısı analizi:** Her çıktı için ölçen soru sayısı, toplam puan (paylarla), başarı oranı, ilişkili öğrenci sayısı ve
durum (Eşiğin üstünde / Eşiğin altında / Yetersiz veri / Ölçülmedi) gösterilir; satır açılınca başarının soru soru nasıl
hesaplandığı görülür. Öğrenme çıktısı ve program çıktısı eşikleri ile "yeterli veri" için en az öğrenci sayısı notlandırma
kurallarında sürümlü olarak ayarlanır. Öğrenci incelemesinde her öğrencinin çıktı başarısı yer alır.

**Madde analizi:** Her soru için güçlük indeksi (p = ortalama puan / soru puanı) ve toplam puana göre üst–alt %27 gruplarla
ayırt edicilik indeksi (D) hesaplanır; sınavın güvenirliği Cronbach alfa ile verilir. Ayırt edicilik ve güvenirlik en az 20
öğrenciyle hesaplanır; iptal edilen sorular katılmaz. D 0,20'nin altındaki sorular incelenmek üzere işaretlenir. Açık uçlu ve
klasik sorularda puan dağılımı (0, %1–25 … tam puan) gösterilir. Analiz ekranında ve resmî formun "Madde Analizi" sayfasında yer alır.

**Kural sürümleme:** Notlandırma kuralları (sınav ağırlıkları, final alt sınırı, harf aralıkları) yerinde değiştirilmez;
bölüm başkanı bölümü için yürürlük tarihi ve gerekçe belirterek yeni sürüm oluşturur. Her ders kendi döneminde yürürlükte olan sürümle
değerlendirilir, böylece geçmiş dönemlerin sonuçları yeni kurallardan etkilenmez. Henüz yürürlüğe girmemiş sürüm silinebilir.
Varsayılan harf tablosu Selçuk Üniversitesi 2023 yönetmeliğine göredir (AA 88–100 … CC 60–65, DC 50–59 şartlı geçer, FF 0–49);
harflerin anlamları (Mükemmel, Çok İyi … Başarısız) tabloda yer alır. Harf tablosu bölüm sürümünde tamamen düzenlenebilir (harf,
katsayı, alt sınır, anlam, sonuç; satır eklenip çıkarılır) ve sunucu aralıkların tutarlılığını denetler. Ortak kurallardan
"Değiştirerek bölümüme uygula" ile düzenlenebilir bir bölüm sürümü açılır.

**Kurumsal kimlik doğrulama (LDAP):** Varsayılan olarak kapalıdır; sistem kendi hesaplarıyla çalışır (şifreler BCrypt özetiyle
tutulur). Üniversite bilgi işlem dairesinden LDAP bilgileri alındığında `appsettings.json` içindeki `KurumsalKimlik` bölümüyle açılır:

```json
"KurumsalKimlik": {
  "Etkin": true,
  "Sunucu": "ldap.selcuk.edu.tr",
  "Port": 636,
  "Ssl": true,
  "BaglanmaKalibi": "{eposta}",
  "AlanAdi": "selcuk.edu.tr"
}
```

`BaglanmaKalibi` Active Directory için `{eposta}`, OpenLDAP için örneğin `uid={kullanici},ou=people,dc=selcuk,dc=edu,dc=tr` olur
(DN içine giren değer kaçışlanır). Açıkken kurumsal e-postalı hesaplar üniversite şifresiyle girer; şifre sistemde saklanmaz, yalnızca
dizin sunucusunda doğrulanır. Hesaplar (rol, bölüm) yine sistemde tanımlanır; tanımsız kişi giremez. Kurumsal hesapların şifresi
sistemde değiştirilmez veya sıfırlanmaz. Sistem yöneticisi, dizin servisine ulaşılamadığında da girebilmek için yerel şifresini
kullanır; servis çalışmıyorsa kurumsal hesaplar yerel şifreye düşmez, "servise ulaşılamıyor" mesajı alır.

**Bölüme özel kurallar:** Notlandırma kuralları ve optik şablonlar **ortak** (bütün bölümler) veya **bölüme özel** olabilir. Ortaklar
sistemle gelir ve değiştirilmez; bölüme özel olanları o bölümün başkanı yönetir (Bölüm Yönetimi) ve başka bölümü etkilemez. Ders,
bölümünün kendi kural sürümü varsa (yürürlük döneminden itibaren) onunla, yoksa ortak sürümle değerlendirilir. Optik dosya
yüklenirken dersin bölümünün varsayılan şablonu, yoksa ortak varsayılan şablon önceden seçili gelir; başka bölümün şablonu görünmez.
Kuralları dekanlığın belirlediği önceki sürümlerden kalan fakülte kayıtları korunur ve kendi kaydı olmayan bölümlerde geçerli olur.

**Sürüm geçmişleri:** Cevap anahtarı her değiştiğinde tamamı sürüm olarak saklanır (kaydeden, tarih, gerekçe ve değişen sorular;
2. adımda "Cevap anahtarı sürüm geçmişi"). Optik şablonun alan konumları her değiştiğinde yeni sürüm oluşur; sınav okunduğu sürümün
numarasını saklar (Optik Form Ayarları → "Sürüm geçmişi"). Notlandırma kuralları yürürlük tarihli sürümlerle, öğrenme çıktıları her
dönemin ders kaydıyla tutulur.

**Not değişikliği gerekçesi:** Ham puanın elle düzeltilmesi, ham puana dönüş, bonus ekleme, ekleme silme ve kayıtlı bir
bileşen notunun değiştirilmesi gerekçe (en az 5 karakter) olmadan yapılamaz. Her değişiklik eski ve yeni değer, gerekçe,
kullanıcı ve tarihle değiştirilemez bir geçmişe yazılır; geçmiş not düzenleme ekranında ve Excel çıktısında görünür.
Açık uçlu (ve karma sınavın klasik) not dosyası notlar girildikten sonra yeniden yüklenirse sistem değişen her öğrenciyi ve
soruyu (ör. "S3: 7 → 10", "Sınava girdi → girmedi") gösterir, gerekçe ister ve her değişen soruyu geçmişe ayrı kayıt olarak
yazar. Not düzenleme ekranındaki "Soru puanları" ile bir öğrencinin açık uçlu/klasik soru puanları tek tek, gerekçeyle
düzeltilir; ham puan soru toplamından yeniden hesaplanır ve düzeltme öğrenme çıktısı başarısına da yansır.
Notlar hesaplandıktan sonra **cevap anahtarı** değiştirilirse (cevap, puan, soru iptali, birden fazla doğru) sistem kaydetmeden
önce yeni puanları hesaplar, notu değişen öğrencileri ve soruları listeler ve gerekçe ister; her öğrencinin eski ve yeni ham
puanı geçmişe yazılır. **Eşleştirme** sonradan değiştirilirse (eşleşme kaldırma, elle eşleştirme, kitapçık düzeltme) puanların
o anki hâli saklanır; eşleştirme yeniden tamamlanırken ham puanı veya sınava girme durumu değişen öğrenciler gösterilir ve
gerekçeyle geçmişe yazılır. Notu değiştirmeyen kayıtlar gerekçe istemez.

**Kitapçık eşleştirme (soru ve şık):** Birden çok kitapçıkta, cevap anahtarı adımındaki (2. adım) **Kitapçık Eşleştirme**
bölümünde her B/C… sorusunun ve şıkkının A kitapçığındaki karşılığı belirlenir. Kitapçığın soru dosyası (PDF/Word) yüklenip kişisel
veri onayı verilirse yapay zekâ eşleştirmeyi önerir; karşılığını bulamadığı soruyu boş bırakır. İki dosya da Word ise öneri ayrıca
metin karşılaştırmasıyla denetlenir, farklı sonuç çıkan soru "kontrol edin" diye işaretlenir. Öğretim elemanı her satırı elle
değiştirebilir (seçilen numara veya şık başka satırdaysa ikisi yer değiştirir). **Anahtarını A'dan Çıkar**, bu kitapçığın doğru
cevaplarını A anahtarından hesaplar. Öneri, öğretim elemanı "inceledim, onaylıyorum" demeden kaydedilmez; kaç soruda değiştirdiği
işlem kaydına yazılır. Puanlama her öğrencinin kendi kitapçık anahtarıyla yapılır; öğrenci cevapları A kitapçığı şıklarına çevrilerek
saklanır, böylece şık dağılımı, madde analizi ve öğrenci incelemesi tüm kitapçıklar için A'ya göre birleşik görülür. Eşlenen
soruların doğru cevapları uyuşmazsa kayıt reddedilir. Eşleştirme eksikken anahtar kaydedilebilir; öğrenme çıktıları adımından önce
tamamlanması gerekir. B, C, D ve E kitapçıklarının soru dosyaları sınav girişinin 1. adımında da ayrı ayrı yüklenebilir ve
2. adımda hazır gelir. Sırayla Doldur, Anahtarını A'dan Çıkar ve Temizle düğmeleri işlemin sonucunu ekranda bildirir; düğme
kullanılamıyorsa nedeni gösterilir. Deneme için `ornek-veriler/` klasöründe vizenin A ve B kitapçığı Word dosyaları vardır.

**Karma sınav:** Çoktan seçmeli ve açık uçlu sınavın yanında üçüncü biçim: test soruları optikten (S1…S25), klasik sorular
Excel not şablonundan (S26…) puanlanır; öğrencinin sınav puanı ikisinin toplamıdır. Klasik soru puanları cevap anahtarından
sonra, klasik notlar eşleştirmeden sonra girilir; cevap anahtarı değişince test kısmı yeniden hesaplanır, klasik puanlar korunur.

**Değerlendirme planı (gruplu):** Dönem notu iki gruptan oluşur: **Ara Sınav Grubu** (ör. vize %70, proje %20, kısa sınav
%10) ve **Dönem Sonu Grubu** (ör. final %100). Her grubun içindeki ağırlıklar %100'e tamamlanır; grupların dönem notuna etkisi
de toplam %100'dür (ör. ara grup %40, dönem sonu grubu %60). Grup puanı, grup içi ağırlıklarla ortalamadır; dönem notu =
ara grup puanı × grup ağırlığı + dönem sonu grup puanı × grup ağırlığı. İsteğe bağlı **Bonus (ek puan)** ayrı tanımlanır:
öğrenciye 0 ile belirlenen sınır (en fazla 20) arasında puan eklenir, dönem notu 100'ü geçemez; bonusu olmayan öğrenci eksik
not sayılmaz. Plan yoksa yönetmelikteki vize/final ağırlıkları kullanılır; grup ayrımı olmadan kaydedilmiş eski planlar
aynı sonucu verecek biçimde gruplar hâlinde gösterilir. Vize ve final notu sınav girişinden gelir (bütünleme dönem sonu
grubundaki finalin yerine geçer); ödev, proje, kısa sınav gibi bileşenlerin notları Excel şablonuyla (önce önizlenir) veya
tabloda elle girilir. Notu girilmemiş bileşen dönem notunda 0 sayılır ve işaretlenir. Dönem raporu, Excel'in Bileşen Notları
sayfası ve dönem tablosu grup puanlarını ve bonusu ayrı sütunlarda gösterir.

**Bileşen sınavları:** Kısa sınav, ödev, proje, uygulama gibi bir bileşen sınavla değerlendiriliyorsa plan kartındaki **Sınav
girişi yap** ile vize ve finaldeki aynı adımlardan geçer (çoktan seçmeli, açık uçlu veya karma; cevap anahtarı, eşleştirme, not
düzenleme, öğrenme çıktıları, analiz ve raporlar). Sınavın 100'lük notu o bileşenin notu olarak dönem notuna geçer; sınava
girmeyen öğrenci "Girmedi" olarak işaretlenir. Bir bileşenin notu ya Excel'den ya sınavdan gelir, ikisi birlikte kullanılmaz;
sınavı olan bileşen plandan çıkarılamaz, yeniden adlandırılırsa sınavın adı da değişir.

**Bologna:** Her dersin yarıyılı, ulusal kredisi, AKTS'si, haftalık saatleri, öğrenme çıktıları ve öğrenme çıktılarının bölümün
program çıktılarına katkı düzeyleri (1-5) ders sayfasındaki **Bologna Bilgileri** ekranında elle veya Excel şablonuyla girilir; Excel
önce önizlenir ve kayıtlı bilgilere göre değişiklikler (eski → yeni) listelenir. Program çıktılarını yalnızca bölüm
başkanı tanımlar.

**Bologna'dan Dersleri Getir:** Bölüm başkanı Bölüm Panosu'ndan bölümün Bologna ders listesini toplu aktarır. İndirilen şablon
bölümün derslerinin en son bilgileriyle doludur (Dersler, Öğrenme Çıktıları, Program Çıktıları sayfaları). Yüklenen liste seçilen açık
dönem ve öğretim türü için karşılaştırılır: her ders **Yeni** (bu dönem yoksa önceki dönemdeki kaydına göre farklarıyla),
**Değişen** (alan alan eski → yeni), **Aynı**, **Başka dönem** (tek yarıyıllar güz, çiftler bahar), **Hatalı** veya **Çakışma** olarak
gösterilir. Bölüm başkanı seçtiklerini onaylayınca dersler açılır veya güncellenir; sınav sorusuyla ilişkili öğrenme çıktısı silinmez,
geçmiş ve arşivdeki dönemlerin kayıtları değişmez. Aktarım işlem kaydına yazılır. Bir sınav raporu veya dönem raporu bölüm
başkanlığına gönderilmiş ya da onaylanmış dersin Bologna bilgileri (AKTS, saatler, öğrenme çıktıları, katkı düzeyleri) **kilitlenir**:
aktarımda "Kilitli" görünür ve güncellenmez; değişiklik için gönderim geri çekilir veya bölüm başkanı revizyon ister.
**Ekip önerisi:** Bologna'daki dersin koordinatörü/öğretim elemanı (canlı listede "Koordinatör", şablonda isteğe bağlı
"Öğretim Elemanı" sütunu; şablon son dönemdeki sorumluyla dolu gelir) sistemdeki hesaplarla eşleştirilir: unvanlar, büyük/küçük
harf ve Türkçe karakter farkları yok sayılır. Eşleşen öğretim elemanı, ekibi olmayan derse **sorumlu olarak önerilir**; bölüm
başkanı "Bologna'daki öğretim elemanlarını sorumlu olarak ata" seçeneğiyle onaylar (bilgileri aynı olan ders de yalnızca atama
için seçilebilir). Dersin mevcut ekibi hiçbir zaman değiştirilmez; bulunamayan veya aynı adda birden çok hesabı olan ad önerilmez.
Liste iki yoldan gelir: **Bologna sisteminden (canlı)** — bölümün Bologna Bilgi Paketi adresi (ör.
`https://bolognayeni.selcuk.edu.tr/teknoloji_fakultesi-bilgisayar_muhendisligi/dersler`) bir kez kaydedilir, "Bologna'dan Getir"
düğmesi ders listesini, öğrenme çıktılarını ve program çıktısı ilişkilerini doğrudan sitedeki ders sayfalarından okur (yalnızca
`Bologna:Adres` ayarındaki sunucuya bağlanılır; sonuç 10 dakika önbelleğe alınır). Site ulaşılamazsa aynı karşılaştırma
**Hazır Listeyle Karşılaştır** düğmesiyle (sitenin sistemle gelen tarihli kopyası) veya **Excel şablonuyla** yapılır.
İlk kurulumda Bilgisayar Mühendisliği'nin adresi ve program çıktıları hazır gelir. Bologna sitesi program çıktısı katkısını düzey olarak vermediği için canlı aktarımda ilişkili
çıktıların katkısı varsayılan değerle (ilk ilişki 4, diğerleri 3) gelir; ders sayfasındaki Bologna Bilgileri ekranında düzeltilebilir.
Sınav analizi ve dönem raporunda her program çıktısının başarısı, katkı veren öğrenme çıktılarının başarılarının katkı
düzeyiyle ağırlıklı ortalaması olarak hesaplanır; %50 hedefinin altında kalan çıktılar işaretlenir, otomatik değerlendirme
metnine ve Excel raporlarının "Program Çıktıları" sayfasına yazılır.

**Raporların bölüm başkanlığına gönderilmesi:** Sınav analiz raporu ve dönem değerlendirme raporu oluşturulduğu anda bölüm
başkanlığına açılmaz. Dersin ekibi **İncele ve Gönder** penceresinde raporun bölüm başkanlığına gidecek halini (PDF önizlemesi) ve
otomatik kontrolleri görür: kaydedilmemiş değerlendirme metni, metinde analizle uyuşmayan sayılar, çıktıyla eşleştirilmemiş sorular,
kararı bekleyen öneriler; dönem raporunda ayrıca eksik notlar, gönderilmemiş sınav raporları ve dönem yorumu. Kontroller göndermeyi
engellemez; **"Raporu inceledim, bu haliyle onaylıyorum"** kutusu işaretlenmeden ise sunucu raporu göndermez ve bu onay işlem
kaydına yazılır. Bölüm başkanı raporu **onaylar** veya
gerekçesini yazarak **revizyon ister**. Bölüm Panosu'ndaki "Onayınızı bekleyen raporlar" listesi gönderilen sınav ve dönem
raporlarını ders, rapor türü ve öğretim elemanıyla tek yerde toplar. Durumlar Taslak → Gönderildi → (Revizyon İstendi) → Onaylandı olarak izlenir; her geçiş
kimin yaptığı ve notuyla geçmişe ve işlem kaydına yazılır. Bölüm başkanlığı ve dekanlık yalnızca gönderilmiş raporları görür
(panoda taslak raporların yalnızca durumu görünür; ödev ve proje gibi bileşenlerin notları da dönem raporuyla birlikte açılır;
bölüm/fakülte raporundaki toplam ve ortalamalar, bakan kişi dersi kendisi verse bile yalnızca gönderilmiş dönem raporlarından hesaplanır). Gönderilmiş veya onaylanmış raporu etkileyen her değişiklik sunucuda tek bir filtreyle reddedilir: ekip önce
gönderimi geri çeker, onaylanmış raporda ise bölüm başkanının revizyon istemesi gerekir.

**İşlem kayıtları:** Girişler ve başarısız giriş denemeleri, kullanıcı/rol/şifre işlemleri, kurum ve ayar değişiklikleri,
sınav girişi, eşleştirme ve not düzeltmeleri kimin yaptığı, ne zaman yapıldığı ve "önce → sonra" ayrıntısıyla kaydedilir.
Kayıtlar İşlem Kayıtları ekranında filtrelenip PDF, Word veya Excel olarak indirilebilir; değiştirilemez ve silinemez.
Puan düzeltme, cevap anahtarı, değerlendirme planı, ders yardımcıları, rapor durumu, kullanıcı ve kurum tanımı
değişikliklerinde **önceki ve yeni değer** kayıtta ayrı alanlarda tutulur; ekranda yan yana gösterilir, Excel'de ayrı
sütunlardır ve "Yalnızca değişiklikler" süzgeciyle listelenir.

**İşlem Geçmişi (hiyerarşik görünüm):** Kullanıcı menüsündeki ve ders sayfasındaki **İşlem Geçmişi** kayıtları akademik
hiyerarşiye göre gösterir: her öğretim elemanı kendi işlemlerini; dersin sorumlusu dersindeki tüm işlemleri (yardımcılarının
yaptıkları dahil); bölüm başkanı bölümünün derslerindeki ve bölüm hesaplarının işlemlerini; dekanlık fakültesinin işlemlerini
görür. Dekanlık bütün kayıtlara **Dekanlık İşlemleri → İşlem Kayıtları**'ndan ulaşır; kullanıcı menüsünde ayrıca İşlem Geçmişi
bulunmaz, ders sayfasındaki bağlantı o dersin geçmişini açar. Başkalarının oturum kayıtları (giriş, başarısız giriş) İşlem Geçmişi'nde
gösterilmez, yalnızca İşlem Kayıtları'nda görülür.

**Ders ekibi:** Her dersin bir **sorumlu öğretim elemanı** vardır; sorumlu, derse **yardımcı** (ör. araştırma görevlisi) ekleyebilir. **Bölüm başkanı** Bölüm Panosu'ndaki "Ekibi düzenle" ile kendi bölümünün derslerine bir veya birden fazla öğretim elemanı atar ve sorumluyu seçer (dekanlık ekibi yalnızca görür; arşivdeki dersin ekibi değiştirilemez). Yardımcı, atandığı derste sorumluyla aynı sınav ve değerlendirme işlemlerini yapar: sınav girişi, değerlendirme planı, sınavı silme ve çöp kutusundan geri alma, rapor ve sınavın değerlendirme metni (metni son kaydeden ve zamanı ekranda görünür, her kayıt işlem kaydına yazılır); dersi silmek, çöp kutusundan kalıcı silmek ve yardımcıları belirlemek sorumluya aittir.

## Geliştirme aşamaları

Proje aşama aşama geliştirildi: ilk tur 14 aşama (vize), ikinci tur yönergeye göre 30 iş paketi (final), üçüncü tur proje
incelemesi ve son kontroller sonrasında paket 31–99; her paket ayrı commit. Ayrıntılar için [docs/YOL_HARITASI.md](docs/YOL_HARITASI.md).
