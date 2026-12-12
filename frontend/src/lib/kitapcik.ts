/** B, C… kitapçığındaki bir sorunun A kitapçığındaki karşılığı. */
export interface SoruEsleme {
  /** A kitapçığındaki soru numarası (null: seçilmedi) */
  a: number | null
  /** Şık eşlemesi: i. harf, bu kitapçığın i. şıkkının A kitapçığındaki karşılığı ("ABCDE": aynı sırada) */
  sik: string
  /** Yapay zekâ önerisinden geldiyse ve elle değiştirilmediyse */
  guven?: 'yuksek' | 'orta' | 'dusuk'
  not?: string | null
  metin?: string
}

/** API biçimi (GET/PUT kitapcik-eslestirme ve cevap anahtarı kaydı) */
export interface KitapcikEslestirmeBilgisi {
  kaydedildi: boolean
  kitapciklar: { kitapcik: string; anaSoruNolari: (number | null)[]; sikEslemeleri: (string | null)[] | null }[]
}

export const SIKLAR = 'ABCDE'
export const bosEsleme = (): SoruEsleme => ({ a: null, sik: SIKLAR })

/** Sorunun bu kitapçıktaki doğru cevabı: A kitapçığındaki doğru şık(lar)ın bu kitapçıktaki yeri; bilinmiyorsa '' */
export const aCevabindan = (e: SoruEsleme, aCevaplari: string[]) =>
  e.a === null ? '' : [...(aCevaplari[e.a - 1] ?? '')].map((h) => SIKLAR[e.sik.indexOf(h)] ?? '').sort().join('')

/** Girilen cevap, A kitapçığından hesaplanandan farklı mı (iptal edilen ve cevabı girilmemiş sorular karşılaştırılmaz) */
export const cevapUyusmaz = (e: SoruEsleme, cevap: string, aCevaplari: string[], iptaller: boolean[]) => {
  const beklenen = aCevabindan(e, aCevaplari)
  return e.a !== null && !iptaller[e.a - 1] && cevap !== '' && beklenen !== '' && cevap !== beklenen
}
