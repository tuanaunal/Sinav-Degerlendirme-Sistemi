import { useMemo } from 'react'
import { alanBilgisi, type OptikAlanKonumu } from '../lib/optikSablon'

/**
 * Optik dosyasının bir satırını, şablondaki alanlara göre renklendirerek gösterir. Üstteki cetvel 1'den başlayan
 * konumları gösterir (her 10 karakterde numara, her 5'te çizgi). Hücreler karakterlerle aynı genişliktedir.
 */
export default function OptikSatirGorunumu({ satir, alanlar }: { satir: string; alanlar: OptikAlanKonumu[] }) {
  const karakterAlani = useMemo(
    () =>
      [...satir].map((_, i) => {
        const konum = i + 1
        return alanlar.find((x) => konum >= x.baslangic && (x.bitis === null || konum <= x.bitis))?.alan
      }),
    [satir, alanlar],
  )
  const karakterler = [...satir]

  return (
    <div className="overflow-x-auto rounded-lg bg-slate-900 p-3">
      <div className="w-max font-mono text-sm leading-6">
        <div className="flex h-4 leading-4 text-slate-400">
          {karakterler.map((_, i) => (
            <span key={i} className="relative inline-block w-[1.1ch]">
              {((i + 1) % 10 === 0 || i === 0) && <span className="absolute bottom-0 left-0 text-[10px]">{i + 1}</span>}
            </span>
          ))}
        </div>
        <div className="flex h-2">
          {karakterler.map((_, i) => (
            <span key={i} className={`inline-block w-[1.1ch] ${(i + 1) % 5 === 0 || i === 0 ? 'border-l border-slate-500' : ''}`} />
          ))}
        </div>
        <div className="flex">
          {karakterler.map((c, i) => {
            const alan = karakterAlani[i]
            return (
              <span key={i} title={`${i + 1}. karakter${alan ? ` · ${alanBilgisi[alan].ad}` : ''}`}
                className={`inline-block w-[1.1ch] text-center ${alan ? alanBilgisi[alan].renk : 'text-slate-500'}`}>
                {c === ' ' ? ' ' : c}
              </span>
            )
          })}
        </div>
      </div>
    </div>
  )
}

/** Renklerin hangi alana ait olduğunu gösteren küçük açıklama satırı. */
export function OptikAlanAciklamasi({ alanlar }: { alanlar: OptikAlanKonumu[] }) {
  return (
    <div className="flex flex-wrap gap-x-4 gap-y-1 text-xs text-selcuk-metin-soluk">
      {[...alanlar].sort((a, b) => a.baslangic - b.baslangic).map((a) => (
        <span key={a.alan} className="inline-flex items-center gap-1.5">
          <span className={`h-2 w-2 rounded-full ${alanBilgisi[a.alan].nokta}`} />
          {alanBilgisi[a.alan].ad} <span className="font-mono">{a.baslangic}–{a.bitis ?? 'son'}</span>
        </span>
      ))}
    </div>
  )
}
