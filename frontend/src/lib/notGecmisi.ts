/** Not değişikliği geçmişinin bir satırı (yönerge: eski/yeni değer, kullanıcı, tarih ve gerekçe). */
export interface NotDegisiklik {
  id: number
  tarih: string
  kapsam: string
  ogrenciNo: string
  adSoyad: string
  tur: 'ElleDuzeltme' | 'HamPuanaDonus' | 'BonusEklendi' | 'EklemeSilindi' | 'ProjeNotu' | 'BilesenNotu' | 'SoruPuani' | 'NotDosyasi' | 'CevapAnahtari' | 'Eslestirme'
  eskiPuan: number | null
  yeniPuan: number | null
  gerekce: string
  kullaniciAdi: string
}

export const degisiklikTuruAdi: Record<NotDegisiklik['tur'], string> = {
  ElleDuzeltme: 'Elle düzeltme',
  HamPuanaDonus: 'Ham puana dönüş',
  BonusEklendi: 'Bonus eklendi',
  EklemeSilindi: 'Ekleme silindi',
  ProjeNotu: 'Proje notu',
  BilesenNotu: 'Not değişikliği',
  SoruPuani: 'Soru puanı düzeltildi',
  NotDosyasi: 'Not dosyası yeniden yüklendi',
  CevapAnahtari: 'Cevap anahtarı değişti',
  Eslestirme: 'Eşleştirme değişti',
}

export const GEREKCE_EN_AZ = 5
export const gerekceGecerli = (g: string) => g.trim().length >= GEREKCE_EN_AZ && g.trim().length <= 500
