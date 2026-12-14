# Veritabanı Tasarımı

PostgreSQL 16 üzerinde Entity Framework Core 8 (code-first) ile oluşturulur. Uygulama açılırken bekleyen
migration'lar otomatik uygulanır ve başlangıç verisi eklenir (`backend/Sds.Api/Data/BaslangicVerisi.cs`).

## Varlık ilişki şeması

```mermaid
erDiagram
    Fakulteler ||--o{ Bolumler : ""
    Bolumler ||--o{ Dersler : ""
    Bolumler |o--o{ Kullanicilar : "öğretim elemanı"
    AkademikDonemler ||--o{ Dersler : "yıl + dönem"
    Kullanicilar ||--o{ DersEgitmenleri : "eğitmenidir"
    Dersler ||--o{ DersEgitmenleri : ""
    Kullanicilar ||--o{ SifreSifirlamaTalepleri : "talep eder"
    Dersler ||--o{ OgrenmeCiktilari : ""
    Dersler ||--o{ Sinavlar : "vize / final / bütünleme"
    Sinavlar ||--o{ SinavSorulari : ""
    Sinavlar ||--o{ KitapcikSorulari : "cevap anahtarı"
    Sinavlar ||--o{ SinavSonuclari : ""
    Sinavlar ||--o{ EslesmeyenOptikKayitlari : ""
    Sinavlar ||--o{ SoruOgrenmeCiktilari : ""
    OgrenmeCiktilari ||--o{ SoruOgrenmeCiktilari : ""
    Ogrenciler ||--o{ SinavSonuclari : ""
    SinavSonuclari ||--o{ SoruCevaplari : ""
    SinavSonuclari ||--o{ PuanEklemeleri : "bonus / proje"
```

## Tablolar

| Tablo | Açıklama |
|---|---|
| `CevapAnahtariSurumleri` | Cevap anahtarının sürümleri (yönerge: cevap anahtarları sürümlenir): sınav, sürüm no, tarih, kaydeden, gerekçe, önceki sürüme göre değişenlerin özeti ve anahtarın tamamı (JSON: soru puanları, iptaller, kitapçık cevapları). İçerik değişmeden yapılan kayıt sürüm oluşturmaz. |
| `OptikSablonSurumleri` | Optik şablon sürümleri: şablon (silinirse boş kalır, ad saklanır), sürüm no, tarih, değiştiren, alan konumları (JSON) ve özeti. Sınav, optik dosyanın okunduğu sürümü `Sinavlar.OptikSablonSurumNo` ile saklar. |
| `HataKayitlari` | Beklenmeyen hatalar: tarih, istek yöntemi ve yolu (sorgu metni olmadan), durum kodu, kullanıcı (ad anlık görüntüsüyle), hata türü, mesaj, teknik ayrıntı (yığın izi, en fazla 8000 karakter), iz kimliği. Kullanıcıya gösterilen hata kodu `H` + kayıt numarasıdır. Şifre, token ve istek gövdesi yazılmaz. |
| `IslemKayitlari` | Değiştirilemez işlem kayıtları (audit log): tarih, işlemi yapan (ad anlık görüntüsüyle), kategori, işlem, hedef (ders/sınav adı metin olarak; silinse de kalır), ders/sınav no, "önce → sonra" ayrıntısı, başarı durumu, IP. Yalnızca eklenir: uygulama ve PostgreSQL tetikleyicisi (`islem_kaydi_koruma`) güncellemeyi ve silmeyi reddeder. Şifreler hiçbir kayda yazılmaz. |
| `NotDegisiklikleri` | Not değişikliği geçmişi (yönerge: eski/yeni değer, kullanıcı, tarih, gerekçe): ders, sınav veya bileşen, öğrenci (no ve ad anlık görüntüsüyle), işlem türü (elle düzeltme, ham puana dönüş, bonus, ekleme silme, proje notu, bileşen notu, soru puanı, not dosyası, cevap anahtarı, eşleştirme), eski ve yeni not, zorunlu gerekçe, kullanıcı. Sınav silinse de kalsın diye yabancı anahtar yoktur. Yalnızca eklenir: uygulama ve PostgreSQL tetikleyicisi (`not_degisikligi_koruma`) güncellemeyi ve silmeyi reddeder. Tek istisna KVKK anonimleştirmesidir: tetikleyici yalnızca `OgrenciNo` ve `AdSoyad` sütunlarının anonim değerlere (`ANON-0000123`, "Anonimleştirilmiş Öğrenci") çevrilmesine izin verir, diğer tüm sütunlar aynı kalmak zorundadır. |
| `Fakulteler` | Fakülteler (ör. Teknoloji Fakültesi). |
| `Bolumler` | Fakülteye bağlı bölümler. Her ders ve her öğretim elemanı bir bölüme aittir; dersi veya kullanıcısı olan bölüm silinemez. |
| `AkademikDonemler` | Yöneticinin tanımladığı dönemler (yıl + Güz/Bahar, benzersiz). Biri `Guncel` işaretlidir. Dersler `(AkademikYil, Donem)` yabancı anahtarıyla tanımlı bir döneme bağlıdır; dersi olan dönem silinemez. `Durum`: Açık → Kapalı (yeni ders açılmaz, düzeltmeler sürer, yeniden açılabilir) → Arşiv (salt okunur, geri açılmaz); `DurumTarihi` ve `DurumuDegistiren` son değişikliği tutar. Arşivdeki dönemin derslerine ve sınavlarına yazan her istek uygulama katmanında tek bir filtreyle (`ArsivKorumasi`) reddedilir. |
| `Kullanicilar` | Bilgi işlem (sistem yöneticisi), öğretim elemanları, bölüm başkanları ve dekanlık hesapları. `SifreDegistirmeli` ilk girişte şifre değişikliğini zorunlu kılar. `Rol`: Admin, OgretimUyesi (öğretim elemanı), BolumBaskani, Dekanlik. `BolumId` öğretim elemanı ve bölüm başkanının bölümü; `FakulteId` yalnızca dekanlık hesabının fakültesi (sistem yöneticisinde ikisi de boş). Bir bölümün tek aktif başkanı olur. `BolumIzleme` dekanlığın ekran tercihidir (Bölümleri İzleme bölümü açık mı); yetkiyi değiştirmez. |
| `SifreSifirlamaTalepleri` | Bekleyen / onaylanan / reddedilen şifre sıfırlama talepleri. |
| `Dersler` | Ders kodu, adı, akademik yıl, dönem, NÖ/İÖ, sınıf, bölümü ve Bologna bilgileri (AKTS, teorik/uygulama saati, zorunlu/seçmeli). `SilinmeTarihi`/`SilenAdi`: çöp kutusu (silinen ders genel sorgu filtresiyle gizlenir, 30 gün geri alınabilir); benzersiz indeks yalnızca silinmemiş derslere uygulanır. `Yariyil` ve `Kredi`: Bologna yarıyılı (tek: güz, çift: bahar) ve ulusal kredi; "Bologna'dan Dersleri Getir" ile toplu aktarılır. |
| `DersEgitmenleri` | Ders – öğretim elemanı ataması ve görevi (`Gorev`: Sorumlu / Yardımcı). Her dersin tek sorumlusu olur (filtreli benzersiz indeks). Yardımcı sorumluyla aynı sınav ve değerlendirme işlemlerini yapar; dersi silme, kalıcı silme ve yardımcı yönetimi sorumluya aittir. |
| `OgrenmeCiktilari` | Dersin öğrenme çıktıları. |
| `DegerlendirmeBilesenleri` | Dersin değerlendirme planı: bileşen türü (Vize, Final, Kısa Sınav, Ödev, Proje, Laboratuvar, Uygulama, Sunum), adı ve ağırlığı (toplam %100; tam bir final, en fazla bir vize). Plan yoksa yönetmelikteki vize/final ağırlıkları kullanılır. |
| `BilesenNotlari` | Sınav dışı bileşenlerde öğrencinin 100 üzerinden notu (vize ve final notu sınav girişinden gelir). Bileşen silinince notları da silinir. |
| `ProgramCiktilari` | Bölümün program çıktıları (PÇ1, PÇ2, …; bölüm + sıra benzersiz). Bölüm başkanı düzenler. |
| `CiktiKatkilari` | Bologna katkı matrisi: öğrenme çıktısının program çıktısına katkı düzeyi (1-5, CHECK kısıtı). Katkı yoksa satır tutulmaz; çıktı silinince katkıları da silinir. |
| `Ogrenciler` | OBİS sınıf listesinden gelen öğrenciler; öğrenci numarası sınavlar arası ortak anahtardır. `AnonimlestirmeTarihi`: KVKK anonimleştirmesi yapıldıysa (numara `ANON-…`, ad "Anonimleştirilmiş Öğrenci"; puanlar istatistik için kalır). |
| `Sinavlar` | Bir dersin vize, final veya bütünleme sınavı (ders başına her türden bir tane) ya da değerlendirme planındaki bir bileşenin (kısa sınav, ödev, proje…) sınavı (`Tur` = Bilesen, `BilesenId` ve bileşen adının anlık görüntüsü `BilesenAdi`; bileşen başına bir tane). Format (çoktan seçmeli, açık uçlu, karma), soru sayısı, kitapçık sayısı, sihirbaz durumu; karma sınavda klasik soru sayısı (`KlasikSoruSayisi`) ve klasik notların yüklenip yüklenmediği (`KlasikNotlarYuklendi`). `SilinmeTarihi`/`SilenAdi`: çöp kutusu; silinmiş sınav ve silinmiş dersin sınavları sorgularda görünmez. | Notlar hesaplandıktan sonra eşleştirme değiştirilirken `PuanlamaGoruntusu` o anki ham puanları tutar (yeniden tamamlanınca karşılaştırılıp silinir). `OrnekKagitSayisi`: raporlarda grup başına gösterilecek örnek kâğıt sayısı (1-10, varsayılan 1). |
| `SinavSorulari` | Soruların A kitapçığı sırasıyla puanları, iptal durumu ve karma sınavda klasik soru işareti (`Klasik`; klasik sorular test sorularından sonra numaralanır). |
| `KitapcikSorulari` | Her kitapçığın cevap anahtarı ve sorunun A kitapçığındaki karşılığı (kitapçık soru eşleştirme). |
| `SinavSonuclari` | Öğrencinin sınav sonucu: eşleşme durumu, kitapçık, optik cevaplar, doğru/yanlış/boş, ham puan, elle düzeltilen puan. |
| `SoruCevaplari` | Öğrencinin her soruya verdiği cevap (A kitapçığı sırasına çevrilmiş) ve aldığı puan. |
| `PuanEklemeleri` | Bonus ve proje / ek sınav notu eklemeleri. |
| `EslesmeyenOptikKayitlari` | Optik dosyada olup sınıf listesinde bulunamayan kayıtlar (elle eşleştirilir veya göz ardı edilir). |
| `SoruOgrenmeCiktilari` | Öğrenme çıktısı – soru ilişkileri: düzey (her soruda tek birincil, diğerleri ikincil), puan payı (%; bir sorunun payları toplamı 100, çıktı başarısı paylarla ağırlıklandığı için çift sayım olmaz), gerekçe ve yapay zekâ önerisinden kabul edilip edilmediği. |
| `SoruDosyalari` | Sınavın soru dosyaları (PDF/Word; kitapçık başına bir tane): kitapçık, ad, tür, içerik, yükleyen, son yapay zekâ önerisi (JSON; A kitapçığında cevap anahtarı, diğerlerinde A ile eşleştirme) ve çağrı no. Sınav silinince silinir. |
| `SoruMetinleri` | Onaylanmış soru metinleri ve seçenekleri (A kitapçığı numarasıyla). Cevap anahtarı yapay zekâ önerisinden kaydedilince yazılır. |
| `Onlemler` | Sürekli iyileştirme (MÜDEK) kayıtları: kaynak ders (sorunun görüldüğü dönem) ve ders kodu, hedef (öğrenme çıktısı, program çıktısı veya genel) ve hedefin o dönemki açıklaması, sorun, önlem, sorumlu, uygulama dönemi, önceki başarı (analizden veya elle), durum (planlandı, uygulandı, değerlendirildi), etki ve değerlendirme notu, kaynak iyileştirme önerisi. Sonraki başarı saklanmaz; uygulama dönemindeki aynı kodlu dersin dönem analizinden hesaplanır. |
| `BankaSorulari` | Soru bankası (ders koduna bağlı): tür, metin, metnin normalleştirilmiş parmak izi (tekrar kullanımı bulmak için), seçenekler, doğru cevap, konu, not. Geçmiş başarı saklanmaz; kullanımların sınav analizinden hesaplanır. |
| `SoruKullanimlari` | Banka sorusunun bir sınavdaki kullanımı (sınav + A kitapçığı soru no, benzersiz). Sınav silinirse kullanım da silinir; son kullanımı kaldırılan banka sorusu silinir. |
| `IyilestirmeOnerileri` | Sınavın iyileştirme önerileri: tür (öğretim, soru, çıktı, genel), başlık, metin, gerekçe sayıları (JSON; analizden okunan gerçek değerle), tutarlılık ve not, kaynak (yapay zekâ çağrısı ve modeli ya da öğretim elemanı), karar (bekliyor, kabul, düzenlenerek kabul, ret), düzenlenmiş metin, karar veren ve tarih. Sınav silinince silinir. |
| `YzAyarlari` | Yapay zekâ ayarı (tek kayıt): açık/kapalı, sağlayıcı (Deneme, Gemini, Claude), Gemini ve Claude model adları. `GeminiAnahtari` ve `ClaudeAnahtari` ekrandan girilen anahtarın AES-256-GCM ile şifreli hâlidir; şifreleme anahtarı veritabanında değil sunucu ayarındadır. Boşsa sunucu ayarındaki anahtar kullanılır. |
| `YzCagrilari` | Değiştirilemez yapay zekâ çağrı kayıtları: tarih, kullanıcı, amaç, sağlayıcı, istenen ve yanıtı üreten model/sürüm, ders/sınav, maskelenen kişisel veri sayısı, gönderilen ve alınan metin (kimliksizleştirilmiş), token sayıları, süre, başarı/hata. PostgreSQL tetikleyicisi (`yz_cagrisi_koruma`) güncellemeyi ve silmeyi reddeder. |
| `KuralSurumleri` | Notlandırma kuralı sürümleri: sürüm no, yürürlük tarihi ve bundan türetilen akademik yıl/dönem, vize/final ağırlıkları (%40/%60), final alt sınırı (30), öğrenme çıktısı ve program çıktısı başarı eşikleri (%50/%50), çıktı başarısının yorumlanması için en az öğrenci sayısı (5), gerekçe, oluşturan. `BolumId` doluysa yalnızca o bölümün dersleri için geçerlidir (bölüm başkanı tanımlar); bölümün kendi sürümü yoksa fakültenin, o da yoksa ortak sürüm kullanılır. Ders, yürürlük dönemi kendi döneminden sonra olmayan en yeni sürümle değerlendirilir; yeni sürüm geçmiş dönemleri etkilemez ve geriye dönük oluşturulamaz. Sürüm 1 (2020-2021 Güz) eski tek ayardan taşındı. |
| `HarfNotuAraliklari` | Bir kural sürümünün mutlak değerlendirme harf notu tablosu (AA–FF; Selçuk Üniversitesi). |
| `OptikSablonlari` | Adlandırılmış optik form şablonları: ortak veya bölüme özel (`BolumId`); her kapsamın bir varsayılanı olur, ad bölüm içinde tektir. Sınav, okunduğu şablonu (`Sinavlar.OptikSablonId`) ve adını (`OptikSablonAdi`) saklar; şablon silinse de ad kalır. |
| `OptikFormAlanlari` | Her şablon için alanların başlangıç/bitiş indeksleri (veritabanında 0 tabanlı; ekranda 1'den başlar). Cevaplar için bitiş boşsa satır sonuna kadar okunur. |

## Başlangıç verisi

### Demo hesaplar

Bu hesaplar yalnızca tanıtım ve testler için veritabanı ilk oluşturulurken eklenir; şifreleri sabittir.
Sistemin kendisi tahmin edilebilir şifre kullanmaz: yöneticinin eklediği her hesaba ve onaylanan her şifre sıfırlama
talebine rastgele, tek kullanımlık bir **geçici şifre** üretilir. Geçici şifre yöneticiye yalnızca bir kez gösterilir
(veritabanında yalnızca BCrypt özeti tutulur) ve kullanıcı ilk girişte kendi şifresini belirlemek zorundadır.

| Rol | E-posta | Personel no | Şifre |
|---|---|---|---|
| Bilgi İşlem | `admin@selcuk.edu.tr` | 10001 | `admin10001*` |
| Öğretim Elemanı | `elif.yildirim@selcuk.edu.tr` | 20417 | `elif.yildirim20417*` |
| Öğretim Elemanı | `mehmet.kaya@selcuk.edu.tr` | 20533 | `mehmet.kaya20533*` |
| Bölüm Başkanı | `ahmet.arslan@selcuk.edu.tr` | 20101 | `ahmet.arslan20101*` |
| Dekanlık | `dekanlik.teknoloji@selcuk.edu.tr` | 10002 | `dekanlik.teknoloji10002*` |

### Demo dersler (2026-2027 Güz)

| Kod | Ders | Sınıf | Eğitmen |
|---|---|---|---|
| 3301751 | Bilgisayar Mühendisliği Uygulamaları | 4 | Elif Yıldırım |
| 3301104 | Ayrık Matematik | 1 | Elif Yıldırım |
| 3302205 | Veri Yapıları ve Algoritmalar | 2 | Mehmet Kaya |

### Varsayılan optik form düzeni

| Alan | Başlangıç | Bitiş |
|---|---|---|
| Öğrenci numarası | 0 | 8 |
| Sınav türü | 9 | 9 |
| Ad soyad | 10 | 30 |
| Kitapçık türü | 31 | 31 |
| Cevaplar | 32 | soru sayısı kadar |


**Fakülte kapsamı (paket 45):** `KuralSurumleri.FakulteId` ve `OptikSablonlari.FakulteId` boşsa kayıt ortaktır (tüm fakülteler), doluysa o fakülteye özeldir. Varsayılan şablon kendi kapsamında tektir.
