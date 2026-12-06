import { api } from './api'

export interface Onlem {
  id: number; kaynakDersId: number; kaynakDonem: string; hedefTuru: 'OgrenmeCiktisi' | 'ProgramCiktisi' | 'Genel'; hedefNo: number | null
  hedefAciklamasi: string | null; sorun: string; aciklama: string; sorumlu: string | null; uygulamaAkademikYil: string; uygulamaDonemi: string
  uygulamaDonemAdi: string; oncekiBasari: number | null; oncekiBasariElle: boolean; sonrakiBasari: number | null; fark: number | null
  uygulamaDersiVar: boolean; tanimDegisti: boolean; yeniHedefAciklamasi: string | null; durum: 'Planlandi' | 'Uygulandi' | 'Degerlendirildi'
  etki: 'Etkili' | 'KismenEtkili' | 'Etkisiz' | null; degerlendirmeNotu: string | null; kaynakOneriId: number | null; olusturanAdi: string
  olusturmaTarihi: string; duzenleyebilir: boolean
}

export const onlemSorgusu = (dersId: number) => ({
  queryKey: ['dersler', dersId, 'onlemler'] as const,
  queryFn: async () => (await api.get<Onlem[]>(`/dersler/${dersId}/onlemler`)).data,
})
