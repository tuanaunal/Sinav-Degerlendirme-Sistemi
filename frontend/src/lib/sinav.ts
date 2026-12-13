import { api } from './api'
import type { SinavFormati, SinavTuru } from './dersler'

export interface SinavBilgisi {
  id: number
  dersId: number
  tur: SinavTuru
  format: SinavFormati
  durum: 'Taslak' | 'Tamamlandi'
  tamamlananAdim: number
  soruSayisi: number
  maksimumPuan: number
  kitapcikSayisi: number
  puanlariDinamikDagit: boolean
  birdenFazlaDogruKabul: boolean
  optikDosyaAdi: string | null
  sinifListesiDosyaAdi: string | null
  sinifMevcudu: number
  optikKagitSayisi: number
  uyarilar: string[]
  optikSablonId: number | null
  optikSablonAdi: string | null
  /** Optik dosyanın okunduğu şablon sürümü */
  optikSablonSurumNo: number | null
  /** Karma sınavda klasik soru sayısı (test sorularından sonra numaralanır) */
  klasikSoruSayisi: number
  klasikNotlarYuklendi: boolean
  /** Adres anahtarı ("vize", "bilesen-12") ve görünen ad (Vize, Kısa Sınav 1…) */
  yol: string
  ad: string
  bilesenId: number | null
  /** Sınavın yapıldığı gün (yyyy-aa-gg) */
  tarih: string | null
}

export interface OptikOnizleme {
  dosyaAdi: string
  kodlama: string
  ogrenciSayisi: number
  cevapAnahtariSayisi: number
  tahminiSoruSayisi: number
  kitapcikDagilimi: Record<string, number>
  optikSablonId: number
  optikSablonAdi: string
  satirlar: OptikSatir[]
  uyarilar: string[]
}

/** Optik dosyanın okunan bir satırı (satır no dosyadaki satır numarasıdır, 1'den başlar). */
export interface OptikSatir {
  satirNo: number
  ogrenciNo: string
  adSoyad: string
  kitapcik: string | null
  sinavTuru: string | null
  cevaplar: string
  cevapAnahtariMi: boolean
}

export interface SinifListesiOnizleme {
  dosyaAdi: string
  ogrenciSayisi: number
  uyarilar: string[]
  /** OBİS listesinin üst bilgisindeki ders kodu (yoksa null) */
  dersKodu?: string | null
}

export interface OptikSecenegi {
  id: number
  etiket: string
  kitapcik: string | null
  cevaplar: string
  cevapAnahtariMi: boolean
}

export interface CevapAnahtari {
  soruSayisi: number
  maksimumPuan: number
  kitapcikSayisi: number
  puanlariDinamikDagit: boolean
  birdenFazlaDogruKabul: boolean
  /** iptal: soru iptal edildi, herkese tam puan (A kitapçığı numarası) */
  sorular: { soruNo: number; puan: number; iptal: boolean }[]
  kitapciklar: { kitapcik: string; cevaplar: string[] }[]
  optikSecenekleri: OptikSecenegi[]
  /** Onaylanmış soru metinleri (yapay zekâ önerisinden aktarılıp kaydedilmiş) */
  soruMetinleri: SoruMetni[] | null
}

export interface SoruMetni {
  soruNo: number
  metin: string
  secenekler: { harf: string; metin: string }[] | null
}

/** Yapay zekânın soru dosyasından çıkardığı cevap anahtarı önerisi; cevap "" ise belgede bulunamamıştır. */
export interface AnahtarOnerisi {
  sorular: (SoruMetni & { cevap: string; puan: number | null; okunamadi: boolean; not: string | null; secenekler: { harf: string; metin: string }[] })[]
  uyarilar: string[]
  model: string
  cagriId: number
  tarih: string
}

export const sinavAnahtari = (dersId: number, tur: string) => ['sinav', dersId, tur.toLowerCase()] as const

export const sinavSorgusu = (dersId: number, tur: string) => ({
  queryKey: sinavAnahtari(dersId, tur),
  queryFn: async (): Promise<SinavBilgisi | null> => {
    try {
      return (await api.get<SinavBilgisi>(`/dersler/${dersId}/sinavlar/${tur.toLowerCase()}`)).data
    } catch (e) {
      // Henüz giriş yapılmamış sınav
      if ((e as { response?: { status?: number } }).response?.status === 404) return null
      throw e
    }
  },
})

/** Backend'deki PuanDagitimi.EsitDagit ile aynı: kalan kuruşlar son sorulara eklenir. */
export function esitDagit(maksimum: number, soruSayisi: number): number[] {
  if (soruSayisi <= 0) return []
  const taban = Math.floor((maksimum / soruSayisi) * 100) / 100
  const puanlar = Array<number>(soruSayisi).fill(taban)
  const kalan = Math.round((maksimum - taban * soruSayisi) * 100)
  for (let i = 0; i < kalan; i++) puanlar[soruSayisi - 1 - i] = Math.round((puanlar[soruSayisi - 1 - i] + 0.01) * 100) / 100
  return puanlar
}

export const puanYaz = (p: number) => p.toLocaleString('tr-TR', { maximumFractionDigits: 2 })
/** Başarı oranları her yerde tek ondalıkla: %60,0, %71,9 */
export const yuzdeYaz = (p: number | null | undefined) =>
  p == null ? '—' : `%${p.toLocaleString('tr-TR', { minimumFractionDigits: 1, maximumFractionDigits: 1 })}`
