/** Kullanıcı rolleri ve hangi rolün hangi sayfaları kullanabileceği. */
export type Rol = 'Admin' | 'OgretimUyesi' | 'BolumBaskani' | 'Dekanlik'

/** Ekranda gösterilen rol adları */
export const rolAdi: Record<Rol, string> = {
  Admin: 'Sistem Yöneticisi',
  OgretimUyesi: 'Öğretim Elemanı',
  BolumBaskani: 'Bölüm Başkanı',
  Dekanlik: 'Dekanlık',
}

/** Ders veren roller (ders panosu, ders açma, sınav girişi) */
export const dersVerenRoller: Rol[] = ['OgretimUyesi', 'BolumBaskani']
/** Sınav sonuçlarını görebilen roller (erişim ayrıca derse göre sunucuda denetlenir) */
export const okuyucuRoller: Rol[] = ['OgretimUyesi', 'BolumBaskani', 'Dekanlik']
/** Birim panosu: bölüm başkanı ve dekanlık */
export const birimRolleri: Rol[] = ['BolumBaskani', 'Dekanlik']
