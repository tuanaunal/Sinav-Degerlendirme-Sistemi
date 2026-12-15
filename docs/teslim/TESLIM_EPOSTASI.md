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
- Geliştiren: Tuana Ünal (233311039) · Danışman: Doç. Dr. İlkay Çınar
- Teknolojiler: ASP.NET Core 8 Web API, PostgreSQL 16, React + TypeScript (Vite, Tailwind), Google Gemini (yapay zekâ)

**2. GitHub kaynak kod bağlantısı**
https://github.com/tuanaunal/Sinav-Degerlendirme-Sistemi
README; kurulum, çalıştırma, kullanılan teknolojiler, yapılandırma ve entegrasyonları (yapay zekâ, Bologna, LDAP) anlatır.
Depoda API anahtarı, gerçek şifre veya kişisel veri yoktur.

**3. Canlı sistem bağlantısı**
https://sinav-degerlendirme-sistemi.onrender.com
Ücretsiz sunucu bir süre kullanılmazsa uyku moduna geçer; uykudan sonraki ilk açılış yaklaşık bir dakika sürebilir.

**4. İlk yönetici hesapları**
Tüm hesaplarda ilk girişte şifre değiştirmek zorunludur.

| Rol | Kullanıcı adı (e-posta) |
|---|---|
| Bilgi İşlem (Sistem Yöneticisi) | admin@selcuk.edu.tr |
| Dekanlık (Teknoloji Fakültesi) | [dekanlik@…] |
| Bölüm Başkanı (Bilgisayar Mühendisliği) | [bolumbaskani@…] |
| Öğretim Elemanı (deneme için) | [ogretimelemani@…] |

Geçici şifreler [ayrı e-postayla / şu yolla] iletilmiştir.

**5. Bildirilen eksiklikler ve yapılan düzeltmeler**
Her madde "Tespit edilen eksiklik – Yapılan düzeltme – Son durum" düzeninde ekteki "Bildirilen Eksiklikler ve Yapılan Düzeltmeler"
belgesinde (PDF) ve depoda (`docs/teslim/DUZELTMELER.md`) yer almaktadır. Özetle:
- Roller basamaklı hâle getirildi (bilgi işlem → dekanlık → bölüm başkanı → öğretim elemanı) ve her işlem sunucuda yetki
  denetiminden geçiyor. Sorumlu öğretim elemanı yardımcı atayabiliyor; yardımcı o derste aynı sınav ve değerlendirme
  işlemlerini yapıyor.
- Geçici rastgele şifre ve ilk girişte zorunlu şifre değişikliği uygulandı.
- Soru kitapçığı (PDF/Word) yükleniyor. Cevap anahtarı üç yolla oluşturuluyor: yapay zekâ, elle, optik satırı. Onay olmadan
  değerlendirme başlamıyor.
- Yapay zekâ (Gemini) kimliksizleştirilmiş veriyle çalışıyor; servis yokken bütün işlemler elle yapılabiliyor.
- Dersler, öğrenme çıktıları ve öğretim elemanları Bologna'dan aktarılıyor; değişiklikler onayla uygulanıyor.
- Yüksek, orta ve düşük başarı gruplarından gösterilecek kâğıt sayısını (1–10) öğretim elemanı seçiyor; seçim rapora da yansıyor.
- Değerlendirme planı ara sınav ve dönem sonu gruplarıyla hesaplanıyor; bonus ayrı ve sınırlı.
- İşlem kayıtları önceki/yeni değerlerle tutuluyor ve rol hiyerarşisine göre görülüyor.
- Çok kitapçıklı sınavlarda soruların, şıkların ve doğru cevapların eşleştirmesini yapay zekâ öneriyor. Öğretim elemanı her satırı
  elle değiştirebiliyor; onaylanmadan kaydedilmiyor.
- Sınavın genel değerlendirmesi yapay zekâ taslağıyla hazırlanıp öğretim elemanınca düzenleniyor.
- Rapor, öğretim elemanı önizlemeyi inceleyip onaylamadan bölüm başkanlığına gitmiyor. Gönderilmeyen raporu bölüm başkanı ve
  dekanlık göremiyor.

Proje incelemesinde bize özel ilettiğiniz 12 not için yapılanlar aynı belgenin B bölümündedir. Yukarıdakilere ek olarak:
- Bilgi işlem ekranı sadeleştirildi: yalnızca fakülteler, dekanlık hesapları ve teknik işler.
- Yapay zekâ API anahtarı arayüzden girilip değiştirilebiliyor; şifreli saklanıyor.
- Dekanlık ekranı "Dekanlık İşlemleri" ve "Bölümleri İzleme" olarak ikiye ayrıldı.
- Optik form şablonlarını ve harf notu kurallarını her bölüm başkanı kendi bölümü için belirliyor.
- Raporların tamamı ve her bölümü resmî yazı düzeninde PDF, Word ve Excel olarak indiriliyor; her belge indirilmeden önce
  "Önizle" ile ekranda görülebiliyor. Raporlarda yapay zekâ ibaresi geçmiyor.

**6. Sesli tanıtım videosu**
[Google Drive bağlantısı] (bağlantının erişime açık olduğu kontrol edildi)

**7. Kullanıcı kılavuzları**
Dört kılavuz PDF olarak depodadır (dosyalar büyük olduğu için e-postaya eklenmemiştir):
- Bilgi İşlem: https://github.com/tuanaunal/Sinav-Degerlendirme-Sistemi/blob/main/docs/teslim/kilavuzlar/1-Bilgi-Islem-Kilavuzu.pdf
- Dekanlık: https://github.com/tuanaunal/Sinav-Degerlendirme-Sistemi/blob/main/docs/teslim/kilavuzlar/2-Dekanlik-Kilavuzu.pdf
- Bölüm Başkanı: https://github.com/tuanaunal/Sinav-Degerlendirme-Sistemi/blob/main/docs/teslim/kilavuzlar/3-Bolum-Baskani-Kilavuzu.pdf
- Öğretim Elemanı ve Yardımcı Öğretim Elemanı: https://github.com/tuanaunal/Sinav-Degerlendirme-Sistemi/blob/main/docs/teslim/kilavuzlar/4-Ogretim-Elemani-ve-Yardimci-Kilavuzu.pdf
Sistemde ayrıca her ekranda "Rehber" düğmesiyle açılan tanıtım turu ve tüm rolleri anlatan "Sistem Rehberi" bulunmaktadır.

**8. Tamamlanamayan veya sınırlı işlevler**
- Gemini'nin ücretsiz katmanında günlük istek sınırı vardır; sınır dolunca işlemler elle yapılır.
- Canlı Bologna aktarımı Bologna sitesine erişime bağlıdır. Site ulaşılamazsa aynı dersler, aynı ekrandaki "Hazır Listeyle
  Karşılaştır" düğmesiyle (sitenin 9 Aralık 2026 tarihli kopyası) veya Excel şablonuyla aktarılabilir.
- Üniversitenin kimlik servisine (LDAP) bağlantı hazırdır, servis bilgisi olmadığından kapalıdır.
- Canlı sistem ücretsiz sunucudadır; bir süre kullanılmazsa uyur ve ilk açılış yaklaşık bir dakika sürebilir.

Saygılarımızla,
[Ad Soyad]
[İletişim]
