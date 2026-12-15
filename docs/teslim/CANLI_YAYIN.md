# Canlı yayın (Render)

Sistem tek bir Docker web servisi ve bir PostgreSQL veritabanı olarak Render'da çalışır. React arayüzü API ile aynı adresten
sunulur. Canlı adres: **https://sinav-degerlendirme-sistemi.onrender.com**. Kurulum ayarları depodaki `render.yaml` (Blueprint) dosyasındadır; çoğu adım otomatiktir.

> Hesap açma, ödeme bilgisi ve anahtar girme adımlarını proje sahibi kendisi yapar. API anahtarları ve şifreler GitHub'a yazılmaz.

## 1. Render'da kurulum (bir kez)

1. https://render.com adresinde **GitHub hesabıyla** ücretsiz hesap açın.
2. Panelde **New → Blueprint**'i seçin, `tuanaunal/Sinav-Degerlendirme-Sistemi` deposuna erişim verin ve depoyu seçin.
3. Render `render.yaml` dosyasını okur ve iki kaynak gösterir: **sinav-degerlendirme-sistemi** (web servisi) ve **sds-veritabani** (PostgreSQL 16).
4. **Yz__Gemini__ApiKey** alanına Google AI Studio'dan aldığınız Gemini API anahtarını yapıştırın. Boş bırakırsanız sistem
   yapay zekâsız çalışır ve bütün işlemler elle yapılır; anahtar sonradan sistemde **Yapay Zekâ → API Anahtarları** bölümünden girilebilir.
5. **Apply** deyin. İlk derleme 5–10 dakika sürer. Durum **Live** olunca adres görünür: `https://sinav-degerlendirme-sistemi.onrender.com` (bu ad başkası tarafından alınmışsa Render sonuna rastgele ek koyar).

Bundan sonra `main` dalına her gönderimde Render sistemi kendiliğinden yeniden derler (`autoDeploy`).

## 2. İlk bilgi işlem (sistem yöneticisi) şifresi

1. Render panelinde **sinav-degerlendirme-sistemi → Logs** sekmesini açın.
2. `İlk sistem yöneticisi hesabı oluşturuldu: admin@selcuk.edu.tr. Geçici şifre: …` satırındaki geçici şifreyi alın.
   Bu satır yalnızca veritabanı ilk oluşturulduğunda bir kez yazılır.
3. Canlı adreste `admin@selcuk.edu.tr` ve geçici şifreyle giriş yapın. Sistem sizi şifre değiştirmeye yönlendirir; yeni şifre
   belirlemeden işlem yapılamaz.

## 3. İlk hesapları oluşturma (dekanlık ve bölüm başkanı)

Canlı sistem temiz kurulur. İçinde demo hesap, ders, öğrenci veya not yoktur; yalnızca fakülte/bölüm tanımı, notlandırma
kuralları, optik form şablonu, Bilgisayar Mühendisliği'nin Bologna adresi ile 11 program çıktısı ve ilk bilgi işlem hesabı bulunur.

Hesaplar basamak basamak açılır; her kademe yalnızca bir altının hesabını açabilir:

1. **Bilgi işlem** hesabıyla **Dekanlık Hesapları** ekranından bir dekanlık hesabı açın (Teknoloji Fakültesi).
2. **Dekanlık** hesabıyla girin. **Bölümler ve Dönemler**'de güncel akademik dönemi kontrol edin; **Bölüm Başkanları** ekranından
   bir bölüm başkanı hesabı açın (Bilgisayar Mühendisliği).
3. İsteğe bağlı: **bölüm başkanı** hesabıyla girip **Bölüm Yönetimi → Öğretim Elemanları** ekranından denemek için bir öğretim
   elemanı hesabı açın.
4. Her hesap için ekranda **bir kez** gösterilen geçici şifreyi not alın. Bu hesaplar ilk girişte şifre değiştirmek zorundadır.
5. Hesapların e-postalarını teslim e-postasına yazın. Geçici şifreleri e-postaya yazmayın, ayrı ve güvenli bir yoldan iletin.

Bölüm başkanı daha sonra **Bologna'dan Dersleri Getir** ile dersleri ve öğretim elemanlarını aktarabilir. Öğretim elemanı hesapları
önce açılırsa derslerin sorumluları da adlarından eşleştirilip önerilir.

Üniversitenin Bologna sitesi açılmıyorsa (12–15 Aralık 2026 arasında sitenin güvenlik sertifikasının süresi dolmuştu) aynı ekrandaki
**Hazır Listeyle Karşılaştır** düğmesini kullanın; dosya yüklemek gerekmez. Listede Bologna'nın 9 Aralık 2026'daki 61 dersi
(37 güz, 24 bahar), öğrenme çıktıları ve öğretim elemanları vardır. Güz ve bahar ayrı ayrı seçilip aktarılır.

## 4. Ücretsiz planın sınırları

- Ücretsiz web servisi bir süre kullanılmazsa uyku moduna geçer. Uykudan sonraki ilk açılış yaklaşık bir dakika sürebilir;
  sonraki istekler normal hızdadır. Hocaya bağlantıyı gönderirken bu bilgiyi eklemek yararlı olur.
- Render'ın ücretsiz PostgreSQL veritabanının bir kullanım süresi vardır. Değerlendirme süresince yeterlidir; güncel süreyi Render
  panelinde kontrol edin. Süre bitmeden **Sistem Yönetimi → Yedekleme**'den yedek alınabilir.
- Konteynerin diski kalıcı değildir. Sistem Yönetimi → Yedekleme ile alınan yedekleri ekrandan **indirin**; servis yeniden başlayınca
  sunucudaki yedek dosyaları silinir.

## 5. Sorun giderme

| Belirti | Çözüm |
|---|---|
| Derleme hatası (Events / Logs) | Aynı imaj her gönderimde GitHub Actions'ta da derlenip denenir; CI yeşilse Render'da **Manual Deploy → Clear build cache & deploy** deneyin. |
| `Jwt:Anahtar en az 32 bayt olmalıdır` | Environment sekmesinde `Jwt__Anahtar` tanımlı olmalı (Blueprint rastgele üretir). |
| Bologna "güvenlik sertifikası geçersiz" diyor | Sorun üniversitenin sitesindedir; sertifika yenilenince düğme kendiliğinden çalışır. O zamana kadar **Hazır Listeyle Karşılaştır** düğmesini kullanın (3. bölüm). |
| Yapay zekâ "anahtar yok" diyor | Bilgi işlem hesabıyla **Yapay Zekâ → API Anahtarları** bölümünden anahtarı girin. |
| Geçici yönetici şifresi kayboldu | Veritabanında yönetici zaten var. Sıfırlamak için veritabanını silip yeniden oluşturmak gerekir; bu yüzden şifreyi ilk girişte hemen değiştirin. |

## Diğer barındırma seçenekleri

Kökteki `Dockerfile` her Docker destekli hizmette (Koyeb, Railway, Fly.io vb.) aynı şekilde çalışır. Gereken ortam değişkenleri:

- `DATABASE_URL` (postgres://… biçiminde) veya `ConnectionStrings__Default`,
- `Jwt__Anahtar` (en az 32 karakter),
- isteğe bağlı olarak `Yz__Gemini__ApiKey`.

Konteyner 8080 portunu dinler.
