import type { NotDegisiklik } from './notGecmisi'
import { api } from './api'

export type BilesenTuru = 'Vize' | 'Final' | 'KisaSinav' | 'Odev' | 'Proje' | 'Laboratuvar' | 'Uygulama' | 'Sunum'

export const bilesenTuruAdi: Record<BilesenTuru, string> = {
  Vize: 'Ara Sınav (Vize)',
  Final: 'Final',
  KisaSinav: 'Kısa Sınav',
  Odev: 'Ödev',
  Proje: 'Proje',
  Laboratuvar: 'Laboratuvar',
  Uygulama: 'Uygulama',
  Sunum: 'Sunum',
}

export interface Bilesen {
  id: number
  tur: BilesenTuru
  ad: string
  agirlik: number
  siraNo: number
  /** Notu sınav girişinden gelir (vize, final) */
  sinavBileseni: boolean
  notSayisi: number
  /** Sınav dışı bileşenin sınav girişi varsa adres anahtarı ("bilesen-12"), durumu ve tamamlanan adımı; notu sınavdan gelir */
  sinavYolu: string | null
  sinavDurumu: 'Taslak' | 'Tamamlandi' | null
  sinavAdimi: number
  sinavFormati: string | null
}

export interface DegerlendirmePlani {
  /** false: plan tanımlanmamış, yönetmelikteki vize/final ağırlıkları kullanılıyor */
  ozelPlan: boolean
  duzenleyebilir: boolean
  notGirebilir: boolean
  ogrenciSayisi: number
  bilesenler: Bilesen[]
}

export interface BilesenNotSatiri {
  ogrenciNo: string
  adSoyad: string
  puan: number | null
}

export interface BilesenNotlari {
  bilesenId: number
  ad: string
  agirlik: number
  ogrenciler: BilesenNotSatiri[]
  /** Kayıtlı notlarda yapılan gerekçeli değişiklikler (yeniden eskiye) */
  degisiklikler: NotDegisiklik[] | null
  /** Doluysa bileşenin notu sınav girişinden gelir; bu ekrandan not girilmez */
  sinavYolu?: string | null
}

export interface NotOnizlemeSatiri {
  ogrenciNo: string
  adSoyad: string
  eski: number | null
  yeni: number | null
  durum: 'Yeni' | 'Degisti' | 'Ayni' | 'Silinecek' | 'Hatali'
  hata: string | null
}

export const planSorgusu = (dersId: number) => ({
  queryKey: ['dersler', dersId, 'plan'] as const,
  queryFn: async () => (await api.get<DegerlendirmePlani>(`/dersler/${dersId}/degerlendirme-plani`)).data,
})

export const bilesenNotlariSorgusu = (dersId: number, bilesenId: number) => ({
  queryKey: ['dersler', dersId, 'plan', bilesenId, 'notlar'] as const,
  queryFn: async () => (await api.get<BilesenNotlari>(`/dersler/${dersId}/degerlendirme-plani/${bilesenId}/notlar`)).data,
})
