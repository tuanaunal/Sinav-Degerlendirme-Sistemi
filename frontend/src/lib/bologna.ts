import { api } from './api'

export interface ProgramCiktisi {
  id: number
  siraNo: number
  aciklama: string
}

/** Katkilar: program çıktısı sıra no → katkı düzeyi (1-5). id null ise yeni çıktıdır. */
export interface BolognaCiktisi {
  id: number | null
  aciklama: string
  katkilar: Record<number, number>
  sinavdaKullaniliyor?: boolean
}

export interface BolognaBilgisi {
  dersId: number
  kod: string
  ad: string
  bolum: string
  akts: number | null
  teorikSaat: number | null
  uygulamaSaat: number | null
  secmeli: boolean
  /** Programdaki yarıyıl (tek: güz, çift: bahar) */
  yariyil: number | null
  /** Ulusal kredi */
  kredi: number | null
  duzenleyebilir: boolean
  /** Gönderilmiş veya onaylanmış rapor yüzünden değiştirilemiyorsa gerekçesi */
  kilit?: string | null
  programCiktilari: ProgramCiktisi[]
  ogrenmeCiktilari: BolognaCiktisi[]
}

export interface BolognaKaydi {
  akts: number | null
  teorikSaat: number | null
  uygulamaSaat: number | null
  secmeli: boolean
  ogrenmeCiktilari: BolognaCiktisi[]
  yariyil: number | null
  kredi: number | null
}

export const bolognaSorgusu = (dersId: number) => ({
  queryKey: ['dersler', dersId, 'bologna'] as const,
  queryFn: async () => (await api.get<BolognaBilgisi>(`/dersler/${dersId}/bologna`)).data,
})

export const programCiktilariSorgusu = (bolumId: number) => ({
  queryKey: ['tanimlar', 'program-ciktilari', bolumId] as const,
  queryFn: async () => (await api.get<ProgramCiktisi[]>(`/tanimlar/bolumler/${bolumId}/program-ciktilari`)).data,
})

/** Katkı düzeylerinin adları ve renkleri (0 = katkı yok). */
export const katkiDuzeyleri = [
  { deger: 0, ad: 'Yok', renk: 'bg-white text-slate-300' },
  { deger: 1, ad: 'Çok az', renk: 'bg-sky-50 text-sky-800' },
  { deger: 2, ad: 'Az', renk: 'bg-sky-100 text-sky-900' },
  { deger: 3, ad: 'Orta', renk: 'bg-sky-200 text-sky-900' },
  { deger: 4, ad: 'Yüksek', renk: 'bg-sky-400 text-white' },
  { deger: 5, ad: 'Çok yüksek', renk: 'bg-sky-600 text-white' },
]
