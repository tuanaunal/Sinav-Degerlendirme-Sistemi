import { api } from './api'

/** Bilesen: değerlendirme planındaki kısa sınav, ödev, proje gibi bir bileşenin sınavı */
export type SinavTuru = 'Vize' | 'Final' | 'Butunleme' | 'Bilesen'
export type SinavFormati = 'CoktanSecmeli' | 'AcikUclu' | 'Karma'
export type SinavDurumu = 'Taslak' | 'Tamamlandi'

export interface SinavOzeti {
  id: number
  tur: SinavTuru
  format: SinavFormati
  durum: SinavDurumu
  tamamlananAdim: number
  guncellemeTarihi: string
  /** Adres anahtarı: "vize", "final", "butunleme" veya "bilesen-12" */
  yol: string
  /** Görünen ad: Vize, Final, Bütünleme veya bileşenin adı (ör. Kısa Sınav 1) */
  ad: string
  bilesenId: number | null
}

export interface DersKarti {
  id: number
  kod: string
  ad: string
  akademikYil: string
  donem: 'Guz' | 'Bahar'
  ogretimTuru: 'NormalOgretim' | 'IkinciOgretim'
  sinif: number
  egitmenler: string[]
  sinavlar: SinavOzeti[]
  bolum: string
  fakulte: string
  /** Kullanıcının bu dersteki görevi; dersin eğitmeni değilse null */
  gorevim: EgitmenGorevi | null
  /** Dersin dönemi: Acik, Kapali veya Arsiv (arşivde ders salt okunurdur) */
  donemDurumu: 'Acik' | 'Kapali' | 'Arsiv'
}

export type EgitmenGorevi = 'Sorumlu' | 'Yardimci'

export interface DersDetayi extends DersKarti {
  donemDegerlendirmeAcik: boolean
  /** Kullanıcı dersin eğitmeni mi? Değilse (bölüm başkanı, dekanlık) ders salt okunur gösterilir. */
  duzenleyebilir: boolean
  /** Sorumlu önce, ardından yardımcılar */
  ekip: { id: number; tamAd: string; gorev: EgitmenGorevi }[]
}

/** Ders sayfalarının kök bağlantısı: eğitmen için ders panosu, salt okunur görüntüleyen için birim panosu. */
export const dersKokYolu = (d?: { duzenleyebilir: boolean; gorevim?: EgitmenGorevi | null }) => (d && !d.duzenleyebilir && !d.gorevim ? '/birim' : '/panom')

/** Yönergedeki adlar (ara sınav = vize); dar alanlarda kısa adlar kullanılır */
export const sinavTuruAdi: Record<SinavTuru, string> = { Vize: 'Ara Sınav (Vize)', Final: 'Final', Butunleme: 'Bütünleme', Bilesen: 'Bileşen Sınavı' }
export const sinavTuruKisaAdi: Record<SinavTuru, string> = { Vize: 'Vize', Final: 'Final', Butunleme: 'Bütünleme', Bilesen: 'Bileşen' }
export const sinavFormatiAdi: Record<SinavFormati, string> = { CoktanSecmeli: 'Çoktan Seçmeli', AcikUclu: 'Açık Uçlu', Karma: 'Karma (Test + Klasik)' }

/** Adres çubuğunda kullanılan küçük harfli sınav türü: /dersler/5/sinav/vize */
export const sinavTuruYolu = (t: SinavTuru) => t.toLowerCase()
/** "bilesen-12" gibi bileşen sınavı anahtarı Bilesen türüne çözülür */
export const yoldanSinavTuru = (s?: string): SinavTuru | null =>
  s === 'vize' ? 'Vize' : s === 'final' ? 'Final' : s === 'butunleme' ? 'Butunleme' : s && /^bilesen-\d+$/.test(s) ? 'Bilesen' : null
/** Bileşen sınavı anahtarındaki bileşen numarası */
export const yoldanBilesenId = (s?: string): number | null => (s && /^bilesen-(\d+)$/.exec(s) ? Number(s.slice(8)) : null)

export const dersSorgulari = {
  yillar: () => ({
    queryKey: ['dersler', 'akademik-yillar'],
    queryFn: async () => (await api.get<{ guncel: string; yillar: string[] }>('/dersler/akademik-yillar')).data,
  }),
  liste: (akademikYil: string) => ({
    queryKey: ['dersler', 'liste', akademikYil],
    queryFn: async () => (await api.get<DersKarti[]>('/dersler', { params: { akademikYil } })).data,
  }),
  detay: (id: number) => ({
    queryKey: ['dersler', 'detay', id],
    queryFn: async () => (await api.get<DersDetayi>(`/dersler/${id}`)).data,
  }),
}
