import { useCallback, useEffect, useState } from 'react'
import { createPortal } from 'react-dom'
import { useQuery } from '@tanstack/react-query'
import { Eye, ExternalLink, Loader2 } from 'lucide-react'
import Modal from './Modal'
import { Uyari } from './form'
import { api, hataMesaji } from '../lib/api'

/**
 * PDF belgesini sayfadan ayrılmadan gösterir. Belge her açılışta yeniden üretilir, böylece ekrandaki güncel hâliyle görünür.
 * Telefon tarayıcıları gömülü PDF göstermediği için küçük ekranda belge yeni sekmede açılır.
 */
export function BelgeGorunumu({ yol, ad, hazir }: {
  /** PDF döndüren API yolu */
  yol: string
  ad: string
  /** Belge yüklenip görüntülenebilir olduğunda çağrılır */
  hazir?: () => void
}) {
  const belge = useQuery({
    queryKey: ['belge-onizleme', yol],
    queryFn: async () => (await api.get<Blob>(yol, { responseType: 'blob' })).data,
    gcTime: 0, staleTime: 0, refetchOnWindowFocus: false, refetchOnReconnect: false, retry: 1,
  })
  const [adres, setAdres] = useState<string | null>(null)

  useEffect(() => {
    if (!belge.data) return
    const url = URL.createObjectURL(new Blob([belge.data], { type: 'application/pdf' }))
    setAdres(url)
    hazir?.()
    return () => URL.revokeObjectURL(url)
  }, [belge.data, hazir])

  return (
    <div className="min-w-0">
      <div className="mb-2 flex items-center justify-between gap-2">
        <h3 className="text-sm font-bold">{ad}</h3>
        {adres && (
          <a href={adres} target="_blank" rel="noreferrer" className="inline-flex shrink-0 items-center gap-1 text-xs font-semibold text-selcuk-mavi hover:underline">
            <ExternalLink className="h-3.5 w-3.5" /> Yeni sekmede aç
          </a>
        )}
      </div>
      {belge.isError
        ? <Uyari tur="hata">{hataMesaji(belge.error, 'Önizleme hazırlanamadı. Pencereyi kapatıp yeniden deneyin.')}</Uyari>
        : adres
          ? (
            <>
              <iframe title={ad} src={adres} className="hidden h-[60vh] w-full rounded-lg border border-slate-200 sm:block" />
              <a href={adres} target="_blank" rel="noreferrer" className="btn-ikincil w-full justify-center sm:hidden"><ExternalLink className="h-4 w-4" /> Belgeyi aç</a>
            </>
          )
          : <div role="status" className="flex h-24 items-center justify-center gap-2 rounded-lg border border-slate-200 text-sm text-selcuk-metin-soluk sm:h-[60vh]"><Loader2 className="h-5 w-5 animate-spin text-selcuk-mavi" /> Belge hazırlanıyor…</div>}
    </div>
  )
}

/** Önizleme penceresi. Düğmenin bulunduğu kartın veya tablonun içinde değil, sayfanın üstünde açılır. */
export function OnizlemePenceresi({ yol, ad, aciklama, kapat, children }: {
  yol: string
  ad: string
  aciklama: string
  kapat: () => void
  /** Pencerenin altındaki düğmeler */
  children?: React.ReactNode
}) {
  return createPortal(
    // Portal içindeki tıklamalar, düğmenin bulunduğu satırın veya kartın kendi tıklamasını tetiklemesin
    <div onClick={(e) => e.stopPropagation()}>
      <Modal cokGenis baslik={ad} aciklama={aciklama} kapat={kapat}>
        <BelgeGorunumu yol={yol} ad="Önizleme" />
        {children}
      </Modal>
    </div>,
    document.body,
  )
}

/** Yüklenmiş bir PDF dosyasını (ör. soru kitapçığı) açan göz simgeli düğme. */
export function PdfOnizleDugmesi({ yol, ad, etiket }: { yol: string; ad: string; etiket: string }) {
  const [acik, setAcik] = useState(false)
  const kapat = useCallback(() => setAcik(false), [])
  return (
    <>
      <button type="button" className="rounded p-1.5 text-slate-500 hover:bg-slate-100" title="Önizle" aria-label={etiket} onClick={() => setAcik(true)}>
        <Eye className="h-4 w-4" />
      </button>
      {acik && <OnizlemePenceresi yol={yol} ad={ad} aciklama="Yüklediğiniz dosya aşağıda görünür." kapat={kapat} />}
    </>
  )
}
