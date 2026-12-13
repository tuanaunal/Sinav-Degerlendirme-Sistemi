import { useEffect, useRef, useState } from 'react'
import { Link, useLocation } from 'react-router-dom'
import { BookOpenCheck, Compass, HelpCircle, X } from 'lucide-react'
import { SAYFA_REHBERLERI, rehberAnahtari } from '../../lib/rehber'
import { turuBaslat, turuKapat, useRehberDurumu } from '../../lib/rehberDurumu'
import RehberTuru from './RehberTuru'

const GORULEN_ANAHTARI = 'sds-rehber-gorulen'

function gorulenler(): string[] {
  try { return JSON.parse(localStorage.getItem(GORULEN_ANAHTARI) ?? '[]') } catch { return [] }
}
function gorulduIsaretle(anahtar: string) {
  try { localStorage.setItem(GORULEN_ANAHTARI, JSON.stringify([...new Set([...gorulenler(), anahtar])])) } catch { /* depolama kapalı */ }
}

/**
 * Üst bardaki "Rehber" düğmesi: bu sayfanın tanıtım turunu başlatır veya tüm sistem rehberini açar.
 * Kullanıcı bir sayfayı ilk kez açtığında sağ altta turu öneren küçük bir kart görünür.
 */
export default function RehberDugmesi() {
  const { pathname } = useLocation()
  const { ozelAnahtar, acikTur } = useRehberDurumu()
  const anahtar = ozelAnahtar ?? rehberAnahtari(pathname)
  const rehber = anahtar ? SAYFA_REHBERLERI[anahtar] : undefined
  const [menu, setMenu] = useState(false)
  const [oneri, setOneri] = useState(false)
  const kap = useRef<HTMLDivElement>(null)

  // Sayfa değişince açık tur kapanır; ilk kez görülen sayfada öneri kartı gösterilir
  useEffect(() => {
    turuKapat()
    setOneri(false)
    if (!anahtar || !SAYFA_REHBERLERI[anahtar] || gorulenler().includes(anahtar)) return
    const z = window.setTimeout(() => setOneri(true), 900)
    return () => clearTimeout(z)
  }, [anahtar])

  useEffect(() => {
    if (!menu) return
    const tikla = (e: MouseEvent) => { if (!kap.current?.contains(e.target as Node)) setMenu(false) }
    document.addEventListener('mousedown', tikla)
    return () => document.removeEventListener('mousedown', tikla)
  }, [menu])

  const baslat = () => {
    if (!anahtar) return
    gorulduIsaretle(anahtar)
    setOneri(false)
    setMenu(false)
    turuBaslat(anahtar)
  }
  const oneriKapat = () => { if (anahtar) gorulduIsaretle(anahtar); setOneri(false) }

  return (
    <>
      <div ref={kap} className="relative yazdirma-gizle">
        <button data-rehber="rehber-dugmesi" type="button" onClick={() => setMenu((m) => !m)} aria-label="Rehber" aria-haspopup="menu" aria-expanded={menu}
          className="inline-flex items-center gap-1.5 rounded-lg border border-white/25 px-2.5 py-1.5 text-sm font-semibold text-white hover:bg-white/10 focus:outline-none focus:ring-2 focus:ring-selcuk-altin/60">
          <HelpCircle className="h-4 w-4 text-selcuk-altin" />
          <span className="hidden sm:inline">Rehber</span>
        </button>
        {menu && (
          <div role="menu" className="absolute right-0 top-full z-50 mt-2 w-72 overflow-hidden rounded-xl bg-white text-selcuk-metin shadow-xl ring-1 ring-black/5">
            <button role="menuitem" disabled={!rehber} onClick={baslat}
              className="flex w-full items-start gap-3 px-4 py-3 text-left hover:bg-selcuk-zemin disabled:cursor-not-allowed disabled:opacity-50">
              <Compass className="mt-0.5 h-5 w-5 shrink-0 text-selcuk-mavi" />
              <span>
                <span className="block text-sm font-semibold">Bu sayfayı tanıt</span>
                <span className="block text-xs text-selcuk-metin-soluk">{rehber ? `${rehber.baslik}: öğeler sırayla anlatılır` : 'Bu sayfa için tur yok'}</span>
              </span>
            </button>
            <Link role="menuitem" to="/rehber" onClick={() => setMenu(false)} className="flex items-start gap-3 border-t border-slate-100 px-4 py-3 hover:bg-selcuk-zemin">
              <BookOpenCheck className="mt-0.5 h-5 w-5 shrink-0 text-selcuk-mavi" />
              <span>
                <span className="block text-sm font-semibold">Sistem Rehberi</span>
                <span className="block text-xs text-selcuk-metin-soluk">Dört rolün tüm ekranları ve düğmeleri</span>
              </span>
            </Link>
          </div>
        )}
      </div>

      {oneri && rehber && !acikTur && (
        <div className="yazdirma-gizle fixed bottom-5 right-5 z-30 w-[calc(100vw-40px)] max-w-sm rounded-2xl bg-white p-4 shadow-2xl ring-1 ring-black/5" role="status">
          <div className="flex items-start gap-3">
            <span className="flex h-10 w-10 shrink-0 items-center justify-center rounded-xl bg-selcuk-lacivert text-selcuk-altin">
              <Compass className="h-5 w-5" />
            </span>
            <div className="min-w-0 flex-1">
              <div className="text-sm font-bold text-selcuk-lacivert">{rehber.baslik} sayfasına hoş geldiniz</div>
              <p className="mt-0.5 text-xs leading-relaxed text-selcuk-metin-soluk">Sayfadaki her bölümün ve düğmenin ne işe yaradığını kısa bir turla gösterelim.</p>
              <div className="mt-3 flex gap-2">
                <button className="btn-birincil px-3 py-1.5 text-xs" onClick={baslat}>Turu başlat</button>
                <button className="btn-ikincil px-3 py-1.5 text-xs" onClick={oneriKapat}>Şimdi değil</button>
              </div>
            </div>
            <button className="rounded-md p-1 text-slate-400 hover:bg-slate-100" onClick={oneriKapat} aria-label="Kapat"><X className="h-4 w-4" /></button>
          </div>
        </div>
      )}

      {acikTur && SAYFA_REHBERLERI[acikTur] && <RehberTuru key={acikTur} anahtar={acikTur} />}
    </>
  )
}
