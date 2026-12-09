import { useCallback, useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react'
import { Link } from 'react-router-dom'
import { ArrowLeft, ArrowRight, BookOpenCheck, Compass, X } from 'lucide-react'
import { SAYFA_REHBERLERI, type RehberAdimi } from '../../lib/rehber'
import { turuKapat } from '../../lib/rehberDurumu'

const BOSLUK = 8 // vurgulanan öğenin çevresindeki boşluk
const KART_GENISLIGI = 380

/** Hedef öğe sayfada var ve görünür mü (gizli sekmeler, yetkiye göre gösterilmeyen düğmeler atlanır) */
function hedefOge(hedef: string): HTMLElement | null {
  const ogeler = document.querySelectorAll<HTMLElement>(`[data-rehber="${hedef}"]`)
  for (const o of ogeler) if (o.getClientRects().length > 0) return o
  return null
}

/**
 * Sayfa tanıtım turu: ekran karartılır, sırayla her öğe vurgulanır ve yanında ne olduğu (başlık) ile ne işe yaradığı
 * (açıklama) gösterilir. İlk kart sayfanın kendisini tanıtır. Klavye: → / Enter ileri, ← geri, Esc kapat.
 */
export default function RehberTuru({ anahtar }: { anahtar: string }) {
  const rehber = SAYFA_REHBERLERI[anahtar]
  // Tur başladığında sayfada bulunan öğeler alınır; bulunmayanlar (ör. yetkisi olmayan düğmeler) atlanır
  const adimlar = useMemo<RehberAdimi[]>(
    () => (rehber ? rehber.adimlar.filter((a) => !a.hedef || hedefOge(a.hedef)) : []),
    [rehber],
  )
  const [sira, setSira] = useState(-1) // -1: giriş kartı
  const [kutu, setKutu] = useState<DOMRect | null>(null)
  const kartRef = useRef<HTMLDivElement>(null)
  const [kartYuksekligi, setKartYuksekligi] = useState(220)
  const adim = sira >= 0 ? adimlar[sira] : null

  const olc = useCallback(() => {
    if (!adim?.hedef) return setKutu(null)
    const o = hedefOge(adim.hedef)
    setKutu(o ? o.getBoundingClientRect() : null)
  }, [adim])

  // Adım değişince öğe ekranın ortasına kaydırılır, kaydırma bitince ölçülür
  useEffect(() => {
    if (!adim?.hedef) { setKutu(null); return }
    const o = hedefOge(adim.hedef)
    if (!o) { setKutu(null); return }
    // Ekrana sığan öğe ortalanır; uzun bölümlerin başı görünür
    o.scrollIntoView({ block: o.offsetHeight > window.innerHeight * 0.6 ? 'start' : 'center', behavior: 'smooth' })
    const zamanlayicilar = [60, 250, 500].map((ms) => window.setTimeout(olc, ms))
    return () => zamanlayicilar.forEach(clearTimeout)
  }, [adim, olc])

  useEffect(() => {
    let kare = 0
    const yenile = () => { cancelAnimationFrame(kare); kare = requestAnimationFrame(olc) }
    window.addEventListener('resize', yenile)
    window.addEventListener('scroll', yenile, true)
    return () => {
      cancelAnimationFrame(kare)
      window.removeEventListener('resize', yenile)
      window.removeEventListener('scroll', yenile, true)
    }
  }, [olc])

  useLayoutEffect(() => {
    if (kartRef.current) setKartYuksekligi(kartRef.current.offsetHeight)
  }, [sira, kutu])

  const ileri = useCallback(() => (sira < adimlar.length - 1 ? setSira(sira + 1) : turuKapat()), [sira, adimlar.length])
  const geri = useCallback(() => setSira((s) => Math.max(-1, s - 1)), [])

  useEffect(() => {
    const tus = (e: KeyboardEvent) => {
      if (e.key === 'Escape') turuKapat()
      else if (e.key === 'ArrowRight' || e.key === 'Enter') { e.preventDefault(); ileri() }
      else if (e.key === 'ArrowLeft') geri()
    }
    document.addEventListener('keydown', tus)
    return () => document.removeEventListener('keydown', tus)
  }, [ileri, geri])

  if (!rehber) return null

  // Kartın konumu: öğenin altında yer varsa altına, yoksa üstüne; ikisi de olmazsa ekranın altına
  const vw = window.innerWidth
  const vh = window.innerHeight
  const genislik = Math.min(KART_GENISLIGI, vw - 32)
  let kartStili: React.CSSProperties
  if (sira < 0 || !kutu) {
    kartStili = { left: (vw - Math.min(520, vw - 32)) / 2, top: Math.max(16, (vh - kartYuksekligi) / 2), width: Math.min(520, vw - 32) }
  } else {
    const ortadaSol = Math.min(Math.max(16, kutu.left + kutu.width / 2 - genislik / 2), vw - genislik - 16)
    const altta = kutu.bottom + BOSLUK + 12
    const ustte = kutu.top - BOSLUK - 12 - kartYuksekligi
    if (altta + kartYuksekligi < vh - 8) kartStili = { left: ortadaSol, top: altta, width: genislik }
    else if (ustte > 8) kartStili = { left: ortadaSol, top: ustte, width: genislik }
    // Ekrandan uzun bölümlerde kart sağ alt köşede durur, bölümün okunmasını engellemez
    else kartStili = { left: vw - genislik - 16, top: vh - kartYuksekligi - 16, width: genislik }
  }

  return (
    <div className="yazdirma-gizle" role="dialog" aria-modal="true" aria-label={`${rehber.baslik} rehberi`}>
      {/* Sayfaya tıklamayı engelleyen katman; vurgu yoksa ekranı karartır */}
      <div className={`fixed inset-0 z-[70] ${kutu && sira >= 0 ? '' : 'bg-[#081937]/60'}`} onClick={turuKapat} />
      {kutu && sira >= 0 && (
        <div
          className="pointer-events-none fixed z-[71] rounded-xl ring-2 ring-selcuk-altin transition-all duration-300 ease-out"
          style={{
            top: kutu.top - BOSLUK, left: kutu.left - BOSLUK, width: kutu.width + BOSLUK * 2, height: kutu.height + BOSLUK * 2,
            boxShadow: '0 0 0 9999px rgba(8, 25, 55, 0.62)',
          }}
        />
      )}

      <div ref={kartRef} style={kartStili}
        className="fixed z-[72] overflow-hidden rounded-2xl bg-white shadow-2xl ring-1 ring-black/5 transition-[top,left] duration-300 ease-out">
        {sira < 0 ? (
          <GirisKarti baslik={rehber.baslik} aciklama={rehber.aciklama} adimSayisi={adimlar.length} basla={() => (adimlar.length ? setSira(0) : turuKapat())} />
        ) : adim && (
          <>
            <div className="h-1 bg-slate-100">
              <div className="h-full bg-selcuk-altin transition-all duration-300" style={{ width: `${((sira + 1) / adimlar.length) * 100}%` }} />
            </div>
            <div className="p-5">
              <div className="flex items-start justify-between gap-3">
                <div className="text-[11px] font-bold uppercase tracking-wider text-selcuk-mavi">
                  {rehber.baslik} · {sira + 1} / {adimlar.length}
                </div>
                <button className="-mr-1 -mt-1 rounded-md p-1 text-slate-400 hover:bg-slate-100 hover:text-slate-600" onClick={turuKapat} aria-label="Turu kapat">
                  <X className="h-4 w-4" />
                </button>
              </div>
              <h3 className="mt-1.5 text-lg font-bold leading-snug text-selcuk-lacivert">{adim.baslik}</h3>
              <p className="mt-2 text-sm leading-relaxed text-selcuk-metin">{adim.aciklama}</p>
              {!kutu && adim.hedef && (
                <p className="mt-2 text-xs text-selcuk-metin-soluk">Bu öğe şu anda ekranda görünmüyor.</p>
              )}
              <div className="mt-4 flex items-center justify-between gap-2">
                <button className="text-xs font-semibold text-selcuk-metin-soluk hover:text-selcuk-metin hover:underline" onClick={turuKapat}>
                  Turu bitir
                </button>
                <div className="flex gap-2">
                  <button className="btn-ikincil px-3 py-1.5 text-sm" onClick={geri}><ArrowLeft className="h-4 w-4" /> Geri</button>
                  <button className="btn-birincil px-3 py-1.5 text-sm" onClick={ileri} autoFocus>
                    {sira === adimlar.length - 1 ? 'Bitir' : <>İleri <ArrowRight className="h-4 w-4" /></>}
                  </button>
                </div>
              </div>
            </div>
          </>
        )}
      </div>
    </div>
  )
}

function GirisKarti({ baslik, aciklama, adimSayisi, basla }: { baslik: string; aciklama: string; adimSayisi: number; basla: () => void }) {
  return (
    <div>
      <div className="flex items-center gap-3 bg-selcuk-lacivert px-6 py-5 text-white">
        <span className="flex h-11 w-11 shrink-0 items-center justify-center rounded-xl bg-selcuk-altin text-selcuk-lacivert">
          <Compass className="h-6 w-6" />
        </span>
        <div className="min-w-0">
          <div className="text-[11px] font-bold uppercase tracking-wider text-selcuk-altin">Sayfa Rehberi</div>
          <h2 className="truncate text-xl font-bold">{baslik}</h2>
        </div>
      </div>
      <div className="p-6">
        <p className="text-sm leading-relaxed text-selcuk-metin">{aciklama}</p>
        <p className="mt-3 text-xs text-selcuk-metin-soluk">
          {adimSayisi > 0
            ? `Bu turda sayfadaki ${adimSayisi} öğe sırayla vurgulanıp anlatılacak. Klavyede → ileri, ← geri, Esc kapatır.`
            : 'Bu sayfada şu anda tanıtılacak öğe görünmüyor.'}
        </p>
        <div className="mt-5 flex flex-wrap items-center justify-between gap-3">
          <Link to="/rehber" onClick={turuKapat} className="inline-flex items-center gap-1.5 text-sm font-semibold text-selcuk-mavi hover:underline">
            <BookOpenCheck className="h-4 w-4" /> Tüm sistem rehberi
          </Link>
          <div className="flex gap-2">
            <button className="btn-ikincil" onClick={turuKapat}>Kapat</button>
            <button className="btn-birincil" onClick={basla} autoFocus>{adimSayisi > 0 ? <>Turu başlat <ArrowRight className="h-4 w-4" /></> : 'Tamam'}</button>
          </div>
        </div>
      </div>
    </div>
  )
}
