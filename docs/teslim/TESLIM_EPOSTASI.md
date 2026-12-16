# Teslim e-postası taslağı

> Gönderime hazırdır. Şifreler bu depodaki taslağa yazılmaz; gönderilen e-postaya eklenir. Hesaplar ilk girişte şifre değiştirmeyi
> zorunlu kılar.

---

**Konu:** Sınav Başarısı Analiz ve Değerlendirme Sistemi — Proje Teslimi (Tuana Ünal, 233311039)

Sayın Hocam,

"Proje Son Kontroller ve Teslim Gereksinimleri" yazınızdaki ortak hususlar ve proje incelemesinde bana iletilen eksiklikler
doğrultusunda düzeltmelerini tamamladığım projemin teslim bilgilerini aşağıda sunuyorum.

**1. Proje bilgileri**
- Proje: Sınav Başarısı Analiz ve Değerlendirme Sistemi (SDS)
- Kapsam: Selçuk Üniversitesi Teknoloji Fakültesi, Bilgisayar Mühendisliği
- Geliştiren: Tuana Ünal (233311039 - İ.Ö.) · Danışman: Doç. Dr. İlkay Çınar
- Teknolojiler: ASP.NET Core 8 Web API, PostgreSQL 16, React + TypeScript (Vite, Tailwind), Google Gemini (yapay zekâ)

**2. GitHub kaynak kod bağlantısı**
https://github.com/tuanaunal/Sinav-Degerlendirme-Sistemi
README; kurulum, çalıştırma, kullanılan teknolojiler, yapılandırma ve entegrasyonları (yapay zekâ, Bologna, LDAP) anlatır.
Depoda API anahtarı, gerçek şifre veya kişisel veri yoktur.

**3. Canlı sistem bağlantısı**
https://sinav-degerlendirme-sistemi.onrender.com
Ücretsiz sunucu bir süre kullanılmazsa uyku moduna geçer; uykudan sonraki ilk açılış yaklaşık bir dakika sürebilir.

**4. İlk yönetici hesapları**
Dekanlık ve bölüm başkanı hesaplarında ilk girişte şifre değiştirmek zorunludur.

| Rol | Kullanıcı adı (e-posta) |
|---|---|
| Bilgi İşlem (Sistem Yöneticisi) | admin@selcuk.edu.tr |
| Dekanlık (Teknoloji Fakültesi) | dekanlik.teknoloji@selcuk.edu.tr |
| Bölüm Başkanı (Bilgisayar Mühendisliği) | bolumbaskani.bilgisayar@selcuk.edu.tr |

Şifreler gönderilen e-postada yer alır (depoya yazılmaz). Sistem yöneticisi hesabı, ilk kurulumda dekanlık hesabını açmak için tarafımdan
kullanıldığından şifresi belirlenmiştir; profil menüsünden değiştirilebilir. Öğretim elemanı hesaplarını bölüm başkanı açar.
Canlı sistem temiz kurulmuştur: demo kullanıcı, deneme dersi, test sınavı veya örnek öğrenci verisi bulunmamaktadır.

**5. Bildirilen eksiklikler ve yapılan düzeltmeler**
Her madde "Tespit edilen eksiklik – Yapılan düzeltme – Son durum" düzeninde ekteki "Bildirilen Eksiklikler ve Yapılan Düzeltmeler" belgesinde (PDF) ve depoda (`docs/teslim/DUZELTMELER.md`) yer almaktadır; proje incelemesinde bana özel ilettiğiniz 12 not belgenin B bölümündedir. Yapılan başlıca düzeltmeler:
- Roller basamaklı hâle getirildi (bilgi işlem → dekanlık → bölüm başkanı → öğretim elemanı) ve her işlem sunucuda yetki denetiminden geçiyor. Sorumlu öğretim elemanı yardımcı atayabiliyor; yardımcı o derste aynı sınav ve değerlendirme işlemlerini yapıyor.
- Bilgi işlem ekranı sadeleştirildi: yalnızca fakülteler, dekanlık hesapları ve teknik işler. Dekanlık ekranı "Dekanlık İşlemleri" ve "Bölümleri İzleme" olarak ikiye ayrıldı.
- Geçici rastgele şifre ve ilk girişte zorunlu şifre değişikliği uygulandı.
- Dersler, öğrenme çıktıları ve öğretim elemanları Bologna'dan aktarılıyor; değişiklikler onayla uygulanıyor.
- Optik form şablonlarını ve harf notu kurallarını her bölüm başkanı kendi bölümü için belirliyor.
- Soru kitapçığı (PDF/Word) yükleniyor. Cevap anahtarı üç yolla oluşturuluyor: yapay zekâ, elle, optik satırı. Onay olmadan değerlendirme başlamıyor.
- Çok kitapçıklı sınavlarda soruların, şıkların ve doğru cevapların eşleştirmesini yapay zekâ öneriyor. Öğretim elemanı her satırı elle değiştirebiliyor; onaylanmadan kaydedilmiyor.
- Yapay zekâ (Gemini) kimliksizleştirilmiş veriyle çalışıyor; API anahtarı arayüzden girilip değiştirilebiliyor ve şifreli saklanıyor. Servis yokken bütün işlemler elle yapılabiliyor.
- Sınavın genel değerlendirmesi yapay zekâ taslağıyla hazırlanıp öğretim elemanınca düzenleniyor.
- Değerlendirme planı ara sınav ve dönem sonu gruplarıyla hesaplanıyor; bonus ayrı ve sınırlı.
- Yüksek, orta ve düşük başarı gruplarından gösterilecek kâğıt sayısını (1–10) öğretim elemanı seçiyor; seçim rapora da yansıyor.
- Raporların tamamı ve her bölümü resmî yazı düzeninde PDF, Word ve Excel olarak indiriliyor; her belge indirilmeden önce "Önizle" ile ekranda görülebiliyor. Raporlarda yapay zekâ ibaresi geçmiyor.
- Rapor, öğretim elemanı önizlemeyi inceleyip onaylamadan bölüm başkanlığına gitmiyor. Gönderilmeyen raporu bölüm başkanı ve dekanlık göremiyor.
- İşlem kayıtları önceki/yeni değerlerle tutuluyor ve rol hiyerarşisine göre görülüyor.

**6. Sesli tanıtım videosu**
https://drive.google.com/file/d/1xvBB06ZVk_OcoX1yt5jWsIMZ6ABAtN_y/view?usp=sharing
(Google Drive; bağlantıya sahip herkes görüntüleyebilir.)

**7. Kullanıcı kılavuzları**
Dört kılavuz ve düzeltme belgesi e-postanın ekindedir; kılavuzlara depodan da ulaşılabilir:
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

Saygılarımla,
Tuana Ünal
233311039 · Bilgisayar Mühendisliği (İ.Ö.)
