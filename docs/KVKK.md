# KVKK ve Bilgi Güvenliği

Yönerge (madde 58): *KVKK ve kurum bilgi güvenliği kurallarına uyulur; yedekleme, veri kurtarma ve işlem geri alma mekanizmaları bulunur.*

## Kişisel veri envanteri

| Veri | İlgili kişi | Amaç | Erişim | Saklama |
|---|---|---|---|---|
| Öğrenci numarası, ad soyad | Öğrenci | Sonucun öğrenciyle eşleştirilmesi | Dersin öğretim elemanları; toplu raporlarda maskelenir | Arşivlenmiş dönemde saklama süresi dolunca anonimleştirilir |
| Optik cevaplar, soru puanları, notlar | Öğrenci | Ölçme-değerlendirme, ÖÇ/PÇ analizi, MÜDEK | Dersin öğretim elemanları; bölüm başkanı/dekanlık kimliksiz | Kimlik anonimleştirilse de istatistik için kimliksiz kalır |
| Not değişikliği geçmişi | Öğrenci, öğretim elemanı | Hesap verebilirlik | Dersin öğretim elemanları | Değiştirilemez; öğrenci kimliği anonimleştirmeyle maskelenir |
| Ad soyad, e-posta, personel no, şifre özeti | Personel | Kimlik doğrulama, yetkilendirme | Hesabı yöneten bir üst kademe | Hesap süresince; şifre yalnızca BCrypt özeti |
| İşlem kayıtları (kim, ne, ne zaman, IP) | Personel | Bilgi güvenliği ve denetim | Bilgi işlem (ders ve not kayıtları hariç), dekanlık ve bölüm başkanı kendi kapsamında | Değiştirilemez (yasal yükümlülük) |
| Yapay zekâya gönderilen veriler | Öğrenci, soru | Öneri üretimi | Kimliksizleştirilerek gönderilir | Çağrı kayıtları değiştirilemez |

## Teknik önlemler

- Ders ve bölüm bazında erişim kontrolü; öğretim elemanı başkasının dersini, bölüm başkanı başka bölümü göremez.
- Toplu raporlarda öğrenci kimliği gizlenir (numaranın ilk 3 ve son 2 hanesi, ad yerine takma ad).
- Soru bankasındaki soru metinleri yalnızca dersin öğretim elemanlarına açıktır.
- İşlem kayıtları, not değişikliği geçmişi ve yapay zekâ çağrı kayıtları hem uygulamada hem veritabanı tetikleyicisiyle değiştirilemez.
- Yapay zekâya gönderilen metinler kimliksizleştirilir; onaysız kişisel veri aktarılmaz.

## Hak talepleri (KVKK m.11)

- **Bilgi talebi:** Dekanlık İşlemleri → KVKK → öğrenci numarası → *Veri Dökümü* (Excel: öğrenci, sınav sonuçları, bileşen notları, not değişiklikleri).
- **Silme talebi:** *Anonimleştir* (öğrenci numarası yeniden yazılarak teyit, gerekçe zorunlu). Numara `ANON-0000123`, ad
  "Anonimleştirilmiş Öğrenci" olur; sonuç, optik kayıt ve not geçmişindeki kopyalar da değişir. Not geçmişi tetikleyicisi yalnızca bu
  değişikliğe izin verir. Puanlar istatistikler bozulmasın diye kalır, kişiyle ilişkisi kopar. Geri alınamaz.
- **Saklama süresi:** *Toplu Anonimleştir*, tüm kayıtları arşivlenmiş ve en son dönemi seçilen süreden (varsayılan 4 yıl) eski
  öğrencilere uygulanır. İşlem kayıtlarına öğrencinin açık kimliği değil maskeli numarası yazılır.
- İşlem kayıtlarındaki eski serbest metinler (ör. "öğrenci raporu indirildi" ayrıntısı) denetim kaydı olduğu için değiştirilmez.

## Yedekleme ve veri kurtarma

- **Yedek:** `pg_dump -Fc` ile tam yedek; elle, her gün otomatik (`Yedekleme:OtomatikSaat`, varsayılan 03:00; son 14 tanesi saklanır)
  veya dışarıdan yüklenen. Yedekler veritabanının dışında dosya olarak tutulur (`Yedekleme:Klasor`; Docker'da `sds-yedek` birimi).
- **İçerik raporu:** Her yedeğin tarihi, türü ve kayıt sayıları PDF, Word veya Excel olarak indirilir; öğrenci, ders ve not bilgisi yazılmaz.
- **Doğrulama:** Yedek geçici bir veritabanına açılır, tablo sayıları ve migration sürümü raporlanır, geçici veritabanı silinir.
- **Geri yükleme:** Teyit ("GERİ YÜKLE") ve gerekçe; önce yedek doğrulanır, sonra güvenlik yedeği alınır, ardından
  `pg_restore --clean --single-transaction` ile tek işlemde geri yüklenir (hata olursa değişiklik kalmaz). İşlem, geri yüklenen
  veritabanının işlem kaydına eklenir.
- **İşlem geri alma:** Silinen ders ve sınavlar 30 gün (`CopKutusu:SaklamaGun`) çöp kutusunda kalır ve geri alınabilir.

## Komut satırından kurtarma (uygulama açılamıyorsa)

```bash
pg_restore --clean --if-exists --no-owner --single-transaction -h <sunucu> -U <kullanıcı> -d sds sds_elle_20261207_005019.dump
```
