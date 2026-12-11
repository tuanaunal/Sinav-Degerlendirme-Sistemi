import type { NotDegisiklik } from './notGecmisi'
import { api } from './api'

export type BilesenTuru = 'Vize' | 'Final' | 'KisaSinav' | 'Odev' | 'Proje' | 'Laboratuvar' | 'Uygulama' | 'Sunum' | 'Bonus'

/** Ara Sınav Grubu ve Dönem Sonu Grubu dönem notuna grup ağırlığıyla yansır; Bonus dönem notuna ek puan olarak eklenir (100'ü geçemez) */
export type DegerlendirmeGrubu = 'AraSinav' | 'DonemSonu' | 'Bonus'

export const grupAdi: Record<DegerlendirmeGrubu, string> = {
  AraSinav: 'Ara Sınav Grubu',
  DonemSonu: 'Dönem Sonu Grubu',
  Bonus: 'Bonus (Ek Puan)',
}

export const bilesenTuruAdi: Record<BilesenTuru, string> = {
  Vize: 'Ara Sınav (Vize)',
  Final: 'Final',
  KisaSinav: 'Kısa Sınav',
  Odev: 'Ödev',
  Proje: 'Proje',
  Laboratuvar: 'Laboratuvar',
  Uygulama: 'Uygulama',
  Sunum: 'Sunum',
  Bonus: 'Bonus (ek puan)',
}

/** Grupta seçilebilecek bileşen türleri */
export const grupTurleri: Record<DegerlendirmeGrubu, BilesenTuru[]> = {
  AraSinav: ['Vize', 'KisaSinav', 'Odev', 'Proje', 'Laboratuvar', 'Uygulama', 'Sunum'],
  DonemSonu: ['Final', 'Proje', 'Odev', 'Laboratuvar', 'Uygulama', 'Sunum', 'KisaSinav'],
  Bonus: ['Bonus'],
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
  grup: DegerlendirmeGrubu
  /** Grup içi yüzde (bonusta 0) */
  grupIci: number
  /** Dönem notuna yansıyan yüzde (bonusta 0) */
  etkin: number
}

export interface DegerlendirmePlani {
  /** false: plan tanımlanmamış, yönetmelikteki vize/final ağırlıkları kullanılıyor */
  ozelPlan: boolean
  duzenleyebilir: boolean
  notGirebilir: boolean
  ogrenciSayisi: number
  bilesenler: Bilesen[]
  araGrupAgirligi: number
  donemSonuGrupAgirligi: number
  /** false: plan grup ayrımı olmadan (eski biçimde) kaydedilmiş; gösterimde gruplara ayrılır */
  gruplu: boolean
  aciklama: string | null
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
  /** Bileşen bonus (ek puan) ise notlar 0 ile enYuksekNot arasında girilir */
  bonus?: boolean
  enYuksekNot?: number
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
