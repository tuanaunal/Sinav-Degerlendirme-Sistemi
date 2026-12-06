import { api } from './api'

export interface BolumBilgisi {
  id: number
  fakulteId: number
  ad: string
  dersSayisi: number
  kullaniciSayisi: number
}

export interface FakulteBilgisi {
  id: number
  ad: string
  bolumler: BolumBilgisi[]
}

export interface DonemBilgisi {
  id: number
  akademikYil: string
  donem: 'Guz' | 'Bahar'
  /** "2026-2027 Güz" */
  ad: string
  guncel: boolean
  dersSayisi: number
  /** Açık → Kapalı (yeni ders açılmaz) → Arşiv (salt okunur, geri açılmaz) */
  durum: DonemDurumu
  durumTarihi: string | null
  durumuDegistiren: string | null
  tamamlanmamisSinav: number
}

export type DonemDurumu = 'Acik' | 'Kapali' | 'Arsiv'
export const donemDurumuAdi: Record<DonemDurumu, string> = { Acik: 'Açık', Kapali: 'Kapalı', Arsiv: 'Arşiv' }

/** Fakülte, bölüm ve dönem listeleri: tüm kullanıcılar okur (formlarda seçilir), yönetici düzenler. */
export const tanimSorgulari = {
  fakulteler: {
    queryKey: ['tanimlar', 'fakulteler'] as const,
    queryFn: async () => (await api.get<FakulteBilgisi[]>('/tanimlar/fakulteler')).data,
  },
  donemler: {
    queryKey: ['tanimlar', 'donemler'] as const,
    queryFn: async () => (await api.get<DonemBilgisi[]>('/tanimlar/donemler')).data,
  },
}
