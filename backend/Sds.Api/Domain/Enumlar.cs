namespace Sds.Api.Domain;

/// <summary>
/// Sistemdeki kullanıcı türleri; her kademe yalnızca bir alt kademenin hesaplarını yönetir:
/// bilgi işlem → dekanlık → bölüm başkanı → öğretim elemanı.
/// </summary>
public enum KullaniciRolu
{
    /// <summary>Bilgi işlem (sistem yöneticisi): fakülteler, dekanlık hesapları ve teknik ayarlar; ders, öğrenci ve not görmez</summary>
    Admin = 1,
    /// <summary>Öğretim elemanı: yalnızca eğitmeni olduğu derslere erişir ve not girer</summary>
    OgretimUyesi = 2,
    /// <summary>Bölüm başkanı: öğretim elemanı yetkilerine ek olarak bölümünün hocalarını ve ders atamalarını yönetir, derslerini salt okunur görür</summary>
    BolumBaskani = 3,
    /// <summary>Dekanlık: fakültesinin bölümlerini, bölüm başkanlarını, dönem ve kurallarını yönetir; dersleri salt okunur görür</summary>
    Dekanlik = 4,
}

public enum Donem
{
    Guz = 1,
    Bahar = 2,
}

/// <summary>Normal öğretim (NÖ) / İkinci öğretim (İÖ)</summary>
public enum OgretimTuru
{
    NormalOgretim = 1,
    IkinciOgretim = 2,
}

public enum SinavTuru
{
    Vize = 1,
    Final = 2,
    Butunleme = 3,
    /// <summary>Değerlendirme planındaki sınav dışı bir bileşenin (kısa sınav, ödev, proje, uygulama…) sınavı; bkz. <see cref="Sinav.BilesenId"/></summary>
    Bilesen = 4,
}

public enum SinavFormati
{
    CoktanSecmeli = 1,
    AcikUclu = 2,
    /// <summary>Test soruları optikten (1…T), klasik sorular not dosyasından (T+1…T+K)</summary>
    Karma = 3,
}

public enum SinavDurumu
{
    /// <summary>Sihirbaz devam ediyor</summary>
    Taslak = 1,
    /// <summary>5 adım tamamlandı, analiz raporu hazır</summary>
    Tamamlandi = 2,
}

/// <summary>Sınıf listesindeki öğrencinin optik kayıtla eşleşme durumu (3. adım).</summary>
public enum EslesmeDurumu
{
    /// <summary>Dosyalar yüklendi, eşleştirme adımı henüz yapılmadı</summary>
    Bekliyor = 0,
    /// <summary>Öğrenci numarasından otomatik eşleşti</summary>
    Otomatik = 1,
    /// <summary>Öğretim üyesi elle eşleştirdi</summary>
    Manuel = 2,
    /// <summary>Sınıf listesinde var, optikte yok: sınava girmedi</summary>
    SinavaGirmedi = 3,
    /// <summary>Açık uçlu sınavda puan Excel'den geldi</summary>
    NotDosyasindan = 4,
}

/// <summary>Optik kağıdın sınıf listesiyle eşleştirme durumu.</summary>
public enum OptikKayitDurumu
{
    Bekliyor = 1,
    Eslesti = 2,
    GozArdiEdildi = 3,
}

public enum PuanEklemeTuru
{
    Bonus = 1,
    ProjeNotu = 2,
}

public enum TalepDurumu
{
    Bekliyor = 1,
    Onaylandi = 2,
    Reddedildi = 3,
}

/// <summary>Optik okuyucu dosyasındaki sabit genişlikli alanlar.</summary>
public enum OptikAlan
{
    OgrenciNo = 1,
    AdSoyad = 2,
    KitapcikTuru = 3,
    SinavTuru = 4,
    Cevaplar = 5,
}

/// <summary>Dersteki görev: sorumlu öğretim elemanı (her derste bir tane) veya yardımcı.</summary>
public enum EgitmenGorevi
{
    Sorumlu = 1,
    Yardimci = 2,
}
