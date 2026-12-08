import { useState } from 'react'
import { isAxiosError } from 'axios'
import { Loader2, Upload } from 'lucide-react'
import Modal from './Modal'
import { Uyari } from './form'
import { GerekceAlani } from './NotGecmisi'
import { hataMesaji } from '../lib/api'
import { gerekceGecerli } from '../lib/notGecmisi'
import { puanYaz } from '../lib/sinav'

export interface NotDosyasiOnayiYaniti {
  mesaj: string
  gerekceGerekli: boolean
  degisiklikler: { sonucId: number; ogrenciNo: string; adSoyad: string; eskiToplam: number | null; yeniToplam: number | null; sorular: string[] }[]
}

/** Not dosyası yeniden yüklenince sunucu puan değişikliklerini 409 ile döndürür; bu durumda değişiklik listesini verir. */
export function notDosyasiOnayi(hata: unknown): NotDosyasiOnayiYaniti | null {
  if (isAxiosError(hata) && hata.response?.status === 409 && (hata.response.data as NotDosyasiOnayiYaniti)?.gerekceGerekli)
    return hata.response.data as NotDosyasiOnayiYaniti
  return null
}

/**
 * Notlar girildikten sonra yapılan bir değişikliğin (not dosyasının yeniden yüklenmesi, cevap anahtarının değişmesi, eşleştirmenin
 * değişmesi) değiştirdiği puanları gösterir ve gerekçe ister. Yönerge: öğretim elemanı
 * sonradan değiştirdiği bir not için değişikliğin nedenini yazar.
 */
export default function NotDosyasiOnayPenceresi({ onay, gonder, bekliyor, hata, kapat }: {
  onay: NotDosyasiOnayiYaniti
  gonder: (gerekce: string) => void
  bekliyor: boolean
  hata: unknown
  kapat: () => void
}) {
  const [gerekce, setGerekce] = useState('')
  const tekrarHata = hata && !notDosyasiOnayi(hata) ? hataMesaji(hata) : null
  return (
    <Modal baslik="Notlar değişiyor" aciklama={onay.mesaj} kapat={kapat}>
      <div className="space-y-4">
        <div className="max-h-64 overflow-y-auto rounded-lg border border-slate-200">
          <table className="w-full text-xs">
            <thead className="sticky top-0 bg-slate-50 text-left text-selcuk-metin-soluk">
              <tr><th className="px-3 py-1.5">Öğrenci</th><th className="px-3 py-1.5">Toplam</th><th className="px-3 py-1.5">Değişen sorular</th></tr>
            </thead>
            <tbody>
              {onay.degisiklikler.map((d) => (
                <tr key={d.sonucId} className="border-t border-slate-100 align-top">
                  <td className="px-3 py-1.5"><span className="font-mono">{d.ogrenciNo}</span><div className="font-semibold">{d.adSoyad}</div></td>
                  <td className="whitespace-nowrap px-3 py-1.5">{d.eskiToplam === null ? 'girmedi' : puanYaz(d.eskiToplam)} → <b>{d.yeniToplam === null ? 'girmedi' : puanYaz(d.yeniToplam)}</b></td>
                  <td className="px-3 py-1.5">{d.sorular.join(', ')}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <GerekceAlani deger={gerekce} degistir={setGerekce} ornek="Ör. İtiraz komisyonu kararıyla 3. soru yeniden puanlandı" />
        {tekrarHata && <Uyari tur="hata">{tekrarHata}</Uyari>}
        <div className="flex justify-end gap-2">
          <button className="btn-ikincil" onClick={kapat}>Vazgeç</button>
          <button className="btn-birincil" disabled={bekliyor || !gerekceGecerli(gerekce)} onClick={() => gonder(gerekce.trim())}>
            {bekliyor ? <Loader2 className="h-4 w-4 animate-spin" /> : <Upload className="h-4 w-4" />} Gerekçeyle Kaydet
          </button>
        </div>
      </div>
    </Modal>
  )
}
