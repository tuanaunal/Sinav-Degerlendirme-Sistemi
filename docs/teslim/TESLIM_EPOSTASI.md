# Teslim e-postası taslağı

> Köşeli parantezli yerler gönderimden önce doldurulacak. Şifreler e-postaya yazılmaz: hesaplar ilk girişte şifre değiştirmeyi
> zorunlu kılar. Geçici şifreler ayrı ve güvenli bir kanaldan iletilir (ör. ayrı e-posta veya hocanın tercih ettiği yol).

---

**Konu:** Sınav Başarısı Analiz ve Değerlendirme Sistemi — Proje Teslimi ([Ad Soyad], [Öğrenci No])

Sayın Hocam,

"Proje Son Kontroller ve Teslim Gereksinimleri" yazınızdaki ortak hususlar ve proje incelemesinde bize iletilen eksiklikler
doğrultusunda düzeltmelerini tamamladığımız projemizin teslim bilgilerini aşağıda sunuyoruz.

**1. Proje bilgileri**
- Proje: Sınav Başarısı Analiz ve Değerlendirme Sistemi (SDS)
- Kapsam: Selçuk Üniversitesi Teknoloji Fakültesi, Bilgisayar Mühendisliği
- Geliştiren: [Ad Soyad, Öğrenci No]
- Teknolojiler: ASP.NET Core 8 Web API, PostgreSQL 16, React + TypeScript (Vite, Tailwind), Google Gemini (yapay zekâ)

**2. GitHub kaynak kod bağlantısı**
https://github.com/tuanaunal/Sinav-Degerlendirme-Sistemi
README; kurulum, çalıştırma, kullanılan teknolojiler, yapılandırma ve entegrasyonları (yapay zekâ, Bologna, LDAP) anlatır.
Depoda API anahtarı, gerçek şifre veya kişisel veri yoktur.

**3. Canlı sistem bağlantısı**
[https://… canlı adres]

**4. İlk yönetici hesapları**
Tüm hesaplarda ilk girişte şifre değiştirmek zorunludur.

| Rol | Kullanıcı adı (e-posta) |
|---|---|
| Sistem Yöneticisi (Bilgi İşlem) | [admin@…] |
| Dekanlık (Teknoloji Fakültesi) | [dekanlik@…] |
| Bölüm Başkanı (Bilgisayar Mühendisliği) | [bolumbaskani@…] |
| Öğretim Elemanı (deneme için) | [ogretimelemani@…] |

Geçici şifreler [ayrı e-postayla / şu yolla] iletilmiştir.

**5. Bildirilen eksiklikler ve yapılan düzeltmeler**
Her madde "Tespit edilen eksiklik – Yapılan düzeltme – Son durum" düzeninde ekteki belgede ve depoda
(`docs/teslim/DUZELTMELER.md`) yer almaktadır. Özetle:
- Roller yönergeye göre ayrıldı ve her işlem sunucuda yetki denetiminden geçiyor; sorumlu öğretim elemanı yardımcı atayabiliyor.
- Geçici rastgele şifre ve ilk girişte zorunlu şifre değişikliği uygulandı.
- Soru kitapçığı (PDF/Word) yükleniyor. Cevap anahtarı üç yolla oluşturuluyor: yapay zekâ, elle, optik satırı. Onay olmadan
  değerlendirme başlamıyor.
- Yapay zekâ (Gemini) kimliksizleştirilmiş veriyle çalışıyor; anahtarlar kodda değil, servis yokken bütün işlemler elle
  yapılabiliyor.
- Dersler, öğrenme çıktıları ve öğretim elemanları Bologna'dan aktarılıyor; değişiklikler onayla uygulanıyor.
- Her başarı grubundan seçilen sayıda örnek kâğıt rapora ekleniyor ve indiriliyor.
- Değerlendirme planı ara sınav ve dönem sonu gruplarıyla hesaplanıyor; bonus ayrı ve sınırlı.
- İşlem kayıtları önceki/yeni değerlerle tutuluyor ve rol hiyerarşisine göre görülüyor.
- Çok kitapçıklı sınavlarda soru ve şık eşlemesi yapılıyor; analizler A kitapçığına göre birleşik.
- Sınavın genel değerlendirmesi yapay zekâ taslağıyla hazırlanıp öğretim elemanınca düzenleniyor.
- Raporlar "Bölüm Başkanlığına Gönder" ile açılıyor; durumları taslak, gönderildi, revizyon istendi, onaylandı olarak izleniyor.
- İsteğe bağlı Sistem Yöneticisi rolü teknik yönetimle sınırlı.
- [Bize özel iletilen eksiklikler ve düzeltmeleri]

**6. Sesli tanıtım videosu**
[Google Drive bağlantısı] (bağlantının erişime açık olduğu kontrol edildi)

**7. Kullanıcı kılavuzları**
Ekte PDF olarak: Sistem Yöneticisi, Dekanlık, Bölüm Başkanı, Öğretim Elemanı ve Yardımcı Öğretim Elemanı kılavuzları.
Sistemde ayrıca her ekranda "Rehber" düğmesiyle açılan tanıtım turu ve tüm rolleri anlatan "Sistem Rehberi" bulunmaktadır.

**8. Tamamlanamayan veya sınırlı işlevler**
- Yapay zekâ API anahtarı güvenlik gereği ekrandan girilmez; sunucu yapılandırmasında tutulur. Ekran yalnızca durumu gösterir
  ve bağlantıyı test eder.
- Kitapçık şık eşlemesi önerisi yapay zekâyla değil cevap anahtarından yapılır; kitapçıkların ayrı soru metinleri sisteme
  yüklenmez.
- Canlı Bologna aktarımı Bologna sitesine erişime bağlıdır; erişilemezse Excel şablonuyla aynı akış kullanılır.
- [Varsa diğerleri]

Saygılarımızla,
[Ad Soyad]
[İletişim]
