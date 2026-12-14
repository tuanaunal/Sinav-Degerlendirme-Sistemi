# Kabul Kriterleri

Yönerge, 8. bölüm: *Teslimde aşağıdakiler gösterilmelidir (testlerde mümkün olduğunca gerçek öğrenci verisi yerine sentetik örnek
veri kullanılır).* Her kriter otomatik testlerle doğrulanır ve arayüzde gösterilebilir. Testler `Kabul` etiketiyle işaretlidir:

```bash
cd backend
dotnet test Sds.Tests --filter Kabul=K4        # tek kriter
dotnet test Sds.Tests --filter "Kabul=K1|Kabul=K2|Kabul=K3|Kabul=K4|Kabul=K5|Kabul=K6|Kabul=K7|Kabul=K8|Kabul=K9"
dotnet test Sds.Tests --filter Kabul=UctanUca   # yedi aşama tek akışta
```

Testler bellek içi veritabanında, sentetik öğrencilerle (ör. `999030201`, "SENTETİK ÖĞRENCİ 1") ve `ornek-veriler/` klasöründeki
uydurma optik ve sınıf listesi dosyalarıyla çalışır; gerçek öğrenci verisi kullanılmaz.

| # | Kriter | Nasıl sağlanıyor | Testler |
|---|---|---|---|
| K1 | Öğretim elemanı başkasının dersine, bölüm başkanı başka bölümlere erişemez. | Her uç nokta yetkiyi sunucuda denetler: eğitmen yalnızca `DersEgitmenleri`'nde olduğu derse, bölüm başkanı bölümüne, dekanlık fakültesine erişir. Hesap yönetimi, işlem/hata kayıtları, fakülteye özel kural ve şablonlar da aynı kapsamla sınırlıdır. Yetkisiz istek 404/403 alır; birim rolleri ders verilerinde salt okunurdur. | `BirimRaporTestleri.BolumRaporu_TamamlanmaTakibi_FakulteRaporu_Indirme`, `DekanlikYonetimiTestleri.BeklenmeyenHata_KoduylaKaydedilir_KullaniciyaTeknikAyrintiGosterilmez`, `DekanlikYonetimiTestleri.Dekanlik_BaskanligiBolumunOgretimElemaninaDevreder_EskiBaskaninYetkisiHemenBiter`, `DekanlikYonetimiTestleri.Dekanlik_KendiFakultesindeBolumVeDonemYonetir_FakulteVeTeknikIslerBilgiIslemde`, `DekanlikYonetimiTestleri.Dekanlik_YalnizcaBolumBaskanlariniYonetir_OgretimElemaninaVeBaskaFakulteyeDokunamaz`, `DekanlikYonetimiTestleri.IslemKayitlari_DekanlikFakultesini_BilgiIslemYalnizcaSistemKayitlariniGorur`, `DersTestleri.BaskasininDersDetayi_404`, `DersTestleri.OgretimUyesi_YalnizcaKendiDersleriniGorur`, `EkipAtamaTestleri.BolumBaskani_KendiBolumununDersineEgitmenAtar_DigerleriAtayamaz`, `BolumKapsamiTestleri.KuralVeSablon_BolumBaskaniKendiBolumundeYonetir_DigerBolumVeDekanlikEtkilenmez`, `HesapYonetimiTestleri.BolumBaskani_KendiBolumununHesaplariniVeSifreleriniYonetir_BaskaBolumeDokunamaz`, `RaporGonderimiTestleri.SinavRaporu_GonderilmedenBaskanGormez_GonderGeriCekRevizyonOnay_IcerikKilitlenir`, `RolTestleri.BilgiIslem_FakulteninIcIsleyisineKarisamaz`, `RolTestleri.BilgiIslem_YalnizcaDekanlikHesaplariniYonetir`, `RolTestleri.BirimPanosu_KapsamaGoreDersleriListeler`, `RolTestleri.BolumBaskani_BolumundekiDersleriGorur_AmaNotGiremez`, `RolTestleri.Dekanlik_FakultesindekiDersleriGorur_DersAcamazNotGiremez`, `YonetimTestleri.YetkisizOgretimUyesi_YonetimeErisemez` |
| K2 | Yardımcı öğretim elemanı atanabilir ve yetkisi kaldırılabilir. | Sorumlu öğretim elemanı derse yardımcı ekler/çıkarır; bölüm başkanı kendi bölümünün derslerinin ekibini (sorumlu + yardımcılar) belirler. Yardımcı sorumluyla aynı sınav ve değerlendirme işlemlerini yapar (sınav girişi, değerlendirme planı, sınavı silme ve geri alma, değerlendirme metni, rapor gönderme); dersi silme, kalıcı silme ve yardımcı yönetimi sorumluda kalır; çıkarılan yardımcı dersi göremez. Atamalar işlem kaydına yazılır. | `EkipAtamaTestleri.BolumBaskani_KendiBolumununDersineEgitmenAtar_DigerleriAtayamaz`, `YardimciTestleri.BolumBaskani_SorumluyuSecer_DigerleriYardimciOlur`, `YardimciTestleri.Yardimci_SinavVePlanIslemleriniYapar_DersSilmeVeEkipSorumluya` |
| K3 | Bologna değişiklikleri eski kayıtları bozmaz. | Öğrenme çıktıları her dönemin ders kaydına aittir; bu yılın Bologna güncellemesi geçen yılın çıktılarını ve analizlerini değiştirmez. Sınav sorusuna bağlı çıktı silinemez (açıklaması değiştirilebilir). Değişen tanım karşılaştırmada "tanım farklı" diye belirtilir. | `ArsivKarsilastirmaTestleri.DonemArsivlenir_SaltOkunur_OncekiDonemlerleKarsilastirilir`, `BolognaAktarimTestleri.BolognadanDersleriGetir_KarsilastirirOnaylaUygular_EskiKayitlarDegismez`, `BolognaAktarimTestleri.DersBolognaExcel_YariyilKrediOkunur_DegisiklikleriGosterir`, `BolognaCanliTestleri.BolognadanCanliGetir_ProgramAdresiKaydedilir_OnizlenirOnaylaAktarilir`, `BolognaTestleri.KatkiMatrisi_KaydedilirGuncellenirVeDogrulanir`, `BolognaTestleri.ProgramCiktilari_YalnizcaBolumBaskaniDuzenler_SilinenCiktininKatkilariGider`, `KabulTestleri.K3_BolognaDegisikligi_EskiDonemKayitlariniVeAnalizleriniBozmaz` |
| K4 | Farklı kitapçıklar doğru puanlanır; boş, çift işaretli ve hatalı numaralı optik kayıtlar yönetilebilir. | Her kitapçık kendi anahtarıyla puanlanır ve soru eşleştirmesiyle A sırasına çevrilir; boş ve çift işaret ayrı sayılır; geçersiz kitapçık uyarılır. Hatalı numara birebir eşleşmezse tek hane farkı öneri olarak öğretim elemanı onayına sunulur. | `DegerlendirmeTestleri.Adim5_KitapcikEslestirmeVeOgrenmeCiktilari_SinaviTamamlar`, `DegerlendirmeTestleri.Eslestirici_BelirsizTekHaneFarkiniEslestirmez`, `DegerlendirmeTestleri.Eslestirici_OkunamayanVeYanlisKodlananHaneyiOnerir`, `DegerlendirmeTestleri.Eslestirici_YalnizcaBirebirNumarayiEslestirirTekHaneFarkiniOnerir`, `DegerlendirmeTestleri.PuanHesaplayici_BosCokluIptalVeKitapcikEslestirmesi`, `DegerlendirmeTestleri.TamAkis_VizePuanlariBeklenenSonuclarlaBirebirAyni`, `DosyaOkumaTestleri.Optik_TekTukGecersizKitapcikBosSayilirVeUyarilir`, `KitapcikEslestirmeTestleri.KitapcikDosyalariylaOneri_AnahtarlaBirlikteOnaylanir` |
| K5 | Yapay zekânın yanlış ayrıştırdığı cevap anahtarı düzeltilebilir. | Yapay zekânın çıkardığı anahtar yalnızca öneridir; öğretim elemanı forma aktarıp istediği cevabı değiştirir ve kaydeder. Geçersiz cevap uydurulmaz, boş bırakılır; Word'deki görselli sorular kontrol için işaretlenir. Kayıtta kaç sorunun düzeltildiği ve çağrı numarası izlenir; her kayıt anahtar sürümü olarak (değişen sorularla) saklanır. | `SoruDosyasiTestleri.Ayristirma_OneriUretir_AnahtarOnaylanincaKesinlesir_MetinlerVeIzKaydedilir`, `SoruDosyasiTestleri.Dogrulama_GecersizCevabiUydurmazBosaltir_EksikVeTekrarlariBildirir`, `SurumTestleri.CevapAnahtari_HerDegisiklikteSurumlenir_OptikSablonSurumuSinavaYazilir` |
| K6 | Bir soru birden fazla öğrenme çıktısıyla ilişkilendirilebilir. | Soru en çok 3 çıktıyla ilişkilendirilir: bir birincil, diğerleri ikincil, puan payları toplamı %100. Çıktı başarısı paylarla ağırlıklandırılır; çift sayım olmaz. | `CiktiOneriTestleri.AcikUcluSinav_SoruMetniYoksaSoruDosyasindanOnerilir_PdfOnaysizGonderilmez`, `CiktiOneriTestleri.IliskiKurallari_BirincilVePayToplamiDenetlenir`, `CiktiOneriTestleri.Oneri_KabulDuzenleSil_PuanPaylariylaCiftSayimOlmaz` |
| K7 | Not düzeltmeleri istatistiklere doğru yansır; arşivdeki dönemler yeni ayarlardan etkilenmez. | İstatistikler saklanmaz, her istekte güncel puanlardan hesaplanır; elle düzeltme, soru puanı, cevap anahtarı ve eşleştirme değişiklikleri gerekçesiyle öğrenci bazında değiştirilemez geçmişe yazılır. Kural sürümleri yürürlük döneminden itibaren uygulanır, geriye dönük sürüm oluşturulamaz; optik şablon değişikliği yeni sürüm olur, sınav okunduğu sürümü korur; arşivdeki dönem salt okunurdur. | `ArsivKarsilastirmaTestleri.DonemArsivlenir_SaltOkunur_OncekiDonemlerleKarsilastirilir`, `KabulTestleri.K7_NotDuzeltmesiIstatistigeYansir_ArsivYeniAyarlardanEtkilenmez`, `KuralSurumTestleri.YeniSurum_YalnizcaYururlukDonemindenItibarenUygulanir_GecmisDonemlerEskiKurallaKalir`, `NotDegisiklikTestleri.SinavNotuDegisiklikleri_GerekceIster_EskiYeniDegerKullaniciVeGerekceyiSaklar`, `SonradanDegisiklikTestleri.EslestirmeSonradanDegisirse_DegisenOgrencilerGerekceyleGecmiseYazilir` |
| K8 | Yapay zekâ önerileri gerçek sayısal analizlerle tutarlıdır. | Her öneri dayandığı sayıları (başarı, şık oranı, ÖÇ başarısı) yapılandırılmış olarak verir; sunucu bu sayıları analizle karşılaştırır (±1 puan / ±0,02). Tutmayan "Tutarsız", dayanaksız "Gerekçesiz" olarak işaretlenir ve kabul edilmeden rapora girmez. Yapay zekânın yazdığı sınav değerlendirme taslağında ve dönem yorumunda metindeki sayılar da (soru/çıktı yüzdeleri, ortalama, medyan, başarı oranı, önceki dönem) analizle karşılaştırılır. | `DegerlendirmeTaslagiTestleri.Taslak_SayilarAnalizleKarsilastirilir_KaydedilinceModelSaklanir`, `DonemYorumuTestleri.DonemYorumu_OncekiDonemleKarsilastirir_SayilarDenetlenir_OnlemeDonusur`, `IyilestirmeTestleri.Oneriler_AnalizeDayanir_TutarlilikDenetlenir_KararlarKaydedilir` |
| K9 | İndirilen raporlardaki değerler ekrandakilerle aynıdır. | Raporlar ekranın kullandığı analiz servislerinden biçimden bağımsız tek bir modelle üretilir; PDF, Word ve Excel bu modeli çizer. Testler ekran JSON'undaki değerleri sınav, öğrenci performans, ders öğrenme çıktısı, dönem, iyileştirme, karşılaştırma ve bölüm/fakülte raporlarında arar. | `BirimRaporTestleri.BolumRaporu_TamamlanmaTakibi_FakulteRaporu_Indirme`, `KimlikGizlemeTestleri.BirimRolleriKimlikGormez_EgitmenKimlikliRaporVeOgrenciRaporuIndirir_IndirmeKaydedilir`, `RaporTestleri.OgrenciCiktiIyilestirmeVeKarsilastirmaRaporlari_EkrandakiDegerlerle`, `RaporTestleri.Raporlar_UcBicimde_OrtakUstBilgiyle_EkrandakiDegerlerle` |

## Arayüzde gösterim

Demo hesapları README'de. Önerilen akış:

1. **K1:** Mehmet Kaya ile girip adres çubuğuna Elif'in dersinin adresini (`/dersler/1`) yazın → "Ders bulunamadı". Ahmet Arslan
   (bölüm başkanı) Bölüm Panosu'nda yalnızca kendi bölümünü görür; gönderilmeyen raporların sonucunu göremez; dersi açtığında düzenleme düğmeleri yoktur.
2. **K2:** Elif ile ders sayfası → "Yardımcıları düzenle" → Mehmet'i ekleyin (ya da Ahmet Arslan ile Bölüm Panosu → "Ekibi düzenle");
   Mehmet'in panosunda ders "Yardımcı öğretim elemanısınız" rozetiyle görünür ve sınav girişini yapabilir. Yardımcıyı çıkarınca ders
   kaybolur. Dekanlık hesabıyla Dekanlık İşlemleri → İşlem Kayıtları'nda iki atama da görünür.
3. **K3:** Ders sayfası → Bologna Bilgileri → bir çıktının açıklamasını değiştirin. Önceki dönemin dersinde eski açıklama durur;
   ders sayfasındaki "Önceki Dönemlerle Karşılaştırma" kartında "tanım farklı" etiketi çıkar.
4. **K4:** Sınav girişi → optik dosya yükle (örnek: `ornek-veriler/`): okunuş önizlemesinde boş/çift işaret ve geçersiz kitapçık
   uyarıları; Veri Eşleştirme adımında numarası tek hane hatalı öğrenci "öneri" olarak onaya gelir; Adım 2'de
   B kitapçığı eşleştirmesi (yapay zekâ önerisi veya elle; `Vize_Sorulari_3301751_B_Kitapcigi.docx`).
5. **K5:** Sınav girişi → 1. adımda veya Soru Dosyası kartından Word dosyası (`ornek-veriler/Vize_Sorulari_3301751.docx`) →
   "Yapay zekâ ile ayrıştır" → anahtarı aktar → bir cevabı değiştir → kaydet. Aynı adımdaki "Cevap anahtarı sürüm geçmişi"nde değişen
   soru (ör. "S1 (A): C → A") görünür.
6. **K6:** Adım 5 → Öğrenme Çıktıları matrisi: bir soruyu iki çıktıya B/İ olarak bağlayın, payları 60/40 yapın; analizde iki çıktıda da görünür.
7. **K7:** Not Düzenleme → bir öğrencinin puanını gerekçeyle değiştirin → analiz ekranında ortalama/medyan anında değişir, not geçmişinde
   eski/yeni değer görünür. Notlar hesaplandıktan sonra cevap anahtarında bir soruyu iptal edince "Notlar değişiyor" penceresi gerekçe
   ister. Dekanlık hesabıyla Bölümler ve Dönemler → eski bir dönemi kapatıp arşivleyin; o dönemin dersinde değişiklik reddedilir. Bölüm başkanı hesabıyla Bölüm Yönetimi →
   Notlandırma Kuralları'nda arşivdeki veya onaylanmış raporu olan bir dönemi etkileyecek yürürlük tarihi kabul edilmez; sonraki dönem için yeni
   sürüm oluşturmak arşivdeki sonuçları değiştirmez.
8. **K8:** Sınav analizi → İyileştirme Önerileri → "Öneri Üret": her önerinin altında dayanak sayıları; tutmayanlar "Tutarsız" etiketiyle gelir. Aynı ekranda "Yapay zekâ ile taslak oluştur" ve Dönem Analiz Raporu'nda "Yapay zekâ ile yorumla": kaç sayının denetlendiği ve uyuşmayanlar gösterilir.
9. **K9:** Sınav analizi → "Sınav Raporu ▾" → PDF / Word / Excel: üst bilgi ve ortalama, katılım, başarı, ÖÇ değerleri ekrandakiyle
   aynıdır. Aynı karşılaştırma öğrenci performans raporu (analizde öğrenci seçince), Dönem Değerlendirme → "Dönem Raporu" / "Çıktı
   Raporu", Sürekli İyileştirme → "İyileştirme Raporu", ders sayfasında "Karşılaştırma Raporu" ve Birim Panosu → "Rapor" için de yapılabilir.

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
| 1 | Kritik | Roller, yardımcı yetkisi, dönem/bölüm yönetimi | Basamaklı yönetim: bilgi işlem (fakülte, dekanlık hesabı), dekanlık (bölüm, dönem, bölüm başkanı), bölüm başkanı (öğretim elemanı, ekip), sorumlu/yardımcı öğretim elemanı; fakülte/bölüm tanımları; dönem Açık/Kapalı/Arşiv | `RolTestleri`, `YardimciTestleri`, `EkipAtamaTestleri`, `HesapYonetimiTestleri`, `DekanlikYonetimiTestleri`, `KurumTestleri` |
| 2 | Kritik | Bologna aktarımı, ders/öğretim elemanı eşleştirme | Ders Bologna bilgileri ve öğrenme çıktıları (dönem bazlı, sürümlü), Excel ile toplu aktarım (eski–yeni karşılaştırmalı), program çıktıları ve katkı matrisi; ders ekibi ataması | `BolognaTestleri`, `BolognaAktarimTestleri`, `KabulTestleri.K3…` |
| 3 | Kritik | Optik ve öğrenci verileri, sınav ve puanlama | Sürümlü optik şablonlar (ortak/bölüm), sınıf listesi, kitapçıklar, boş/çift işaret, şüpheli eşleşme onayı; çoktan seçmeli, açık uçlu, karma ve bileşen (kısa sınav, ödev, proje…) sınavları; iptal soru, bonus, proje; gerekçeli not geçmişi | `SinavGirisiTestleri`, `OptikSablonTestleri`, `AcikUcluTestleri`, `KarmaSinavTestleri`, `BilesenSinaviTestleri`, `NotDegisiklikTestleri`, `SonradanDegisiklikTestleri` |
| 4 | Kritik | Soru yükleme, yapay zekâ ile cevap ayrıştırma, çıktı eşleştirme | Soru dosyası (PDF/Word; görsel ve denklem yer tutucuları), yapay zekâ anahtar önerisi (onaylanmadan kesinleşmez, sürümlü), kitapçıklar arası soru ve şık eşleştirme önerisi, soru–çıktı önerisi (birincil/ikincil, pay, gerekçe; soru dosyasından da) | `SoruDosyasiTestleri`, `KitapcikEslestirmeTestleri`, `CiktiOneriTestleri`, `SurumTestleri`, `YapayZekaTestleri` |
| 5 | Kritik | Öğrenci, soru, çıktı ve dönem analizleri | Sınıf geneli (katılım dahil), madde güçlük/ayırt edicilik, çıktı başarısı ve hesap dökümü, öğrenci performansı ve örnek kâğıtlar, kimlik gizleme, değerlendirme planına göre dönem sonu | `MaddeAnaliziTestleri`, `CiktiHesabiTestleri`, `KimlikGizlemeTestleri`, `DonemTestleri`, `DegerlendirmeTestleri` |
| 6 | Kritik | Yapay zekâ destekli değerlendirme ve iyileştirme raporları | Analiz sayılarıyla gerekçelendirilen öneriler (kabul/düzenle/ret/kendi önerisi), ekip tarafından yazılan değerlendirme metni, MÜDEK önlemleri ve sonraki dönem etkisi; ad maskeleme ve "yanılabilir" uyarısı | `IyilestirmeTestleri`, `SurekliIyilestirmeTestleri`, `YapayZekaTestleri` |
| 7 | Yüksek | Karşılaştırma, arşiv, entegrasyon ve ek raporlar | Önceki dönemlerle karşılaştırma, arşiv (salt okunur), PDF/Word/Excel raporlar (sınav, öğrenci, çıktı, dönem, iyileştirme, bölüm/fakülte, karşılaştırma), soru bankası, yedekleme/KVKK, hata kayıtları; entegrasyon: OBIS sınıf listesi, Bologna Excel aktarımı, kurumsal kimlik (LDAP, ayarla açılır) | `ArsivKarsilastirmaTestleri`, `RaporTestleri`, `BirimRaporTestleri`, `SoruBankasiTestleri`, `VeriKurtarmaTestleri`, `KurumsalKimlikTestleri` |
| Tümü | | Yedi aşama tek akışta | — | `UctanUcaTestleri.YediAsama_TekDersBastanSonaIslenir` |
