# Kabul Kriterleri

Yönerge, 8. bölüm: *Teslimde aşağıdakiler gösterilmelidir (testlerde mümkün olduğunca gerçek öğrenci verisi yerine sentetik örnek
veri kullanılır).* Her kriter otomatik testlerle doğrulanır ve arayüzde gösterilebilir. Testler `Kabul` etiketiyle işaretlidir:

```bash
cd backend
dotnet test Sds.Tests --filter Kabul=K4        # tek kriter
dotnet test Sds.Tests --filter "Kabul=K1|Kabul=K2|Kabul=K3|Kabul=K4|Kabul=K5|Kabul=K6|Kabul=K7|Kabul=K8|Kabul=K9"
```

Testler bellek içi veritabanında, sentetik öğrencilerle (ör. `999030201`, "SENTETİK ÖĞRENCİ 1") ve `ornek-veriler/` klasöründeki
uydurma optik ve sınıf listesi dosyalarıyla çalışır; gerçek öğrenci verisi kullanılmaz.

| # | Kriter | Nasıl sağlanıyor | Testler |
|---|---|---|---|
| K1 | Öğretim elemanı başkasının dersine, bölüm başkanı başka bölümlere erişemez. | Her uç nokta yetkiyi sunucuda denetler: eğitmen yalnızca `DersEgitmenleri`'nde olduğu derse, bölüm başkanı bölümüne, dekanlık fakültesine erişir. Yetkisiz istek 404/403 alır; birim rolleri salt okunurdur. | `DersTestleri.OgretimUyesi_YalnizcaKendiDersleriniGorur`, `BaskasininDersDetayi_404`, `RolTestleri` (3 test), `BirimRaporTestleri`, `DekanlikYonetimiTestleri` (4 test: dekanlık yalnızca kendi fakültesinin bölüm, hesap, işlem ve hata kayıtlarını yönetir), `YonetimTestleri.YetkisizOgretimUyesi_YonetimeErisemez` |
| K2 | Yardımcı öğretim elemanı atanabilir ve yetkisi kaldırılabilir. | Sorumlu öğretim elemanı derse yardımcı ekler/çıkarır; bölüm başkanı kendi bölümünün derslerinin ekibini (sorumlu + yardımcılar) belirler; yardımcı sınav girişini yapar, silme ve yardımcı yönetimi sorumluda kalır; çıkarılan yardımcı dersi göremez. Atamalar işlem kaydına yazılır. | `YardimciTestleri.Yardimci_SinavGirer_SilmeVeDegerlendirmeSorumluya`, `Yonetici_SorumluyuSecer_DigerleriYardimciOlur`, `EkipAtamaTestleri.BolumBaskani_KendiBolumununDersineEgitmenAtar_DigerleriAtayamaz` |
| K3 | Bologna değişiklikleri eski kayıtları bozmaz. | Öğrenme çıktıları her dönemin ders kaydına aittir; bu yılın Bologna güncellemesi geçen yılın çıktılarını ve analizlerini değiştirmez. Sınav sorusuna bağlı çıktı silinemez (açıklaması değiştirilebilir). Değişen tanım karşılaştırmada "tanım farklı" diye belirtilir. | `KabulTestleri.K3_BolognaDegisikligi_EskiDonemKayitlariniVeAnalizleriniBozmaz`, `BolognaAktarimTestleri` (2 test: toplu aktarım ve ders Excel karşılaştırması), `BolognaTestleri` (2 test), `ArsivKarsilastirmaTestleri` |
| K4 | Farklı kitapçıklar doğru puanlanır; boş, çift işaretli ve hatalı numaralı optik kayıtlar yönetilebilir. | Her kitapçık kendi anahtarıyla puanlanır ve soru eşleştirmesiyle A sırasına çevrilir; boş ve çift işaret ayrı sayılır; geçersiz kitapçık uyarılır. Hatalı numara birebir eşleşmezse tek hane farkı öneri olarak öğretim elemanı onayına sunulur. | `DegerlendirmeTestleri` (6 test), `DosyaOkumaTestleri.Optik_TekTukGecersizKitapcikBosSayilirVeUyarilir` |
| K5 | Yapay zekânın yanlış ayrıştırdığı cevap anahtarı düzeltilebilir. | Yapay zekânın çıkardığı anahtar yalnızca öneridir; öğretim elemanı forma aktarıp istediği cevabı değiştirir ve kaydeder. Geçersiz cevap uydurulmaz, boş bırakılır. Kayıtta kaç sorunun düzeltildiği ve çağrı numarası izlenir. | `SoruDosyasiTestleri.Ayristirma_OneriUretir_AnahtarOnaylanincaKesinlesir_MetinlerVeIzKaydedilir`, `Dogrulama_GecersizCevabiUydurmazBosaltir_EksikVeTekrarlariBildirir` |
| K6 | Bir soru birden fazla öğrenme çıktısıyla ilişkilendirilebilir. | Soru en çok 3 çıktıyla ilişkilendirilir: bir birincil, diğerleri ikincil, puan payları toplamı %100. Çıktı başarısı paylarla ağırlıklandırılır; çift sayım olmaz. | `CiktiOneriTestleri.IliskiKurallari_BirincilVePayToplamiDenetlenir`, `Oneri_KabulDuzenleSil_PuanPaylariylaCiftSayimOlmaz` |
| K7 | Not düzeltmeleri istatistiklere doğru yansır; arşivdeki dönemler yeni ayarlardan etkilenmez. | İstatistikler saklanmaz, her istekte güncel puanlardan hesaplanır; düzeltme gerekçesiyle değiştirilemez geçmişe yazılır. Kural sürümleri yürürlük döneminden itibaren uygulanır, geriye dönük sürüm oluşturulamaz; arşivdeki dönem salt okunurdur. | `KabulTestleri.K7_NotDuzeltmesiIstatistigeYansir_ArsivYeniAyarlardanEtkilenmez`, `NotDegisiklikTestleri`, `SonradanDegisiklikTestleri` (eşleştirme ve cevap anahtarı sonradan değişince gerekçe ve öğrenci bazında geçmiş), `KuralSurumTestleri`, `ArsivKarsilastirmaTestleri` |
| K8 | Yapay zekâ önerileri gerçek sayısal analizlerle tutarlıdır. | Her öneri dayandığı sayıları (başarı, şık oranı, ÖÇ başarısı) yapılandırılmış olarak verir; sunucu bu sayıları analizle karşılaştırır (±1 puan / ±0,02). Tutmayan "Tutarsız", dayanaksız "Gerekçesiz" olarak işaretlenir ve kabul edilmeden rapora girmez. | `IyilestirmeTestleri.Oneriler_AnalizeDayanir_TutarlilikDenetlenir_KararlarKaydedilir` |
| K9 | İndirilen raporlardaki değerler ekrandakilerle aynıdır. | Raporlar ekranın kullandığı analiz servislerinden biçimden bağımsız tek bir modelle üretilir; PDF, Word ve Excel bu modeli çizer. Testler ekran JSON'undaki değerleri indirilen dosyalarda arar. | `RaporTestleri.Raporlar_UcBicimde_OrtakUstBilgiyle_EkrandakiDegerlerle`, `BirimRaporTestleri`, `KimlikGizlemeTestleri` |

## Arayüzde gösterim

Demo hesapları README'de. Önerilen akış:

1. **K1:** Mehmet Kaya ile girip adres çubuğuna Elif'in dersinin adresini (`/dersler/1`) yazın → "Ders bulunamadı". Ahmet Arslan
   (bölüm başkanı) Bölüm Panosu'nda yalnızca kendi bölümünü görür; dersi açtığında düzenleme düğmeleri yoktur.
2. **K2:** Elif ile ders sayfası → "Yardımcıları düzenle" → Mehmet'i ekleyin; Mehmet'in panosunda ders "Yardımcı öğretim elemanısınız"
   rozetiyle görünür. Yardımcıyı çıkarınca ders kaybolur. Yönetim → İşlem Kayıtları'nda iki atama da görünür.
3. **K3:** Ders sayfası → Bologna Bilgileri → bir çıktının açıklamasını değiştirin. Önceki dönemin dersinde eski açıklama durur;
   ders sayfasındaki "Önceki Dönemlerle Karşılaştırma" kartında "tanım farklı" etiketi çıkar.
4. **K4:** Sınav girişi → optik dosya yükle (örnek: `ornek-veriler/`): okunuş önizlemesinde boş/çift işaret ve geçersiz kitapçık
   uyarıları; Veri Eşleştirme adımında numarası tek hane hatalı öğrenci "öneri" olarak onaya gelir; Adım 5'te B kitapçığı eşleştirmesi.
5. **K5:** Sınav girişi → Soru Dosyası kartından Word dosyası (`ornek-veriler/Vize_Sorulari_3304701.docx`) → "Yapay zekâ ile ayrıştır"
   → anahtarı aktar → bir cevabı değiştir → kaydet.
6. **K6:** Adım 5 → Öğrenme Çıktıları matrisi: bir soruyu iki çıktıya B/İ olarak bağlayın, payları 60/40 yapın; analizde iki çıktıda da görünür.
7. **K7:** Not Düzenleme → bir öğrencinin puanını gerekçeyle değiştirin → analiz ekranında ortalama/medyan anında değişir, not geçmişinde
   eski/yeni değer görünür. Yönetim → Kurum ve Dönemler → eski bir dönemi kapatıp arşivleyin; o dönemin dersinde değişiklik reddedilir.
8. **K8:** Sınav analizi → İyileştirme Önerileri → "Öneri Üret": her önerinin altında dayanak sayıları; tutmayanlar "Tutarsız" etiketiyle gelir.
9. **K9:** Sınav analizi → "Sınav Raporu ▾" → PDF / Word / Excel: üst bilgi ve ortalama, başarı, ÖÇ değerleri ekrandakiyle aynıdır.

## Notlar

- Öğrenme çıktısı başarısı soru puanlarından hesaplanır. Toplam puana yapılan elle düzeltme bir soruya dağıtılamadığı için ÖÇ başarısını
  değiştirmez; not düzenleme ekranındaki "Soru puanları" ile yapılan soru bazında düzeltme ise ÖÇ'ye yansır (paket 33).
- Yapay zekâ anahtarı tanımlanmadığında "Deneme" sağlayıcısı kural tabanlı, açıkça "yapay zekâ değil" etiketli sonuç üretir; kabul
  testleri bu sağlayıcıyla çalışır, ağa çıkmaz.

## Geliştirme aşamaları (yönerge 7. bölüm)

Yedi aşamanın hepsi tamamlanmıştır ("öncelikler geliştirme sırasını gösterir; teslim kapsamını azaltmaz"). Aşamaların birlikte,
uçtan uca çalıştığını tek bir senaryo testi gösterir: aynı ders yedi aşamadan sırayla geçer ve her adımın sonucu bir sonrakine
girdi olur (gerçek örnek dosyalarla).

```bash
cd backend
dotnet test Sds.Tests --filter Kabul=UctanUca
```

| Aşama | Öncelik | Geliştirilen bileşen | Sistemde | Testler |
|---|---|---|---|---|
| 1 | Kritik | Roller, yardımcı yetkisi, dönem/bölüm yönetimi | Sistem yöneticisi, Dekanlık Yönetimi (fakülte kapsamlı), bölüm başkanı (hesap ve ekip yönetimi), sorumlu/yardımcı öğretim elemanı; fakülte/bölüm tanımları; dönem Açık/Kapalı/Arşiv | `RolTestleri`, `YardimciTestleri`, `EkipAtamaTestleri`, `HesapYonetimiTestleri`, `DekanlikYonetimiTestleri`, `KurumTestleri` |
| 2 | Kritik | Bologna aktarımı, ders/öğretim elemanı eşleştirme | Ders Bologna bilgileri ve öğrenme çıktıları (dönem bazlı, sürümlü), Excel ile toplu aktarım (eski–yeni karşılaştırmalı), program çıktıları ve katkı matrisi; ders ekibi ataması | `BolognaTestleri`, `BolognaAktarimTestleri`, `KabulTestleri.K3…` |
| 3 | Kritik | Optik ve öğrenci verileri, sınav ve puanlama | Sürümlü optik şablonlar (ortak/fakülte), sınıf listesi, kitapçıklar, boş/çift işaret, şüpheli eşleşme onayı; çoktan seçmeli, açık uçlu, karma ve bileşen (kısa sınav, ödev, proje…) sınavları; iptal soru, bonus, proje; gerekçeli not geçmişi | `SinavGirisiTestleri`, `OptikSablonTestleri`, `AcikUcluTestleri`, `KarmaSinavTestleri`, `BilesenSinaviTestleri`, `NotDegisiklikTestleri`, `SonradanDegisiklikTestleri` |
| 4 | Kritik | Soru yükleme, yapay zekâ ile cevap ayrıştırma, çıktı eşleştirme | Soru dosyası (PDF/Word; görsel ve denklem yer tutucuları), yapay zekâ anahtar önerisi (onaylanmadan kesinleşmez, sürümlü), soru–çıktı önerisi (birincil/ikincil, pay, gerekçe; soru dosyasından da) | `SoruDosyasiTestleri`, `CiktiOneriTestleri`, `SurumTestleri`, `YapayZekaTestleri` |
| 5 | Kritik | Öğrenci, soru, çıktı ve dönem analizleri | Sınıf geneli (katılım dahil), madde güçlük/ayırt edicilik, çıktı başarısı ve hesap dökümü, öğrenci performansı ve örnek kâğıtlar, kimlik gizleme, değerlendirme planına göre dönem sonu | `MaddeAnaliziTestleri`, `CiktiHesabiTestleri`, `KimlikGizlemeTestleri`, `DonemTestleri`, `DegerlendirmeTestleri` |
| 6 | Kritik | Yapay zekâ destekli değerlendirme ve iyileştirme raporları | Analiz sayılarıyla gerekçelendirilen öneriler (kabul/düzenle/ret/kendi önerisi), ekip tarafından yazılan değerlendirme metni, MÜDEK önlemleri ve sonraki dönem etkisi; ad maskeleme ve "yanılabilir" uyarısı | `IyilestirmeTestleri`, `SurekliIyilestirmeTestleri`, `YapayZekaTestleri` |
| 7 | Yüksek | Karşılaştırma, arşiv, entegrasyon ve ek raporlar | Önceki dönemlerle karşılaştırma, arşiv (salt okunur), PDF/Word/Excel raporlar (sınav, öğrenci, çıktı, dönem, iyileştirme, bölüm/fakülte, karşılaştırma), soru bankası, yedekleme/KVKK, hata kayıtları; entegrasyon: OBIS sınıf listesi, Bologna Excel aktarımı, kurumsal kimlik (LDAP, ayarla açılır) | `ArsivKarsilastirmaTestleri`, `RaporTestleri`, `BirimRaporTestleri`, `SoruBankasiTestleri`, `VeriKurtarmaTestleri`, `KurumsalKimlikTestleri` |
| Tümü | | Yedi aşama tek akışta | — | `UctanUcaTestleri.YediAsama_TekDersBastanSonaIslenir` |
