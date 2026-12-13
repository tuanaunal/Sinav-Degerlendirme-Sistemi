# Örnek Veriler

Sistemi gerçekçi bir sınıfla denemek için üretilmiş dosyalar. Tamamı kurgusaldır; gerçek öğrencilere ait değildir.
Dosyalar sabit tohumlu bir üretici ile oluşturulur; her çalıştırmada aynı içerik çıkar:

```bash
dotnet run --project araclar/Sds.OrnekVeri
```

**Ders:** 3301751 – Bilgisayar Mühendisliği Uygulamaları · 2026-2027 Güz · 4. sınıf · Normal Öğretim  
**Öğretim üyesi:** Dr. Öğr. Üyesi Züleyha Yılmaz Acar (sistemdeki gerçek fakülte verisinde bu dersin sorumlusu)  
**Sınıf mevcudu:** 120 öğrenci (104'ü 2023 girişli, 16'sı dersi tekrar alan 2022 / 2021 girişli)

## Dosyalar

| Dosya | Ne için | Biçim |
|---|---|---|
| `OBIS_Sinif_Listesi_3301751_2026-2027_Guz.xlsx` | Vize ve final sınıf listesi | OBİS sınav şablonu: başlık bilgileri + `Sıra No, Öğrenci No, Adı, Soyadı, Sınıf, Durum` |
| `Optik_3301751_Vize.txt` | Vize (çoktan seçmeli, 25 soru, A/B kitapçık) | Optik okuyucu çıktısı, Windows-1254, sabit genişlik |
| `Final_Acik_Uclu_Notlar_3301751.xlsx` | Final (açık uçlu, 10 soru × 10 puan) | `OGRENCINO, ADSOYAD, S1 … S10` |
| `Proje_Notlari_3301751.xlsx` | Not düzenleme adımında "Proje Notları Yükle" | `OGRENCINO, ADSOYAD, SINAVNOTU` (sınav notuna eklenecek 1–5 puan) |
| `Vize_Sorulari_3301751.docx` | Vize soru dosyası (2. adımda "Soru dosyasından ayrıştır") | Word: 25 soru, A–E şıkları, her soruda "(4 puan)", sonda "CEVAP ANAHTARI" bölümü; doğru şıklar vize A kitapçığı anahtarıyla aynıdır |
| `Vize_Sorulari_3301751_B_Kitapcigi.docx` | Vize B kitapçığı (2. adımda "Kitapçık Eşleştirme") | Word: aynı 25 soru farklı sırada, her üçüncü soruda iki şık yer değiştirmiş; cevap anahtarı yoktur, A kitapçığından çıkarılır |
| `OBIS_Sinif_Listesi_3301751_2026-2027_Guz_Butunleme.xlsx` | Bütünleme sınıf listesi (yalnızca hakkı olan 61 öğrenci) | OBİS sınav şablonu |
| `Optik_3301751_Butunleme.txt` | Bütünleme (çoktan seçmeli, 25 soru, A/B kitapçık) | Optik okuyucu çıktısı |
| `Karma_Klasik_Notlar_3301751.xlsx` | Karma sınavın klasik kısmı (vize optiği test kısmıdır) | `OGRENCINO, ADSOYAD, S26, S27` (sistemin klasik not şablonunun doldurulmuş hâli) |
| `Bologna_Ders_Listesi_Bilgisayar_Muhendisligi.xlsx` | Bölüm başkanı: "Bologna'dan Dersleri Getir" toplu aktarımı | Aktarım şablonu: `Dersler`, `Öğrenme Çıktıları` (PÇ1–PÇ11 katkıları), `Program Çıktıları`, `Açıklama` sayfaları |

## Optik dosya düzeni

Sistemin **Standart Optik Form** şablonuyla (varsayılan) birebir uyumludur. Konumlar ekrandaki gibi 1'den başlar, bitiş dahildir:

| Alan | Konum | Örnek |
|---|---|---|
| Öğrenci numarası | 1–9 | `233301014` |
| Sınav türü | 10 | `1` vize, `3` bütünleme |
| Ad soyad | 11–31 | `AYŞE NAZ YALÇIN` (21 karakteri aşan adlar kesilir) |
| Kitapçık türü | 32 | `A` / `B` |
| Cevaplar | 33 → satır sonu | `A`–`E`, boş bırakılan soru için boşluk, birden fazla işaretleme için `*` |

İlk iki satır, öğretim üyesinin optiğe okuttuğu **cevap anahtarı** kağıtlarıdır (numara `000000000`, ad `CEVAP ANAHTARI`,
kitapçık A ve B). Cevap anahtarı adımında "Optikten seç" ile bu satırlar seçilir.

## Bilerek eklenen gerçek hayat durumları (vize)

| Durum | Öğrenci | Sistemde nerede görülür |
|---|---|---|
| 5 öğrenci sınava girmemiş | — | Veri eşleştirme: "sınava girmedi" |
| Numaranın ilk hanesi yanlış kodlanmış (`133301032`) | Ayşe Naz Yalçın | Veri eşleştirme: öneri olarak sunulur, öğretim üyesi onaylar |
| Numaranın bir hanesi yanlış kodlanmış (`233307110`) | Emre Bayram | Veri eşleştirme: öneri olarak sunulur, öğretim üyesi onaylar |
| Numara hiç kodlanmamış | Meryem Yaman | Veri eşleştirme: isimden elle eşleştirilir |
| Kitapçık türü boş bırakılmış | Ece Şen (B kitapçığı) | Puanlama: kitapçık sorulur |
| Sınıf listesinde olmayan öğrenci (`233302014`, başka şube) | Burak Şahin | Veri eşleştirme: göz ardı edilir |
| 3. soru çok kolay | — | Analiz: ~%97 doğru |
| 10. soru çok zor | — | Analiz: ~%3 doğru |
| 17. soruda öğrencilerin büyük çoğunluğu B'yi seçmiş, anahtar D | — | Analiz: cevap anahtarı hatası şüphesi |

## Karma sınav denemesi

Karma sınavda test soruları optikten, klasik sorular not dosyasından puanlanır. Örnek, vize optiğini test kısmı olarak kullanır:

1. Vize için **1. adımda** biçim olarak **Karma** seçin; `Optik_3301751_Vize.txt` ve sınıf listesini yükleyin.
2. **2. adımda** 25 test sorusuna toplam **75 puan** verin (her soru 3 puan) ve cevap anahtarını optikten seçin. Ardından klasik
   soruları **S26 = 10**, **S27 = 15** puan olarak kaydedin (toplam 100).
3. **3. adımda** eşleştirmeyi vizedeki gibi yapın (öneriler, numarasız kağıt, başka şube, kitapçığı boş kağıt).
4. **4. adımda** `Karma_Klasik_Notlar_3301751.xlsx` dosyasını klasik not dosyası olarak yükleyin.

Dosyada bilerek bırakılan durumlar:

| Durum | Öğrenci | Sistem ne yapar |
|---|---|---|
| Klasik kısmı boş bırakılmış | İbrahim Yıldız (`233301019`) | Klasik puanı 0 sayılır ("notu olmayan 1 öğrenci") |
| Sınava girmediği hâlde satırına not yazılmış | Uğur Doğan (`233301016`) | Not işlenmez; "optiğe göre sınava girmeyen 1 öğrencinin notu işlenmedi" uyarısı çıkar |
| Sınıf listesinde olmayan öğrenci | Burak Şahin (`233302014`) | Not işlenmez; "sınıf listesinde olmayan 1 numara atlandı" bildirilir |

Sonuç: 114 öğrenci puanlanır, 1 öğrencinin klasik notu yoktur. Her öğrencinin test puanı, klasik puanı ve toplamı
`_dogrulama/karma_beklenen_sonuclar.csv` dosyasındadır (ortalama toplam 52,2).

## Bologna yedek ders listesi (gerçek veri)

`Bologna_Yedek_Ders_Listesi_Bilgisayar_Muhendisligi.xlsx`, bölümün Bologna Bilgi Paketi'nin 9 Aralık 2026 tarihli Excel kopyasıdır:
61 ders (37 güz, 24 bahar), 545 öğrenme çıktısı, program çıktısı ilişkileri ve dersin öğretim elemanı. Bologna sitesine ulaşılamadığında
bölüm başkanı **Bologna'dan Dersleri Getir** ekranında **Hazır Listeyle Karşılaştır** düğmesiyle kullanır (aynı dosya sistemin içindedir). `araclar/Sds.FakulteVerisi/veri/bologna_excel.py` ile üretilir.

## Bologna toplu aktarım denemesi

Bölüm başkanı hesabıyla (ahmet.arslan@…) **Bologna'dan Dersleri Getir** ekranında 2026-2027 **Güz** seçilip
`Bologna_Ders_Listesi_Bilgisayar_Muhendisligi.xlsx` yüklenir. Önizlemede şu durumlar görülür:

| Durum | Dersler | Açıklama |
|---|---|---|
| Yeni | 3301101 Programlamaya Giriş, 3302201 Nesneye Yönelik Programlama, 3303201 Veritabanı Yönetim Sistemleri, 3304703 Yapay Zekâya Giriş (seçmeli) | Bu dönem sistemde yok; onaylanınca açılır |
| Değişen | 3301104 Ayrık Matematik, 3302205 Veri Yapıları ve Algoritmalar | Yarıyıl, kredi, AKTS, saatler ve öğrenme çıktıları eklenir |
| Değişen | 3301751 Bilgisayar Mühendisliği Uygulamaları | AKTS 5 → 6, ÖÇ3 açıklaması güncellenmiş |
| Başka dönem | 3302206 Bilgisayar Ağları (4. yarıyıl) | Bahar dönemine ait; Bahar seçilerek aktarılır |
| Hatalı | 3304705 Görüntü İşleme | Yarıyıl yerine "Güz" yazılmış, ÖÇ2–PÇ2 katkısı 7 (0–5 olmalı); aktarılamaz |
| Uyarı | 3305999 | Öğrenme çıktısı var ama Dersler sayfasında yok; atlanır |

Dosya uygulandıktan sonra yeniden yüklenirse uygulanan dersler **Aynı** görünür. Uygulama gerçek kayıtları değiştirir
(dersler açılır, BMU'nun AKTS'si ve ÖÇ3'ü güncellenir); yalnızca görmek için önizlemede bırakın. Sınav sorusuyla ilişkili
öğrenme çıktısı hiçbir zaman silinmez, geçmiş dönem kayıtları değişmez.

## Hoca örneği (`hoca-ornegi/`)

Ders yönergesiyle birlikte verilen örnek dosyalar (kurgusal öğrenciler). Optik düzeni sistemin varsayılanından farklıdır;
yanlış şablonun fark edilmesini ve dosyanın doğru şablon seçilerek okunmasını denemek için kullanılır.

| Dosya | Biçim |
|---|---|
| `ornek_optik_cikti.txt` | 25 soru, A/B kitapçık, UTF-8, satır başına 142 karakter |
| `Sinif_Listesi.xlsx` | `OGRENCINO, ADSOYAD, SINAVNOTU` (17 öğrenci) |

Bu düzen sistemde **Yönerge Örnek Formu (25 soru)** şablonu olarak hazır gelir:

| Alan | Konum (1'den başlar) |
|---|---|
| Öğrenci numarası | 1–9 |
| Sınav türü | 19 |
| Kitapçık türü | 21 |
| Ad soyad | 22–42 |
| Cevaplar | 43–67 |

Bilerek eklenmiş durumlar: numarada okunamayan hane (`2133110 2` → 213311042 Ahmet Mehmet), tek hanesi yanlış kodlanan
numara (`223301027` → 203301027 İsmail Hayta), listede olup sınava girmeyen 2 öğrenci (Ali Veli, Ayşe Fatma).
Standart şablonla yüklenirse "seçilen optik şablonun düzenine uymuyor" hatası verir; Yönerge Örnek Formu seçilince sorunsuz okunur.

## Doğrulama dosyaları (`_dogrulama/`)

Sistemin hesaplaması gereken doğru sonuçlar; testlerde ve elle kontrolde kullanılır.

| Dosya | İçerik |
|---|---|
| `vize_beklenen_sonuclar.csv` | Her öğrencinin kitapçığı, doğru / yanlış / boş sayısı, ham puanı ve senaryosu |
| `vize_cevap_anahtari.txt` | A ve B kitapçığı cevap anahtarları + B → A soru eşleştirmesi |
| `final_beklenen_sonuclar.csv` | Açık uçlu finalin soru puanları ve toplamı |
| `butunleme_beklenen_sonuclar.csv`, `butunleme_cevap_anahtari.txt` | Bütünleme için aynısı |
| `karma_beklenen_sonuclar.csv` | Karma sınav: test puanı (doğru × 3), S26, S27, klasik puan, toplam ve senaryo |

**Özet istatistikler:** Vize 115 giren, ortalama 54,1 · Final 116 giren, ortalama 62,7 ·
Bütünleme hakkı 61 öğrenci, giren 50.
