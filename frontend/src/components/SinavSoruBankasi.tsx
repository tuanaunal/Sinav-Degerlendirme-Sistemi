import { useState } from 'react'
import { Link } from 'react-router-dom'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { AlertTriangle, ArrowDownRight, ArrowUpRight, Database, Link2, Loader2, Plus, Unlink } from 'lucide-react'
import { Uyari } from './form'
import { api, hataMesaji } from '../lib/api'
import { bildir } from '../lib/bildirim'
import { puanYaz, yuzdeYaz } from '../lib/sinav'
import type { SinavBankaDurumu, SinavBankaSorusu } from '../lib/soruBankasi'

const yuzde = (v: number | null) => (v === null ? '—' : yuzdeYaz(v))

/** Seçim: soru bankaya metinle yeni soru olarak mı, öneriyle mevcut soruya mı bağlanacak. */
type Secim = { secili: boolean; metin: string; eslestir: boolean }

/**
 * Sınav analizindeki soru bankası kartı (yalnızca dersin öğretim elemanı). Her soru için bankadaki karşılığı ve geçmiş başarısı;
 * bankada yoksa aynı/benzer metinli soru önerisi. Seçilen sorular bankaya eklenir ya da önerilen soruya kullanım olarak bağlanır.
 */
export default function SinavSoruBankasi({ sinavId, dersId }: { sinavId: number; dersId: number }) {
  const queryClient = useQueryClient()
  const [secimler, setSecimler] = useState<Record<number, Secim>>({})
  const veri = useQuery({
    queryKey: ['soru-bankasi', 'sinav', sinavId],
    queryFn: async () => (await api.get<SinavBankaDurumu>(`/soru-bankasi/sinavlar/${sinavId}`)).data,
  })
  const tazele = (d: SinavBankaDurumu) => {
    queryClient.setQueryData(['soru-bankasi', 'sinav', sinavId], d)
    queryClient.invalidateQueries({ queryKey: ['soru-bankasi', 'ders'] })
  }
  const ekle = useMutation({
    mutationFn: async (istek: { soruNo: number; metin?: string; bankaSorusuId?: number }[]) =>
      (await api.post<SinavBankaDurumu>(`/soru-bankasi/sinavlar/${sinavId}`, istek)).data,
    onSuccess: (d, istek) => {
      tazele(d)
      setSecimler({})
      bildir(`${istek.length} soru soru bankasına eklendi.`)
    },
  })
  const kaldir = useMutation({
    mutationFn: async (soruNo: number) => { await api.delete(`/soru-bankasi/sinavlar/${sinavId}/${soruNo}`) },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['soru-bankasi'] }),
  })

  const d = veri.data
  const secim = (q: SinavBankaSorusu): Secim => secimler[q.soruNo] ?? { secili: false, metin: q.metin ?? '', eslestir: q.oneri?.ayni ?? false }
  const guncelle = (q: SinavBankaSorusu, s: Partial<Secim>) => setSecimler((o) => ({ ...o, [q.soruNo]: { ...secim(q), ...s } }))
  const secililer = d?.sorular.filter((q) => !q.banka && secim(q).secili) ?? []
  const eksikMetin = secililer.some((q) => !(secim(q).eslestir && q.oneri) && secim(q).metin.trim().length < 5)
  const bankada = d?.sorular.filter((q) => q.banka).length ?? 0

  return (
    <section data-rehber="analiz-soru-bankasi" className="kart mt-6 p-5 sm:p-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 className="flex items-center gap-2 text-lg font-bold text-selcuk-lacivert"><Database className="h-5 w-5" /> Soru Bankası</h2>
          <p className="max-w-3xl text-sm text-selcuk-metin-soluk">
            Soruları bankaya ekleyin; aynı soru ileride tekrar kullanıldığında geçmiş başarısı burada görünür. Aynı veya benzer metinli
            soru bankada varsa önerilir. Soru metinleri yalnızca dersin öğretim elemanlarına açıktır.
          </p>
        </div>
        <Link to={`/dersler/${dersId}/soru-bankasi`} className="btn-ikincil py-1.5"><Database className="h-4 w-4" /> Dersin Soru Bankası</Link>
      </div>
      {veri.isLoading && <div className="flex justify-center p-6"><Loader2 className="h-5 w-5 animate-spin text-selcuk-mavi" /></div>}
      {veri.isError && <div className="mt-3"><Uyari tur="hata">{hataMesaji(veri.error)}</Uyari></div>}
      {(ekle.isError || kaldir.isError) && <div className="mt-3"><Uyari tur="hata">{hataMesaji(ekle.error ?? kaldir.error)}</Uyari></div>}

      {d && (
        <>
          <p className="mt-3 text-xs text-selcuk-metin-soluk">{bankada} / {d.sorular.length} soru bankada.</p>
          <div className="mt-2 overflow-x-auto">
            <table className="w-full min-w-[820px] text-sm">
              <thead className="text-left text-xs font-semibold text-selcuk-metin-soluk">
                <tr className="border-b border-slate-100">
                  <th className="w-8 py-2" />
                  <th className="py-2 pr-3">Soru</th>
                  <th className="px-3 py-2">Bu sınavda</th>
                  <th className="px-3 py-2">Banka</th>
                </tr>
              </thead>
              <tbody>
                {d.sorular.map((q) => {
                  const s = secim(q)
                  return (
                    <tr key={q.soruNo} className="border-b border-slate-100 align-top last:border-0">
                      <td className="py-2.5">
                        {!q.banka && (
                          <input type="checkbox" aria-label={`S${q.soruNo} bankaya ekle`} checked={s.secili}
                            onChange={(e) => guncelle(q, { secili: e.target.checked })} />
                        )}
                      </td>
                      <td className="max-w-md py-2.5 pr-3">
                        <div className="font-semibold">S{q.soruNo}{q.klasik && <span className="ml-1 text-xs font-normal text-selcuk-metin-soluk">(klasik)</span>}
                          {q.iptal && <span className="ml-1 text-xs font-semibold text-red-600">iptal</span>}</div>
                        {q.banka || q.metin ? (
                          <div className="line-clamp-2 text-xs text-selcuk-metin-soluk" title={q.metin ?? q.banka?.metin ?? ''}>{q.metin ?? q.banka?.metin}</div>
                        ) : s.secili && !(s.eslestir && q.oneri) ? (
                          <textarea className="mt-1 w-full rounded-lg border border-slate-300 px-2 py-1 text-xs focus:border-selcuk-mavi focus:outline-none" rows={2}
                            placeholder="Soru metnini yazın (bankada tekrar kullanımı bulmak için)" value={s.metin} onChange={(e) => guncelle(q, { metin: e.target.value })} />
                        ) : (
                          <div className="text-xs italic text-slate-400">Soru metni yok</div>
                        )}
                      </td>
                      <td className="px-3 py-2.5 text-xs">
                        <div>Başarı <b>{yuzde(q.basari)}</b></div>
                        {q.guclik !== null && <div className="text-selcuk-metin-soluk">p {puanYaz(q.guclik)}{q.ayirtEdicilik !== null && <> · D {puanYaz(q.ayirtEdicilik)}</>}</div>}
                      </td>
                      <td className="px-3 py-2.5 text-xs">
                        {q.banka ? (
                          <div>
                            <div className="flex items-center gap-2">
                              <span className="rounded-full bg-emerald-50 px-2 py-0.5 font-semibold text-emerald-700">Bankada · {q.banka.kullanimSayisi} kullanım</span>
                              <button className="inline-flex items-center gap-1 text-selcuk-metin-soluk hover:text-red-600" disabled={kaldir.isPending}
                                title="Bu sınavdaki kullanımı bankadan kaldır" onClick={() => kaldir.mutate(q.soruNo)}><Unlink className="h-3.5 w-3.5" /></button>
                            </div>
                            {q.banka.kullanimSayisi > 1 && (
                              <div className="mt-1 space-y-0.5">
                                {q.banka.kullanimlar.map((k) => (
                                  <div key={k.sinavId} className={k.sinavId === sinavId ? 'font-semibold' : 'text-selcuk-metin-soluk'}>
                                    {k.donem} {k.sinav} S{k.soruNo}: {yuzde(k.basari)}{k.sinavId === sinavId && ' (bu sınav)'}
                                  </div>
                                ))}
                                {q.banka.degisim !== null && q.banka.degisim !== 0 && (
                                  <div className={`inline-flex items-center gap-0.5 font-semibold ${q.banka.degisim > 0 ? 'text-emerald-700' : 'text-red-600'}`}>
                                    {q.banka.degisim > 0 ? <ArrowUpRight className="h-3 w-3" /> : <ArrowDownRight className="h-3 w-3" />}
                                    İlk kullanıma göre {q.banka.degisim > 0 ? '+' : ''}{puanYaz(q.banka.degisim)} puan
                                  </div>
                                )}
                              </div>
                            )}
                            {q.banka.uyarilar.map((u) => <div key={u} className="mt-0.5 flex items-center gap-1 text-amber-700"><AlertTriangle className="h-3 w-3" /> {u}</div>)}
                          </div>
                        ) : q.oneri ? (
                          <label className="block rounded-lg border border-amber-200 bg-amber-50 p-2">
                            <span className="flex items-center gap-1.5 font-semibold text-amber-800">
                              <input type="checkbox" checked={s.eslestir} onChange={(e) => guncelle(q, { eslestir: e.target.checked, secili: true })} />
                              <Link2 className="h-3.5 w-3.5" /> {q.oneri.ayni ? 'Bu soru daha önce kullanılmış' : `Benzer soru (%${Math.round(q.oneri.benzerlik * 100)} benzer)`}
                            </span>
                            <span className="mt-1 block text-selcuk-metin-soluk">{q.oneri.metin}</span>
                            <span className="mt-0.5 block">{q.oneri.kullanimSayisi} kullanım · ortalama başarı {yuzde(q.oneri.ortalamaBasari)}</span>
                          </label>
                        ) : (
                          <span className="text-slate-400">Bankada değil</span>
                        )}
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
          <div className="mt-3 flex flex-wrap items-center justify-end gap-3">
            {eksikMetin && <span className="text-xs text-amber-700">Seçilen metinsiz sorular için metin yazın.</span>}
            <button className="btn-birincil" disabled={secililer.length === 0 || eksikMetin || ekle.isPending}
              onClick={() => ekle.mutate(secililer.map((q) => {
                const s = secim(q)
                return s.eslestir && q.oneri ? { soruNo: q.soruNo, bankaSorusuId: q.oneri.bankaSorusuId } : { soruNo: q.soruNo, metin: s.metin.trim() || undefined }
              }))}>
              {ekle.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Plus className="h-4 w-4" />} Seçilenleri Bankaya Ekle ({secililer.length})
            </button>
          </div>
        </>
      )}
    </section>
  )
}
