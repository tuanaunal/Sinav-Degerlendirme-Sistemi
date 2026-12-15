# Yol Haritası

Her aşama bir öncekinin üzerine eklenir. Aşama tamamlanınca commit atılır ve `asama-XX` etiketi konur.

| # | Aşama | Durum |
|---|---|---|
| 0 | Proje iskeleti ve Selçuk kurumsal teması | ✅ |
| 1 | Veritabanı tasarımı (EF Core, PostgreSQL, başlangıç verisi) — [şema](VERITABANI.md) | ✅ |
| 2 | Giriş ve kimlik doğrulama (JWT, roller, ilk girişte şifre değişikliği) | ✅ |
| 3 | Yönetim paneli (şifre sıfırlama, kullanıcı işlemleri, notlandırma yönetmeliği, optik form ayarları) | ✅ |
| 4 | Ders panosu ve ders detayı | ✅ |
| 5 | Gerçekçi örnek veri dosyaları (120 öğrenci) — [ayrıntılar](../ornek-veriler/README.md) | ✅ |
| 6 | Dosya okuma motoru (optik `.txt`, OBİS `.xlsx`) | ✅ |
| 7 | Çoktan seçmeli sihirbaz: dosya yükleme, cevap anahtarı | ✅ |
| 8 | Çoktan seçmeli sihirbaz: veri eşleştirme, not düzenleme | ✅ |
| 9 | Çoktan seçmeli sihirbaz: kitapçık soru eşleştirme, öğrenme çıktıları | ✅ |
| 10 | Açık uçlu sınav akışı, Excel'e aktar, sınavı sil, düzenleme modu | ✅ |
| 11 | Sınav Başarı Analiz Raporu | ✅ |
| 12 | Resmî Excel formu (Analiz, Liste, İÖK Kâğıt) | ✅ |
| 13 | Dönem değerlendirme ve harf notları | ✅ |
| 14 | Dağıtım: Docker, Nginx, GitHub Actions | ✅ |

## İkinci tur: Sınav Başarısı Analiz ve Değerlendirme Sistemi Yönergesi (30 paket)

Vize sunumundan sonra yönergeye göre 30 iş paketi; her paket ayrı commit. Kabul kriterlerinin eşleştirmesi: [KABUL_KRITERLERI.md](KABUL_KRITERLERI.md).

| Paket | İçerik | Commit |
|---|---|---|
| 1–4 | Şüpheli eşleşmelerde onay, hatalı optik düzen tespiti, soru iptali, tahmin edilebilir şifrenin kaldırılması | `1bcded7`…`5831d67` |
| 5–6 | Adlandırılmış optik şablonlar, okunuş önizlemesi | `7afafb9`, `ce676f5` |
| 7–10 | Fakülte/bölüm/dönem, bölüm başkanı ve dekanlık, sorumlu ve yardımcı, değiştirilemez işlem kaydı | `721d548`…`aa5a8f8` |
| 11–13 | Bologna ve ÖÇ–PÇ katkı matrisi, program çıktısı başarısı, değerlendirme planı ve bileşen notları | `ef665a6`…`4707ff7` |
| 14–16 | Karma sınav, not değişikliği gerekçesi, kural sürümleme | `5e30fe6`…`7043271` |
| 17–19 | Yapay zekâ altyapısı, soru dosyasından anahtar önerisi, soru–ÖÇ eşleştirme | `00115db`…`689022c` |
| 20–23 | Madde analizi, ÖÇ analizi, kimlik gizleme ve örnek kâğıtlar, iyileştirme önerileri | `32d0058`…`b937762` |
| 24–26 | MÜDEK sürekli iyileştirme, PDF/Word/Excel raporlar, bölüm/fakülte raporu | `d39a053`…`1017403` |
| 27–29 | Arşiv ve karşılaştırma, soru bankası, yedekleme/çöp kutusu/KVKK | `c556b16`…`7913c5a` |
| 30 | Kabul testleri ve belgeler | `6aded1e` |

## Üçüncü tur: Proje incelemesi ve son kontroller (paket 31–99)

Proje incelemesinde bildirilen eksiklikler ve "Proje Son Kontroller ve Teslim Gereksinimleri" yazısı doğrultusunda yapılan paketler.
Her eksiklik için yapılan düzeltme: [teslim/DUZELTMELER.md](teslim/DUZELTMELER.md).

| Paket | İçerik | Commit |
|---|---|---|
| 31–37 | Bölüm başkanının ders ataması, Bologna'dan Dersleri Getir, açık uçlu notlarda gerekçe, hesap yönetimi, dekanlık rolü ve hata kayıtları, bileşen sınavları | `18c4c93`…`5e5d060` |
| 38–46 | Öğrenci bazında not geçmişi, soru dosyası 1. adımda, soru–çıktı önerisi, yapay zekâda ad maskeleme, katılım oranı, ilk yöneticinin rastgele şifresi, sürüm geçmişleri, bölüme özel kurallar, LDAP hazırlığı | `dc69e51`…`6cbb3e7` |
| 47–54 | Uçtan uca senaryo testi, kabul kriterleri, karma örnekleri, Gemini dayanıklılığı, yapay zekâ ile değerlendirme metni ve dönem yorumu | `d7e3441`…`8059a1b` |
| 55–62 | Gerçek fakülte verisi aracı, canlı Bologna bağlantısı, arayüz düzeltmeleri, sayfa rehberleri ve Sistem Rehberi, masaüstü kısayolu, canlı deneme dosyaları | `029a043`…`280bf04` |
| 63–70 | Raporların bölüm başkanlığına gönderilmesi, gruplu değerlendirme planı ve bonus, seçilebilir örnek kâğıt sayısı, kitapçıklar arası şık eşlemesi, hiyerarşik işlem geçmişi, Bologna'dan ekip önerisi, canlı yayın, teslim belgeleri | `187af17`…`a595bb3` |
| 71–80 | Son kontrol: merdiven yetkisi, dekanlık ekranının ikiye ayrılması, API anahtarı yönetim ekranı, resmî rapor düzeni, her bölümün PDF/Word/Excel çıktısı, yapay zekâ ile kitapçık eşleştirme, göndermeden önce önizleme ve onay, yardımcı yetkileri | `b0da707`…`7b3c844` |
| 81–90 | Genel denetim, belge önizleme, arşiv koruması, hazır Bologna listesi, yedek içerik raporu, notlandırma kuralları ve optik formların bölüm başkanına taşınması, dekanlık menüsü | `6fb543a`…`0ee52dc` |
| 91–99 | Düzenlenebilir harf tablosu, onay bekleyen raporlar listesi, bölüm panosu menüsü, Bologna bilgisi kilidi, Çöp Kutusu'nun yeri, kitapçık başına soru dosyası, yapay zekâ uyarıları, Sürekli İyileştirme Raporu | `2aab223`…`5f2882b` |

## Notlandırma esasları (Selçuk Üniversitesi)

Kaynak: Ön Lisans ve Lisans Eğitim-Öğretim ve Sınav Yönetmeliği (R.G. 07.05.2023/32183), Madde 13 ve Ölçme ve Değerlendirme Esasları Yönergesi.
Sistemdeki varsayılan tablo budur; bölüm başkanı bölümü için düzenleyebilir.

| Puan | Harf | Katsayı | Durum |
|---|---|---|---|
| 88–100 | AA | 4,00 | Başarılı |
| 80–87 | BA | 3,50 | Başarılı |
| 73–79 | BB | 3,00 | Başarılı |
| 66–72 | CB | 2,50 | Başarılı |
| 60–65 | CC | 2,00 | Başarılı |
| 50–59 | DC | 1,50 | Şartlı geçer |
| 0–49 | FF | 0,00 | Başarısız |

- Yarıyıl içi %40, final veya bütünleme %60. Bütünleme finalin yerine geçer.
- Final veya bütünlemeden 100 üzerinden en az 30 alınmalıdır; altında kalan FF alır.
- Test sınavlarında en az 25 soru sorulur.
