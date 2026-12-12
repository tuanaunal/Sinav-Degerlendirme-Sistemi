import { useEffect, useRef, useState } from 'react'
import { ChevronDown, Download, FileSpreadsheet, FileText, FileType2, Loader2 } from 'lucide-react'
import { dosyaIndir, hataMesaji } from '../lib/api'

const BICIMLER = [
  { bicim: 'pdf', ad: 'PDF', Ikon: FileType2 },
  { bicim: 'docx', ad: 'Word', Ikon: FileText },
  { bicim: 'xlsx', ad: 'Excel', Ikon: FileSpreadsheet },
] as const

/** Bölüm başlığı ve yanında o bölümü tek başına indiren düğme (PDF, Word, Excel). */
export function BolumBasligi({ ad, rapor, kisim, className = '' }: {
  ad: React.ReactNode
  /** Bölümün ait olduğu raporun API yolu */
  rapor: string
  /** Rapordaki bölümün anahtarı: başlığın küçük harfli, tireli hali (ör. soru-analizi) */
  kisim: string
  className?: string
}) {
  const [hata, setHata] = useState<string | null>(null)
  return (
    <div className={className}>
      <div className="flex items-start justify-between gap-3">
        {ad}
        <span className="yazdirma-gizle shrink-0">
          <RaporIndir baglanti yol={`${rapor}${rapor.includes('?') ? '&' : '?'}kisim=${kisim}`} etiket="İndir" dosyaAdi={kisim.replace(/-/g, '_')} onHata={setHata}
            title="Yalnızca bu bölümü indir (PDF, Word, Excel)" />
        </span>
      </div>
      {hata && <p className="mt-1 text-xs font-semibold text-red-700">{hata}</p>}
    </div>
  )
}

/**
 * Raporu PDF, Word veya Excel olarak indirir. Üç biçim de aynı veriden ve aynı üst bilgiyle (yıl, dönem, bölüm, ders, öğretim
 * elemanı, sınav türü, rapor tarihi) üretilir.
 */
export default function RaporIndir({ yol, etiket, dosyaAdi, onHata, birincil = false, baglanti = false, title, rehber }: {
  /** API yolu (ör. /sinavlar/5/analiz/rapor); sorgu dizesi içerebilir */
  yol: string
  etiket: string
  /** Uzantısız varsayılan dosya adı */
  dosyaAdi: string
  onHata: (mesaj: string | null) => void
  birincil?: boolean
  /** Bağlantı görünümünde küçük düğme */
  baglanti?: boolean
  title?: string
  /** Sayfa rehberinde vurgulanacak öğenin anahtarı */
  rehber?: string
}) {
  const [acik, setAcik] = useState(false)
  const [indiriliyor, setIndiriliyor] = useState<string | null>(null)
  const kutu = useRef<HTMLDivElement>(null)

  useEffect(() => {
    if (!acik) return
    const kapat = (e: MouseEvent) => { if (!kutu.current?.contains(e.target as Node)) setAcik(false) }
    document.addEventListener('mousedown', kapat)
    return () => document.removeEventListener('mousedown', kapat)
  }, [acik])

  const indir = async (bicim: string) => {
    setAcik(false)
    setIndiriliyor(bicim)
    onHata(null)
    try {
      await dosyaIndir(`${yol}${yol.includes('?') ? '&' : '?'}bicim=${bicim}`, `${dosyaAdi}.${bicim}`)
    } catch (e) {
      onHata(hataMesaji(e))
    } finally {
      setIndiriliyor(null)
    }
  }

  const dugme = baglanti
    ? 'inline-flex items-center gap-1 text-xs font-semibold text-selcuk-mavi hover:underline'
    : `${birincil ? 'btn-birincil' : 'btn-ikincil'} py-1.5`

  return (
    <div className="relative inline-block" ref={kutu} data-rehber={rehber}>
      <button type="button" className={dugme} title={title} onClick={() => setAcik((a) => !a)} aria-haspopup="menu" aria-expanded={acik} disabled={indiriliyor !== null}>
        {indiriliyor ? <Loader2 className={`${baglanti ? 'h-3.5 w-3.5' : 'h-4 w-4'} animate-spin`} /> : <Download className={baglanti ? 'h-3.5 w-3.5' : 'h-4 w-4'} />}
        {etiket}
        <ChevronDown className={baglanti ? 'h-3 w-3' : 'h-3.5 w-3.5'} />
      </button>
      {acik && (
        <div role="menu" className="absolute right-0 z-20 mt-1 w-36 overflow-hidden rounded-lg border border-slate-200 bg-white py-1 shadow-lg">
          {BICIMLER.map(({ bicim, ad, Ikon }) => (
            <button key={bicim} type="button" role="menuitem" onClick={() => indir(bicim)}
              className="flex w-full items-center gap-2 px-3 py-1.5 text-left text-sm text-selcuk-metin hover:bg-slate-50">
              <Ikon className="h-4 w-4 text-selcuk-metin-soluk" /> {ad}
            </button>
          ))}
        </div>
      )}
    </div>
  )
}
