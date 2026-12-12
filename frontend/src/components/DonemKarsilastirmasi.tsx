import { useState } from 'react'
import { Link } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { AlertTriangle, Archive, ArrowDownRight, ArrowUpRight, GitCompare, Loader2 } from 'lucide-react'
import RaporIndir from './RaporIndir'
import { Uyari } from './form'
import { api, hataMesaji } from '../lib/api'
import { puanYaz, yuzdeYaz } from '../lib/sinav'

interface KarsilastirmaDonemi {
  dersId: number
  akademikYil: string
  donem: string
  donemAdi: string
  donemDurumu: 'Acik' | 'Kapali' | 'Arsiv'
  egitmenler: string[]
  secili: boolean
  degerlendirildi: boolean
  erisilebilir: boolean
  raporGonderilmedi: boolean
  ogrenciSayisi: number | null
  ortalama: number | null
  medyan: number | null
  basariOrani: number | null
  ortalamaKatsayi: number | null
  sinavlar: { sinav: string; ortalama: number | null; basariOrani: number | null }[]
  plan: string
  planFarkli: boolean
  kuralSurumNo: number | null
  ortalamaFarki: number | null
  basariFarki: number | null
}

interface CiktiKarsilastirmasi {
  siraNo: number
  aciklama: string
  degerler: { dersId: number; basari: number | null; aciklama: string | null; tanimDegisti: boolean; tanimsiz: boolean }[]
}

interface KarsilastirmaYaniti {
  dersKodu: string
  dersAdi: string
  seciliDersId: number
  donemler: KarsilastirmaDonemi[]
  ciktilar: CiktiKarsilastirmasi[]
  notlar: string[]
}

const sayi = (v: number | null) => (v === null ? '—' : puanYaz(v))

function Fark({ deger, yuzde = false }: { deger: number | null; yuzde?: boolean }) {
  if (deger === null || deger === 0) return null
  const artis = deger > 0
  return (
    <span className={`ml-1 inline-flex items-center text-[11px] font-semibold ${artis ? 'text-emerald-700' : 'text-red-600'}`}
      title={`Bir önceki değerlendirilmiş döneme göre${yuzde ? ' (yüzde puanı)' : ''}`}>
      {artis ? <ArrowUpRight className="h-3 w-3" /> : <ArrowDownRight className="h-3 w-3" />}
      {artis ? '+' : ''}{puanYaz(deger)}
    </span>
  )
}

/**
 * Önceki dönemlerle karşılaştırma: aynı kodlu dersin her dönemindeki dönem sonuçları, sınav ortalamaları ve öğrenme çıktısı
 * başarıları. Değişen çıktı tanımları ve değerlendirme planları belirtilir.
 */
export default function DonemKarsilastirmasi({ dersId }: { dersId: number }) {
  const [indirHata, setIndirHata] = useState<string | null>(null)
  const veri = useQuery({
    queryKey: ['karsilastirma', dersId],
    queryFn: async () => (await api.get<KarsilastirmaYaniti>(`/dersler/${dersId}/karsilastirma`)).data,
  })
  const k = veri.data
  const sinavlar = [...new Set(k?.donemler.flatMap((d) => d.sinavlar.map((s) => s.sinav)) ?? [])]
  const maks = Math.max(1, ...(k?.donemler.map((d) => d.ortalama ?? 0) ?? [0]))

  return (
    <section data-rehber="donem-karsilastirma" className="kart mt-6 p-5 sm:p-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 className="flex items-center gap-2 text-lg font-bold text-selcuk-lacivert"><GitCompare className="h-5 w-5" /> Önceki Dönemlerle Karşılaştırma</h2>
          <p className="max-w-3xl text-sm text-selcuk-metin-soluk">
            Aynı ders kodunun her dönemi, kendi dönem değerlendirmesinden özetlenir. Öğrenme çıktıları sıra numarasıyla eşlenir; tanımı değişen
            çıktılar ve farklı değerlendirme planları belirtilir.
          </p>
        </div>
        {k && k.donemler.length > 1 && (
          <RaporIndir yol={`/dersler/${dersId}/karsilastirma/rapor`} etiket="Karşılaştırma Raporu" dosyaAdi="Donem_Karsilastirmasi" onHata={setIndirHata} />
        )}
      </div>
      {indirHata && <div className="mt-3"><Uyari tur="hata">{indirHata}</Uyari></div>}
      {veri.isLoading && <div className="flex justify-center p-6"><Loader2 className="h-5 w-5 animate-spin text-selcuk-mavi" /></div>}
      {veri.isError && <div className="mt-3"><Uyari tur="hata">{hataMesaji(veri.error)}</Uyari></div>}
      {k && k.donemler.length <= 1 && (
        <p className="mt-4 text-sm text-selcuk-metin-soluk">Bu dersin sistemde başka dönemi yok; karşılaştırma için önceki dönem kaydı gerekir.</p>
      )}

      {k && k.donemler.length > 1 && (
        <>
          <div className="mt-4 overflow-x-auto">
            <table className="w-full min-w-[820px] text-sm">
              <thead className="text-left text-xs font-semibold text-selcuk-metin-soluk">
                <tr className="border-b border-slate-100">
                  <th className="py-2 pr-3">Dönem</th>
                  <th className="px-3 py-2">Öğrenci</th>
                  <th className="w-56 px-3 py-2">Ağırlıklı ortalama</th>
                  <th className="px-3 py-2">Başarı</th>
                  {sinavlar.map((s) => <th key={s} className="px-3 py-2">{s} ort.</th>)}
                  <th className="px-3 py-2">Plan</th>
                </tr>
              </thead>
              <tbody>
                {k.donemler.map((d) => (
                  <tr key={d.dersId} className={`border-b border-slate-100 align-top last:border-0 ${d.secili ? 'bg-amber-50/60' : ''}`}>
                    <td className="py-2.5 pr-3">
                      {d.erisilebilir && !d.secili
                        ? <Link to={`/dersler/${d.dersId}`} className="font-semibold text-selcuk-lacivert hover:underline">{d.donemAdi}</Link>
                        : <span className="font-semibold text-selcuk-lacivert">{d.donemAdi}</span>}
                      {d.secili && <span className="ml-1.5 text-[11px] font-semibold text-amber-700">(bu dönem)</span>}
                      {d.donemDurumu === 'Arsiv' && <Archive className="ml-1 inline h-3.5 w-3.5 text-selcuk-metin-soluk" aria-label="Arşiv" />}
                      <div className="text-xs text-selcuk-metin-soluk">{d.egitmenler.join(', ')}</div>
                    </td>
                    {d.degerlendirildi ? (
                      <>
                        <td className="px-3 py-2.5">{d.ogrenciSayisi}</td>
                        <td className="px-3 py-2.5">
                          <div className="flex items-center gap-2">
                            <div className="h-2 flex-1 overflow-hidden rounded-full bg-slate-200">
                              <div className="h-full rounded-full bg-selcuk-mavi" style={{ width: `${((d.ortalama ?? 0) / maks) * 100}%` }} />
                            </div>
                            <span className="w-24 text-right font-semibold">{sayi(d.ortalama)}<Fark deger={d.ortalamaFarki} /></span>
                          </div>
                        </td>
                        <td className="px-3 py-2.5">{yuzdeYaz(d.basariOrani)}<Fark deger={d.basariFarki} yuzde /></td>
                        {sinavlar.map((s) => {
                          const x = d.sinavlar.find((y) => y.sinav === s)
                          return <td key={s} className="px-3 py-2.5 text-xs">{x ? <>{sayi(x.ortalama)} <span className="text-selcuk-metin-soluk">({yuzdeYaz(x.basariOrani)})</span></> : '—'}</td>
                        })}
                      </>
                    ) : (
                      <td colSpan={3 + sinavlar.length} className="px-3 py-2.5 text-xs text-selcuk-metin-soluk">{d.raporGonderilmedi ? 'Rapor henüz bölüm başkanlığına gönderilmedi.' : 'Dönem değerlendirmesi henüz yapılmadı.'}</td>
                    )}
                    <td className={`px-3 py-2.5 text-xs ${d.planFarkli ? 'font-semibold text-amber-700' : ''}`}>{d.plan}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          {k.ciktilar.length > 0 && (
            <div className="mt-5 overflow-x-auto">
              <h3 className="mb-2 text-sm font-bold text-selcuk-lacivert">Öğrenme çıktısı başarısı</h3>
              <table className="w-full min-w-[720px] text-sm">
                <thead className="text-left text-xs font-semibold text-selcuk-metin-soluk">
                  <tr className="border-b border-slate-100">
                    <th className="py-2 pr-3">Çıktı</th>
                    {k.donemler.map((d) => <th key={d.dersId} className={`px-3 py-2 ${d.secili ? 'text-amber-700' : ''}`}>{d.donemAdi}</th>)}
                  </tr>
                </thead>
                <tbody>
                  {k.ciktilar.map((c) => (
                    <tr key={c.siraNo} className="border-b border-slate-100 align-top last:border-0">
                      <td className="max-w-xs py-2.5 pr-3">
                        <span className="font-semibold">ÖÇ{c.siraNo}</span> <span className="text-xs text-selcuk-metin-soluk">{c.aciklama}</span>
                      </td>
                      {c.degerler.map((v) => (
                        <td key={v.dersId} className="px-3 py-2.5 text-xs">
                          {v.tanimsiz ? <span className="text-slate-400">Tanımsız</span> : (
                            <>
                              <span className="font-semibold">{v.basari === null ? '—' : yuzdeYaz(v.basari)}</span>
                              {v.tanimDegisti && (
                                <div className="mt-0.5 inline-flex items-center gap-1 rounded bg-amber-100 px-1.5 py-0.5 text-[10px] font-semibold text-amber-800" title={v.aciklama ?? ''}>
                                  <AlertTriangle className="h-3 w-3" /> tanım farklı
                                </div>
                              )}
                            </>
                          )}
                        </td>
                      ))}
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}

          {k.notlar.length > 0 && (
            <ul className="mt-4 space-y-1 rounded-lg border border-amber-200 bg-amber-50 p-3 text-xs text-amber-900">
              {k.notlar.map((n) => <li key={n} className="flex gap-1.5"><AlertTriangle className="mt-0.5 h-3.5 w-3.5 shrink-0" /> {n}</li>)}
            </ul>
          )}
        </>
      )}
    </section>
  )
}
