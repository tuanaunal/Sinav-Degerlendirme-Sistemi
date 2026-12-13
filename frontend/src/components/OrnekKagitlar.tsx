import { useState } from 'react'
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ChevronDown, ChevronUp, Loader2 } from 'lucide-react'
import RaporIndir from './RaporIndir'
import { Uyari } from './form'
import { api, hataMesaji } from '../lib/api'
import { puanYaz } from '../lib/sinav'

interface KagitSorusu { soruNo: number; verilen: string | null; dogruCevap: string | null; dogruMu: boolean | null; puan: number; maksPuan: number }
interface Kagit {
  sonucId: number; ogrenciNo: string; adSoyad: string; kitapcik: string | null
  hamPuan: number; duzeltilmisPuan: number | null; harfNotu: string | null; eklemeler: number; sorular: KagitSorusu[]
}
interface Grup { duzey: 'Yuksek' | 'Orta' | 'Dusuk'; ad: string; kural: string; kagitlar: Kagit[] }
interface OrnekKagitlarYaniti { istenen: number; sayi: number; giren: number; medyan: number; maksimumPuan: number; kimlikGizli: boolean; gruplar: Grup[] }

const GRUP_STILI: Record<Grup['duzey'], { baslik: string; kutu: string }> = {
  Yuksek: { baslik: 'text-emerald-700', kutu: 'border-emerald-200 bg-emerald-50/40' },
  Orta: { baslik: 'text-amber-700', kutu: 'border-amber-200 bg-amber-50/40' },
  Dusuk: { baslik: 'text-red-700', kutu: 'border-red-200 bg-red-50/40' },
}

type Sonuc = 'Dogru' | 'Yanlis' | 'Bos' | 'Tam' | 'Kismi' | 'Sifir'
const sonucu = (q: KagitSorusu): Sonuc =>
  q.dogruCevap === null ? (q.puan >= q.maksPuan ? 'Tam' : q.puan > 0 ? 'Kismi' : 'Sifir')
    : q.dogruMu ? 'Dogru' : q.verilen === null ? 'Bos' : 'Yanlis'
const SONUC_STILI: Record<Sonuc, string> = {
  Dogru: 'border-emerald-300 bg-emerald-50 text-emerald-800', Tam: 'border-emerald-300 bg-emerald-50 text-emerald-800',
  Yanlis: 'border-red-300 bg-red-50 text-red-800', Sifir: 'border-red-300 bg-red-50 text-red-800',
  Kismi: 'border-amber-300 bg-amber-50 text-amber-800', Bos: 'border-slate-300 bg-slate-50 text-slate-500',
}

function sayim(k: Kagit) {
  const s = k.sorular.map(sonucu)
  const say = (x: Sonuc) => s.filter((v) => v === x).length
  return [
    ['Doğru', say('Dogru')], ['Yanlış', say('Yanlis')], ['Boş', say('Bos')], ['Tam', say('Tam')], ['Kısmi', say('Kismi')], ['0 puan', say('Sifir')],
  ].filter(([, n]) => (n as number) > 0).map(([ad, n]) => `${ad} ${n}`).join(' · ')
}

/**
 * Örnek kâğıtlar (İÖK): yüksek, orta (medyana en yakın) ve düşük başarı gruplarının her birinden seçilen sayıda kâğıt. Her kâğıtta
 * soru soru verilen cevap, doğru cevap, doğru/yanlış/boş ve puan görülür; seçim kural ve dökümüyle birlikte rapor olarak indirilir.
 */
export default function OrnekKagitlar({ sinavId, incele, onHata }: { sinavId: number; incele: (sonucId: number) => void; onHata: (m: string | null) => void }) {
  const queryClient = useQueryClient()
  /** null: sınav için kayıtlı sayı */
  const [secim, setSayi] = useState<number | null>(null)
  const [acik, setAcik] = useState<number | null>(null)
  const sorgu = useQuery({
    queryKey: ['sinav', sinavId, 'ornek-kagitlar', secim],
    queryFn: async () => (await api.get<OrnekKagitlarYaniti>(`/sinavlar/${sinavId}/analiz/ornek-kagitlar${secim ? `?sayi=${secim}` : ''}`)).data,
    placeholderData: keepPreviousData,
  })
  const v = sorgu.data
  const sayi = secim ?? v?.istenen ?? 1
  // Öğretim elemanının seçimi sınava kaydedilir; Sınav Raporu da aynı sayıyla hazırlanır
  const kaydet = useMutation({
    mutationFn: async (n: number) => api.put(`/sinavlar/${sinavId}/analiz/ornek-kagitlar/sayi`, { sayi: n }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['sinav', sinavId, 'ornek-kagitlar'] }),
  })

  return (
    <section data-rehber="analiz-ornek-kagitlar" className="kart mt-5 p-5">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 className="font-bold">Örnek Kâğıtlar (İyi / Orta / Kötü)</h2>
          <p className="text-sm text-selcuk-metin-soluk">
            Ders dosyasında arşivlenecek, yüksek, orta (medyana en yakın) ve düşük başarıyı temsil eden kâğıtlar; cevaplar ve puanlarıyla.
            {v && !v.kimlikGizli && ' Seçtiğiniz sayı Sınav Raporu için de geçerlidir.'}
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <div data-rehber="analiz-ornek-sayisi" className="flex items-center gap-1 text-xs font-semibold text-selcuk-metin-soluk">
            Grup başına
            <select className="rounded-lg border border-slate-300 bg-white px-2 py-1 text-sm text-slate-700" aria-label="Grup başına örnek kâğıt sayısı" value={sayi}
              onChange={(e) => { const n = Number(e.target.value); setSayi(n); setAcik(null); if (v && !v.kimlikGizli) kaydet.mutate(n) }}>
              {Array.from({ length: 10 }, (_, i) => i + 1).map((n) => <option key={n}>{n}</option>)}
            </select>
            kâğıt
          </div>
          <RaporIndir rehber="analiz-ornek-raporu" yol={`/sinavlar/${sinavId}/analiz/ornek-kagitlar/rapor?sayi=${sayi}`} etiket="Örnek Kâğıt Raporu"
            dosyaAdi="Ornek_Kagit_Raporu" onHata={onHata} />
        </div>
      </div>

      {kaydet.isError && <div className="mt-3"><Uyari tur="uyari">Seçim yalnızca bu ekranda geçerli, Sınav Raporu'na kaydedilemedi: {hataMesaji(kaydet.error)}</Uyari></div>}
      {sorgu.isError && <div className="mt-3"><Uyari tur="hata">{hataMesaji(sorgu.error)}</Uyari></div>}
      {!v && sorgu.isLoading && <div className="flex justify-center p-6"><Loader2 className="h-5 w-5 animate-spin text-selcuk-mavi" /></div>}
      {v && (
        <>
          {v.sayi < v.istenen && (
            <div className="mt-3"><Uyari tur="bilgi">Sınava {v.giren} öğrenci girdiği için grup başına en fazla {v.sayi} kâğıt seçilebildi (bir öğrenci tek grupta yer alır).</Uyari></div>
          )}
          <div className={`mt-3 grid grid-cols-1 gap-3 lg:grid-cols-3 ${sorgu.isFetching ? 'opacity-60' : ''}`}>
            {v.gruplar.map((g) => (
              <div key={g.duzey} className={`rounded-xl border p-3 ${GRUP_STILI[g.duzey].kutu}`}>
                <div className={`text-[11px] font-bold uppercase tracking-wide ${GRUP_STILI[g.duzey].baslik}`}>{g.ad}</div>
                <div className="mb-2 text-xs text-selcuk-metin-soluk">{g.kural}</div>
                <ul className="space-y-2">
                  {g.kagitlar.map((k) => (
                    <li key={k.sonucId} className="rounded-lg border border-slate-200 bg-white p-3">
                      <div className="flex items-start justify-between gap-2">
                        <div className="min-w-0">
                          <div className="truncate font-semibold">{k.adSoyad}</div>
                          <div className="font-mono text-xs text-selcuk-metin-soluk">{k.ogrenciNo}{k.kitapcik && ` · Kitapçık ${k.kitapcik}`}</div>
                        </div>
                        <div className="text-right">
                          <div className="text-xl font-bold leading-none text-selcuk-lacivert">{puanYaz(k.duzeltilmisPuan ?? 0)}</div>
                          <div className="text-[11px] text-selcuk-metin-soluk">/ {puanYaz(v.maksimumPuan)}{k.harfNotu && ` · ${k.harfNotu}`}</div>
                        </div>
                      </div>
                      <div className="mt-1 text-xs text-selcuk-metin-soluk">{sayim(k)}</div>
                      <div className="mt-2 flex items-center justify-between gap-2 text-xs font-semibold">
                        <button className="inline-flex items-center gap-1 text-selcuk-mavi hover:underline" aria-expanded={acik === k.sonucId}
                          onClick={() => setAcik(acik === k.sonucId ? null : k.sonucId)}>
                          {acik === k.sonucId ? <ChevronUp className="h-3.5 w-3.5" /> : <ChevronDown className="h-3.5 w-3.5" />} Cevapları göster
                        </button>
                        <button className="btn-ikincil px-2.5 py-1 text-xs" onClick={() => incele(k.sonucId)}>İncele</button>
                      </div>
                      {acik === k.sonucId && (
                        <div className="mt-2 grid grid-cols-5 gap-1 border-t border-slate-100 pt-2 sm:grid-cols-6 lg:grid-cols-5">
                          {k.sorular.map((q) => {
                            const s = sonucu(q)
                            return (
                              <div key={q.soruNo} className={`rounded border px-1 py-0.5 text-center text-[11px] leading-tight ${SONUC_STILI[s]}`}
                                title={q.dogruCevap === null ? `S${q.soruNo}: ${puanYaz(q.puan)} / ${puanYaz(q.maksPuan)} puan`
                                  : `S${q.soruNo}: verilen ${q.verilen ?? 'boş'}, doğru ${q.dogruCevap} · ${puanYaz(q.puan)} puan`}>
                                <div className="font-bold">S{q.soruNo}</div>
                                <div>{q.dogruCevap === null ? `${puanYaz(q.puan)}/${puanYaz(q.maksPuan)}` : `${q.verilen ?? '–'}${s === 'Dogru' ? '' : `→${q.dogruCevap}`}`}</div>
                              </div>
                            )
                          })}
                        </div>
                      )}
                    </li>
                  ))}
                </ul>
              </div>
            ))}
          </div>
          <p className="mt-2 text-xs text-selcuk-metin-soluk">
            Yeşil: doğru / tam puan · Kırmızı: yanlış / puan yok · Sarı: kısmi puan · Gri: boş. "B→C": öğrenci B'yi işaretledi, doğru cevap C.
            {v.kimlikGizli && ' Öğrenci kimlikleri gizlidir.'}
          </p>
        </>
      )}
    </section>
  )
}
