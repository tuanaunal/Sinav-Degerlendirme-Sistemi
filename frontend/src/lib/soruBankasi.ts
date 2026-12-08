/** Soru bankası tipleri (backend: SoruBankasiController). */

export interface KullanimBilgisi {
  sinavId: number
  dersId: number
  donem: string
  sinav: string
  /** Sınavın adres anahtarı ("vize", "bilesen-12") */
  yol?: string
  soruNo: number
  ogrenciSayisi: number | null
  basari: number | null
  guclik: number | null
  ayirtEdicilik: number | null
  iptal: boolean
  erisilebilir: boolean
}

export interface BankaSorusu {
  id: number
  dersKodu: string
  tur: 'CoktanSecmeli' | 'AcikUclu'
  /** Yalnızca dersin öğretim elemanlarına gösterilir; diğerlerine null */
  metin: string | null
  secenekler: { harf: string; metin: string }[] | null
  dogruCevap: string | null
  konu: string | null
  notlar: string | null
  ciktilar: string[]
  kullanimSayisi: number
  ortalamaBasari: number | null
  sonBasari: number | null
  degisim: number | null
  uyarilar: string[]
  kullanimlar: KullanimBilgisi[]
  olusturanAdi: string
  olusturmaTarihi: string
}

export interface BankaListesi {
  dersKodu: string
  dersAdi: string
  metinGorunur: boolean
  duzenleyebilir: boolean
  sorular: BankaSorusu[]
}

export interface BankaEslesmeOnerisi {
  bankaSorusuId: number
  metin: string
  ayni: boolean
  benzerlik: number
  kullanimSayisi: number
  ortalamaBasari: number | null
}

export interface SinavBankaSorusu {
  soruNo: number
  puan: number
  klasik: boolean
  iptal: boolean
  metin: string | null
  dogruCevap: string | null
  basari: number | null
  guclik: number | null
  ayirtEdicilik: number | null
  banka: BankaSorusu | null
  oneri: BankaEslesmeOnerisi | null
}

export interface SinavBankaDurumu {
  sinavId: number
  dersKodu: string
  sinav: string
  donem: string
  sorular: SinavBankaSorusu[]
}
