import { api } from './api'

export type OptikAlanAdi = 'OgrenciNo' | 'AdSoyad' | 'KitapcikTuru' | 'SinavTuru' | 'Cevaplar'

/** Alan konumu: 1'den başlar, bitiş dahildir. Bitiş null ise satırın sonuna kadar okunur (yalnızca Cevaplar). */
export interface OptikAlanKonumu {
  alan: OptikAlanAdi
  baslangic: number
  bitis: number | null
}

export interface OptikSablon {
  id: number
  ad: string
  aciklama: string | null
  varsayilan: boolean
  kullananSinavSayisi: number
  alanlar: OptikAlanKonumu[]
  /** Güncel sürüm (alan konumları her değiştiğinde artar) */
  surumNo: number
  /** Boşsa ortak şablon */
  fakulteId: number | null
  fakulteAdi: string | null
  /** Doluysa o bölümün kendi şablonu */
  bolumId: number | null
  bolumAdi: string | null
}

export const optikSablonSorgusu = {
  queryKey: ['ayarlar', 'optik-sablonlar'] as const,
  queryFn: async () => (await api.get<OptikSablon[]>('/ayarlar/optik-sablonlar')).data,
}

/** Sınav girişinde dersin bölümünün şablonları (başka bölümün dersini veren öğretim elemanı o bölümün formlarını görür). */
export const dersSablonSorgusu = (dersId: number) => ({
  queryKey: [...optikSablonSorgusu.queryKey, 'ders', dersId] as const,
  queryFn: async () => (await api.get<OptikSablon[]>('/ayarlar/optik-sablonlar', { params: { dersId } })).data,
})

/** Hazır seçili gelecek şablon: bölümün varsayılanı, yoksa fakültenin, o da yoksa ortak varsayılan (sunucuyla aynı sıra). */
export const varsayilanSablon = (liste: OptikSablon[] | undefined) =>
  liste?.find((s) => s.varsayilan && s.bolumId) ?? liste?.find((s) => s.varsayilan && s.fakulteId) ?? liste?.find((s) => s.varsayilan)

export const alanBilgisi: Record<OptikAlanAdi, { ad: string; renk: string; nokta: string }> = {
  OgrenciNo: { ad: 'Öğrenci Numarası', renk: 'bg-blue-100 text-blue-900', nokta: 'bg-blue-500' },
  AdSoyad: { ad: 'Ad Soyad', renk: 'bg-emerald-100 text-emerald-900', nokta: 'bg-emerald-500' },
  KitapcikTuru: { ad: 'Kitapçık Türü', renk: 'bg-amber-100 text-amber-900', nokta: 'bg-amber-500' },
  SinavTuru: { ad: 'Sınav Türü', renk: 'bg-purple-100 text-purple-900', nokta: 'bg-purple-500' },
  Cevaplar: { ad: 'Cevaplar', renk: 'bg-rose-100 text-rose-900', nokta: 'bg-rose-500' },
}

export const alanSirasi: OptikAlanAdi[] = ['OgrenciNo', 'AdSoyad', 'KitapcikTuru', 'SinavTuru', 'Cevaplar']

const kisaAd: Record<OptikAlanAdi, string> = { OgrenciNo: 'No', AdSoyad: 'Ad', KitapcikTuru: 'Kitapçık', SinavTuru: 'Tür', Cevaplar: 'Cevaplar' }

/** Şablonun alanlarını satırdaki sırasıyla kısa metin olarak özetler: "No 1–9 · Tür 10 · Ad 11–31 · … · Cevaplar 33→". */
export const sablonOzeti = (s: OptikSablon) =>
  [...s.alanlar]
    .sort((a, b) => a.baslangic - b.baslangic)
    .map((a) => `${kisaAd[a.alan]} ${a.baslangic}${a.bitis === null ? '→' : a.bitis === a.baslangic ? '' : `–${a.bitis}`}`)
    .join(' · ')

/** Optik dosyası Türkçe Windows kodlamasıyla (1254) da gelebilir; UTF-8 değilse onunla çözülür. */
export const metniCoz = (b: ArrayBuffer) => {
  try {
    return new TextDecoder('utf-8', { fatal: true }).decode(b)
  } catch {
    return new TextDecoder('windows-1254').decode(b)
  }
}

/** Dosyanın satırları; satır numaraları sunucudaki okuyucuyla aynıdır (1'den başlar, boş satırlar da sayılır). */
export const dosyaSatirlari = async (f: File) =>
  metniCoz(await f.arrayBuffer()).split('\n').map((s) => s.replace(/\r$/, ''))
