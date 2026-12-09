import { Fragment, useMemo, useState } from 'react'
import { AlertTriangle, ChevronDown, ChevronRight, KeyRound, Search } from 'lucide-react'
import OptikSatirGorunumu, { OptikAlanAciklamasi } from '../../../components/OptikSatirGorunumu'
import type { OptikAlanKonumu } from '../../../lib/optikSablon'
import type { OptikSatir } from '../../../lib/sinav'

/** Bir kağıtta öğretim üyesinin dikkatine sunulan durumlar (kaydı engellemez; eşleştirme adımında çözülür). */
function kagitSorunlari(s: OptikSatir, beklenenTur: string): string[] {
  if (s.cevapAnahtariMi) return []
  const sorunlar: string[] = []
  if (s.ogrenciNo.length === 0) sorunlar.push('Numara boş')
  else if (!/^\d+$/.test(s.ogrenciNo)) sorunlar.push('Numarada okunamayan hane')
  if (!s.kitapcik) sorunlar.push('Kitapçık boş/geçersiz')
  // Bileşen sınavlarında (beklenen tür boş) optikteki sınav türü kodu denetlenmez
  if (beklenenTur && s.sinavTuru && s.sinavTuru !== beklenenTur) sorunlar.push(`Sınav türü ${s.sinavTuru}`)
  if (s.adSoyad.trim().length === 0) sorunlar.push('Ad boş')
  return sorunlar
}

/** Cevap metni: boş bırakılan soru ␣, birden fazla işaretleme * olarak; her 5 soruda bir boşluk. */
function Cevaplar({ metin, soruSayisi }: { metin: string; soruSayisi: number }) {
  const harfler = [...metin.padEnd(soruSayisi, ' ').slice(0, soruSayisi)]
  return (
    <span className="whitespace-nowrap font-mono text-xs tracking-wide">
      {harfler.map((c, i) => (
        <Fragment key={i}>
          {i > 0 && i % 5 === 0 && <span className="inline-block w-1.5" />}
          <span className={c === ' ' ? 'text-slate-300' : c === '*' ? 'font-bold text-amber-600' : ''}>{c === ' ' ? '␣' : c}</span>
        </Fragment>
      ))}
    </span>
  )
}

/**
 * 1. adımda, dosyalar kaydedilmeden önce optik dosyasından okunan kağıtlar. Öğretim üyesi seçtiği şablonun doğru olduğunu
 * ve sorunlu kağıtları burada görür; bir satıra tıklayınca ham satır şablonun renkleriyle açılır.
 */
export default function OkunanKagitlar({
  satirlar,
  hamSatirlar,
  alanlar,
  soruSayisi,
  beklenenTur,
}: {
  satirlar: OptikSatir[]
  hamSatirlar: string[]
  alanlar: OptikAlanKonumu[]
  soruSayisi: number
  beklenenTur: string
}) {
  const [acik, setAcik] = useState(true)
  const [yalnizSorunlu, setYalnizSorunlu] = useState(false)
  const [arama, setArama] = useState('')
  const [secili, setSecili] = useState<number | null>(null)

  const satirlarVeSorunlar = useMemo(
    () => satirlar.map((s) => ({ s, sorunlar: kagitSorunlari(s, beklenenTur) })),
    [satirlar, beklenenTur],
  )
  const sorunluSayisi = satirlarVeSorunlar.filter((x) => x.sorunlar.length > 0).length
  const anahtar = arama.trim().toLocaleUpperCase('tr')
  const gosterilen = satirlarVeSorunlar.filter(
    ({ s, sorunlar }) =>
      (!yalnizSorunlu || sorunlar.length > 0) &&
      (anahtar === '' || s.ogrenciNo.includes(anahtar) || s.adSoyad.toLocaleUpperCase('tr').includes(anahtar)),
  )

  return (
    <div data-rehber="sinav1-okunan" className="mt-5 rounded-xl border border-slate-200">
      <button className="flex w-full items-center gap-2 px-4 py-3 text-left" onClick={() => setAcik((a) => !a)} aria-expanded={acik}>
        {acik ? <ChevronDown className="h-4 w-4" /> : <ChevronRight className="h-4 w-4" />}
        <span className="font-semibold">Okunan Kağıtlar</span>
        <span className="text-sm text-selcuk-metin-soluk">({satirlar.length} satır)</span>
        {sorunluSayisi > 0 ? (
          <span className="ml-auto inline-flex items-center gap-1 rounded-full bg-amber-100 px-2.5 py-0.5 text-xs font-semibold text-amber-800">
            <AlertTriangle className="h-3.5 w-3.5" /> {sorunluSayisi} kağıt kontrol edilmeli
          </span>
        ) : (
          <span className="ml-auto rounded-full bg-emerald-100 px-2.5 py-0.5 text-xs font-semibold text-emerald-800">Sorunlu kağıt yok</span>
        )}
      </button>

      {acik && (
        <div className="border-t border-slate-100 p-4">
          <p className="text-sm text-selcuk-metin-soluk">
            Kaydetmeden önce dosyanın doğru okunduğunu kontrol edin: numaralar, adlar ve cevaplar kendi sütununda görünmelidir.
            Bir satıra tıklayınca dosyadaki hâli şablonun renkleriyle açılır. İşaretli kağıtlar kaydı engellemez; numarası okunamayanlar
            3. adımda (Veri Eşleştirme) eşleştirilir.
          </p>

          <div className="mt-3 flex flex-wrap items-center gap-3">
            <label className="relative min-w-[220px] flex-1">
              <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
              <input
                className="w-full rounded-lg border border-slate-300 bg-white py-2 pl-9 pr-3 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20"
                placeholder="Numara veya ad ara"
                value={arama}
                onChange={(e) => setArama(e.target.value)}
                aria-label="Kağıtlarda ara"
              />
            </label>
            <label className="flex items-center gap-2 text-sm">
              <input type="checkbox" className="h-4 w-4 accent-selcuk-mavi" checked={yalnizSorunlu} disabled={sorunluSayisi === 0}
                onChange={(e) => setYalnizSorunlu(e.target.checked)} />
              Yalnızca kontrol edilmesi gerekenler ({sorunluSayisi})
            </label>
          </div>

          <div className="mt-3 max-h-[420px] overflow-auto rounded-lg border border-slate-200">
            <table className="w-full text-sm">
              <thead className="sticky top-0 z-10 bg-slate-50 text-left text-xs font-semibold text-selcuk-metin-soluk">
                <tr>
                  <th className="px-3 py-2">Satır</th>
                  <th className="px-3 py-2">Numara</th>
                  <th className="px-3 py-2">Ad Soyad</th>
                  <th className="px-3 py-2 text-center">Kitapçık</th>
                  <th className="px-3 py-2 text-center">Tür</th>
                  <th className="px-3 py-2">Durum</th>
                  <th className="px-3 py-2">Cevaplar</th>
                </tr>
              </thead>
              <tbody>
                {gosterilen.map(({ s, sorunlar }) => {
                  const ham = hamSatirlar[s.satirNo - 1]
                  return (
                    <Fragment key={s.satirNo}>
                      <tr
                        className={`cursor-pointer border-t border-slate-100 hover:bg-selcuk-zemin ${
                          secili === s.satirNo ? 'bg-selcuk-mavi/5' : sorunlar.length ? 'bg-amber-50/50' : s.cevapAnahtariMi ? 'bg-blue-50/50' : ''
                        }`}
                        onClick={() => setSecili((x) => (x === s.satirNo ? null : s.satirNo))}
                        aria-expanded={secili === s.satirNo}
                      >
                        <td className="px-3 py-1.5 text-xs text-selcuk-metin-soluk">{s.satirNo}</td>
                        <td className="px-3 py-1.5 font-mono">{s.ogrenciNo || <span className="text-slate-400">—</span>}</td>
                        <td className="px-3 py-1.5">{s.adSoyad || <span className="text-slate-400">—</span>}</td>
                        <td className="px-3 py-1.5 text-center font-semibold">{s.kitapcik ?? <span className="text-slate-400">—</span>}</td>
                        <td className="px-3 py-1.5 text-center">{s.sinavTuru ?? <span className="text-slate-400">—</span>}</td>
                        <td className="px-3 py-1.5">
                          <div className="flex flex-wrap gap-1">
                            {s.cevapAnahtariMi && (
                              <span className="inline-flex items-center gap-1 whitespace-nowrap rounded-full bg-blue-100 px-2 py-0.5 text-[11px] font-semibold text-blue-800">
                                <KeyRound className="h-3 w-3" /> Cevap anahtarı
                              </span>
                            )}
                            {sorunlar.map((x) => (
                              <span key={x} className="whitespace-nowrap rounded-full bg-amber-100 px-2 py-0.5 text-[11px] font-semibold text-amber-800">{x}</span>
                            ))}
                          </div>
                        </td>
                        <td className="px-3 py-1.5"><Cevaplar metin={s.cevaplar} soruSayisi={soruSayisi} /></td>
                      </tr>
                      {secili === s.satirNo && ham !== undefined && (
                        <tr className="bg-selcuk-zemin/70">
                          <td colSpan={7} className="space-y-2 px-3 py-3">
                            <OptikSatirGorunumu satir={ham} alanlar={alanlar} />
                            <OptikAlanAciklamasi alanlar={alanlar} />
                          </td>
                        </tr>
                      )}
                    </Fragment>
                  )
                })}
                {gosterilen.length === 0 && (
                  <tr><td colSpan={7} className="px-3 py-6 text-center text-sm text-selcuk-metin-soluk">Aramaya uyan kağıt yok.</td></tr>
                )}
              </tbody>
            </table>
          </div>
          <p className="mt-2 text-xs text-selcuk-metin-soluk">␣ boş bırakılan soru · <b className="text-amber-600">*</b> birden fazla işaretleme</p>
        </div>
      )}
    </div>
  )
}
