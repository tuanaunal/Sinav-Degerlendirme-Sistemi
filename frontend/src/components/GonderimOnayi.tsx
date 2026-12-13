import { useEffect, useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { AlertTriangle, CheckCircle2, ExternalLink, Loader2, Send } from 'lucide-react'
import Modal from './Modal'
import { Uyari } from './form'
import { api, hataMesaji } from '../lib/api'

interface KontrolSatiri { ad: string; uyari: boolean; aciklama: string }

/**
 * Raporu göndermeden önceki son adım: bölüm başkanlığına gidecek raporun önizlemesi, otomatik kontroller ve öğretim elemanının
 * "inceledim, onaylıyorum" beyanı. Beyan işaretlenmeden gönder düğmesi açılmaz; sunucu da beyansız gönderimi reddeder.
 */
export default function GonderimOnayi({ tur, id, yol, raporAdi, not, setNot, gonderiliyor, hata, gonder, kapat }: {
  tur: 'sinav' | 'donem'
  id: number
  /** Gönderim API yolu */
  yol: string
  raporAdi: string
  not: string
  setNot: (n: string) => void
  gonderiliyor: boolean
  hata: string | null
  gonder: () => void
  kapat: () => void
}) {
  const raporYolu = tur === 'sinav' ? `/sinavlar/${id}/analiz/rapor` : `/dersler/${id}/donem/rapor`
  // Pencere her açıldığında güncel hâli okunur
  const kontrol = useQuery({ queryKey: ['rapor-gonderimi', tur, id, 'kontrol'], queryFn: async () => (await api.get<KontrolSatiri[]>(`${yol}/kontrol`)).data, gcTime: 0, staleTime: 0 })
  const belge = useQuery({
    queryKey: ['rapor-gonderimi', tur, id, 'onizleme'],
    queryFn: async () => (await api.get<Blob>(`${raporYolu}?bicim=pdf`, { responseType: 'blob' })).data,
    gcTime: 0, staleTime: 0, refetchOnWindowFocus: false, retry: 1,
  })
  const [adres, setAdres] = useState<string | null>(null)
  const [inceledim, setInceledim] = useState(false)

  useEffect(() => {
    if (!belge.data) return
    const url = URL.createObjectURL(new Blob([belge.data], { type: 'application/pdf' }))
    setAdres(url)
    return () => URL.revokeObjectURL(url)
  }, [belge.data])

  const uyarilar = (kontrol.data ?? []).filter((k) => k.uyari).length

  return (
    <Modal cokGenis baslik="Raporu İncele ve Gönder" kapat={kapat}
      aciklama={`${raporAdi} aşağıdaki hâliyle bölüm başkanlığına gidecek. Düzeltme gerekiyorsa pencereyi kapatıp düzeltin; siz gönderene kadar bölüm başkanı ve dekanlık raporu göremez.`}>
      <div className="grid grid-cols-1 gap-5 lg:grid-cols-[minmax(0,3fr)_minmax(0,2fr)]">
        <div className="min-w-0">
          <div className="mb-2 flex items-center justify-between gap-2">
            <h3 className="text-sm font-bold">Rapor önizlemesi</h3>
            {adres && (
              <a href={adres} target="_blank" rel="noreferrer" className="inline-flex items-center gap-1 text-xs font-semibold text-selcuk-mavi hover:underline">
                <ExternalLink className="h-3.5 w-3.5" /> Yeni sekmede aç
              </a>
            )}
          </div>
          {belge.isError
            ? <Uyari tur="hata">Rapor önizlemesi hazırlanamadı. Pencereyi kapatıp yeniden deneyin.</Uyari>
            : adres
              ? (
                <>
                  <iframe title="Rapor önizlemesi" src={adres} className="hidden h-[60vh] w-full rounded-lg border border-slate-200 sm:block" />
                  <a href={adres} target="_blank" rel="noreferrer" className="btn-ikincil w-full justify-center sm:hidden"><ExternalLink className="h-4 w-4" /> Raporu aç</a>
                </>
              )
              : <div className="flex h-24 items-center justify-center gap-2 rounded-lg border border-slate-200 text-sm text-selcuk-metin-soluk sm:h-[60vh]"><Loader2 className="h-5 w-5 animate-spin text-selcuk-mavi" /> Rapor hazırlanıyor…</div>}
        </div>

        <div className="min-w-0 space-y-4">
          <div>
            <h3 className="mb-2 text-sm font-bold">
              Otomatik kontroller
              {kontrol.data && <span className="ml-2 text-xs font-normal text-selcuk-metin-soluk">{uyarilar === 0 ? 'eksik bulunmadı' : `${uyarilar} noktaya bakmanız önerilir`}</span>}
            </h3>
            {kontrol.isLoading && <Loader2 className="h-5 w-5 animate-spin text-selcuk-mavi" />}
            {kontrol.isError && <Uyari tur="hata">{hataMesaji(kontrol.error)}</Uyari>}
            <ul className="space-y-2">
              {kontrol.data?.map((k) => (
                <li key={k.ad} className={`flex gap-2 rounded-lg border p-2.5 text-sm ${k.uyari ? 'border-amber-300 bg-amber-50/60' : 'border-slate-200'}`}>
                  {k.uyari ? <AlertTriangle aria-label="Uyarı" className="mt-0.5 h-4 w-4 shrink-0 text-amber-700" /> : <CheckCircle2 aria-label="Tamam" className="mt-0.5 h-4 w-4 shrink-0 text-emerald-700" />}
                  <div className="min-w-0 break-words"><span className="font-semibold">{k.ad}</span><div className="text-xs text-selcuk-metin-soluk">{k.aciklama}</div></div>
                </li>
              ))}
            </ul>
          </div>

          <label className="block text-sm font-semibold">
            Bölüm başkanına not (isteğe bağlı)
            <textarea rows={2} value={not} onChange={(e) => setNot(e.target.value)} maxLength={1000}
              className="mt-1.5 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm font-normal focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20" />
          </label>

          <label className={`flex items-start gap-2 rounded-lg border p-3 text-sm ${adres ? 'cursor-pointer border-selcuk-mavi/40 bg-blue-50/50' : 'border-slate-200 text-selcuk-metin-soluk'}`}>
            <input type="checkbox" className="mt-0.5 h-4 w-4 shrink-0" checked={inceledim} disabled={!adres} onChange={(e) => setInceledim(e.target.checked)} />
            <span>
              <b>Raporu inceledim, bu hâliyle onaylıyorum.</b>
              <span className="block text-xs text-selcuk-metin-soluk">Gönderildikten sonra içerik kilitlenir; değişiklik için gönderimi geri çekmeniz gerekir.</span>
            </span>
          </label>

          {hata && <Uyari tur="hata">{hata}</Uyari>}
          <div className="flex justify-end gap-2">
            <button className="btn-ikincil" onClick={kapat}>Vazgeç</button>
            <button className="btn-birincil" disabled={!inceledim || gonderiliyor} onClick={gonder}>
              {gonderiliyor ? <Loader2 className="h-4 w-4 animate-spin" /> : <Send className="h-4 w-4" />} Bölüm Başkanlığına Gönder
            </button>
          </div>
        </div>
      </div>
    </Modal>
  )
}
