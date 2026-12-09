import { useEffect, useSyncExternalStore } from 'react'

/**
 * Sayfa rehberinin (tanıtım turu) ortak durumu. Rehber anahtarı normalde adres çubuğundan bulunur;
 * sınav girişi sihirbazı gibi tek adreste birden çok ekranı olan sayfalar useRehberAnahtari ile kendi anahtarını bildirir.
 */
interface Durum {
  /** Sayfanın bildirdiği anahtar (ör. "sinav-adim-3"); yoksa adres çubuğundan bulunur */
  ozelAnahtar: string | null
  /** Şu anda çalışan turun anahtarı */
  acikTur: string | null
}

let durum: Durum = { ozelAnahtar: null, acikTur: null }
const dinleyiciler = new Set<() => void>()

export const rehberDurumu = {
  al: () => durum,
  abone: (f: () => void) => {
    dinleyiciler.add(f)
    return () => { dinleyiciler.delete(f) }
  },
  ayarla: (degisiklik: Partial<Durum>) => {
    durum = { ...durum, ...degisiklik }
    dinleyiciler.forEach((f) => f())
  },
}

export function useRehberDurumu() {
  return useSyncExternalStore(rehberDurumu.abone, rehberDurumu.al)
}

/** Sayfa bileşeni kendi rehber anahtarını bildirir (adres yetmediğinde). */
export function useRehberAnahtari(anahtar: string | null) {
  useEffect(() => {
    rehberDurumu.ayarla({ ozelAnahtar: anahtar })
    return () => rehberDurumu.ayarla({ ozelAnahtar: null })
  }, [anahtar])
}

export const turuBaslat = (anahtar: string) => rehberDurumu.ayarla({ acikTur: anahtar })
export const turuKapat = () => rehberDurumu.ayarla({ acikTur: null })
