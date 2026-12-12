import { Link } from 'react-router-dom'
import { AlertTriangle, CheckCircle2 } from 'lucide-react'
import { OranCubugu } from './grafikler'
import { BolumBasligi } from './RaporIndir'

export interface ProgramCiktisiAnalizi {
  siraNo: number
  aciklama: string
  basariOrani: number | null
  hedefAltinda: boolean
  katkilar: { ogrenmeCiktisiNo: number; duzey: number; basari: number | null }[]
  /** Kural sürümündeki program çıktısı eşiği (%) */
  esik: number
}

const yuzde = (v: number) => `%${v.toLocaleString('tr-TR', { minimumFractionDigits: 1, maximumFractionDigits: 1 })}`

/**
 * Program çıktısı başarısı: her program çıktısına katkı veren öğrenme çıktıları (katkı düzeyi ve başarısıyla) ve
 * katkıyla ağırlıklı başarı. Kural sürümündeki eşiğin altındakiler işaretlenir. Sınav analizi ve dönem raporu ortak kullanır.
 */
export default function ProgramCiktisiBasarisi({ pcler, dersId, donem, rapor }: { rapor: string; pcler: ProgramCiktisiAnalizi[]; dersId: number; donem?: boolean }) {
  const olculen = pcler.filter((p) => p.basariOrani !== null)
  const altinda = olculen.filter((p) => p.hedefAltinda)
  const esik = pcler[0]?.esik ?? 50

  return (
    <section data-rehber="analiz-program-ciktilari" className="kart mt-5 p-5">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="grow">
          {pcler.length > 0 ? <BolumBasligi rapor={rapor} kisim="program-ciktilari" ad={<h2 className="font-bold">Program Çıktısı Başarısı</h2>} /> : <h2 className="font-bold">Program Çıktısı Başarısı</h2>}
          <p className="mt-0.5 max-w-3xl text-xs text-selcuk-metin-soluk">
            Katkı veren öğrenme çıktılarının {donem ? 'dönem başarılarının' : 'bu sınavdaki başarı oranlarının'} Bologna katkı düzeyiyle
            ağırlıklı ortalaması. Hedef %{esik} (notlandırma kurallarında ayarlanır).
          </p>
        </div>
        {olculen.length > 0 && (
          altinda.length === 0 ? (
            <span className="inline-flex items-center gap-1 rounded-full bg-emerald-100 px-2.5 py-1 text-xs font-semibold text-emerald-800">
              <CheckCircle2 className="h-3.5 w-3.5" /> Ölçülen tüm çıktılarda hedefe ulaşıldı
            </span>
          ) : (
            <span className="inline-flex items-center gap-1 rounded-full bg-red-100 px-2.5 py-1 text-xs font-semibold text-red-800">
              <AlertTriangle className="h-3.5 w-3.5" /> {altinda.map((p) => `PÇ${p.siraNo}`).join(', ')} hedefin altında
            </span>
          )
        )}
      </div>

      {pcler.length === 0 ? (
        <p className="mt-3 text-sm text-selcuk-metin-soluk">
          Bu dersin öğrenme çıktıları için program çıktısı katkı düzeyleri girilmemiş.{' '}
          <Link to={`/dersler/${dersId}/bologna`} className="font-semibold text-selcuk-mavi hover:underline">Bologna Bilgileri</Link>{' '}
          ekranından girildiğinde program çıktısı başarısı burada hesaplanır.
        </p>
      ) : (
        <div className="mt-3 overflow-x-auto">
          <table className="w-full min-w-[720px] text-left text-sm">
            <thead className="text-xs text-selcuk-metin-soluk">
              <tr className="border-b border-slate-200">
                <th className="py-2 pr-3">#</th>
                <th className="py-2 pr-3">Program Çıktısı</th>
                <th className="py-2 pr-3">Katkı Veren Öğrenme Çıktıları</th>
                <th className="w-48 py-2">Başarı</th>
              </tr>
            </thead>
            <tbody>
              {pcler.map((p) => (
                <tr key={p.siraNo} className={`border-b border-slate-100 align-top last:border-0 ${p.hedefAltinda ? 'bg-red-50/50' : ''}`}>
                  <td className="py-3 pr-3 font-semibold">PÇ{p.siraNo}</td>
                  <td className="py-3 pr-3">{p.aciklama}</td>
                  <td className="py-3 pr-3">
                    <div className="flex flex-wrap gap-1">
                      {p.katkilar.map((k) => (
                        <span key={k.ogrenmeCiktisiNo} title={`Katkı düzeyi ${k.duzey}`}
                          className={`whitespace-nowrap rounded px-1.5 py-0.5 text-xs ${k.basari === null ? 'bg-slate-50 text-slate-400' : 'bg-slate-100'}`}>
                          <b>ÖÇ{k.ogrenmeCiktisiNo}</b> · {k.duzey} · {k.basari === null ? 'ölçülmedi' : yuzde(k.basari)}
                        </span>
                      ))}
                    </div>
                  </td>
                  <td className="py-3">{p.basariOrani === null ? <span className="text-xs text-selcuk-metin-soluk">Ölçülmedi</span> : <OranCubugu yuzde={p.basariOrani} />}</td>
                </tr>
              ))}
            </tbody>
          </table>
          <p className="mt-2 text-xs text-selcuk-metin-soluk">Rozetlerde: öğrenme çıktısı · katkı düzeyi (1-5) · başarı.</p>
        </div>
      )}
    </section>
  )
}
