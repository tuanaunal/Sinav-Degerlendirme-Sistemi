import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { AlertTriangle, ArrowRight, Download, Loader2, Plus, RefreshCcw, Trash2 } from 'lucide-react'
import { Uyari } from './form'
import { api, dosyaIndir, hataMesaji } from '../lib/api'
import RaporIndir from './RaporIndir'
import { bolognaSorgusu } from '../lib/bologna'
import { onlemSorgusu, type Onlem } from '../lib/onlemler'

const DURUM_ADI: Record<Onlem['durum'], string> = { Planlandi: 'Planlandı', Uygulandi: 'Uygulandı', Degerlendirildi: 'Değerlendirildi' }
const ETKI: Record<NonNullable<Onlem['etki']>, { ad: string; stil: string }> = {
  Etkili: { ad: 'Etkili', stil: 'bg-emerald-100 text-emerald-800' },
  KismenEtkili: { ad: 'Kısmen etkili', stil: 'bg-amber-100 text-amber-800' },
  Etkisiz: { ad: 'Etkisiz', stil: 'bg-red-100 text-red-700' },
}
const hedefAdi = (o: Pick<Onlem, 'hedefTuru' | 'hedefNo'>) => (o.hedefTuru === 'OgrenmeCiktisi' ? `ÖÇ${o.hedefNo}` : o.hedefTuru === 'ProgramCiktisi' ? `PÇ${o.hedefNo}` : 'Genel')
const yuzde = (v: number) => `%${v.toLocaleString('tr-TR', { minimumFractionDigits: 1, maximumFractionDigits: 1 })}`
const kutu = 'w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20'

/**
 * Sürekli iyileştirme (MÜDEK): bu ders koduna ait tüm dönemlerin önlemleri. Geçen yıl alınan önlemin bu yılki etkisi
 * (önceki → sonraki başarı) otomatik görünür; öğretim elemanı durum ve etkiyi değerlendirir.
 */
export default function SurekliIyilestirme({ dersId, akademikYil, donem, duzenleyebilir }: { dersId: number; akademikYil: string; donem: string; duzenleyebilir: boolean }) {
  const queryClient = useQueryClient()
  const onlemler = useQuery(onlemSorgusu(dersId))
  const bologna = useQuery({ ...bolognaSorgusu(dersId), enabled: duzenleyebilir })
  const [yeni, setYeni] = useState<null | { hedefTuru: Onlem['hedefTuru']; hedefNo: string; sorun: string; aciklama: string; oncekiBasari: string }>(null)
  const [indirHata, setIndirHata] = useState<string | null>(null)
  const yenile = () => queryClient.invalidateQueries({ queryKey: ['dersler', dersId, 'onlemler'] })

  const ekle = useMutation({
    meta: { bildirim: 'Önlem kaydedildi' },
    mutationFn: async () => (await api.post<Onlem>(`/dersler/${dersId}/onlemler`, {
      hedefTuru: yeni!.hedefTuru, hedefNo: yeni!.hedefTuru === 'Genel' ? null : Number(yeni!.hedefNo), sorun: yeni!.sorun, aciklama: yeni!.aciklama,
      oncekiBasari: yeni!.oncekiBasari === '' ? null : Number(yeni!.oncekiBasari.replace(',', '.')),
    })).data,
    onSuccess: () => { setYeni(null); yenile() },
  })
  const guncelle = useMutation({
    mutationFn: async ({ id, durum, etki, not }: { id: number; durum: string; etki?: string | null; not?: string }) =>
      (await api.put<Onlem>(`/dersler/${dersId}/onlemler/${id}`, { durum, etki, degerlendirmeNotu: not })).data,
    onSuccess: yenile,
  })
  const sil = useMutation({ mutationFn: async (id: number) => api.delete(`/dersler/${dersId}/onlemler/${id}`), onSuccess: yenile })

  const ciktilar = bologna.data?.ogrenmeCiktilari ?? []
  const pcler = bologna.data?.programCiktilari ?? []
  const buDonem = `${akademikYil} ${donem === 'Guz' ? 'Güz' : 'Bahar'}`
  const liste = onlemler.data ?? []
  const hata = ekle.error ?? guncelle.error ?? sil.error

  return (
    <section data-rehber="surekli-iyilestirme" className="kart mt-6 p-5 sm:p-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 className="flex items-center gap-2 text-lg font-bold text-selcuk-lacivert"><RefreshCcw className="h-5 w-5" /> Sürekli İyileştirme (MÜDEK)</h2>
          <p className="max-w-3xl text-sm text-selcuk-metin-soluk">
            Kararlaştırılan önlemler ve sonraki dönemdeki etkileri. Önceki başarı önlemin alındığı dönemden, sonraki başarı uygulama dönemindeki
            aynı dersin dönem analizinden gelir. Analiz ekranındaki kabul edilmiş öneriler de buraya önlem olarak aktarılabilir.
          </p>
        </div>
        <div className="flex flex-wrap gap-2">
          <button data-rehber="iyilestirme-mudek" className="btn-ikincil" onClick={() => { setIndirHata(null); dosyaIndir(`/dersler/${dersId}/onlemler/excel`, 'Surekli_Iyilestirme_Kaydi.xlsx').catch((e) => setIndirHata(hataMesaji(e))) }}>
            <Download className="h-4 w-4" /> MÜDEK Kaydı
          </button>
          <RaporIndir yol={`/dersler/${dersId}/onlemler/rapor`} etiket="İyileştirme Raporu" dosyaAdi="Iyilestirme_Raporu" onHata={setIndirHata}
            title="Kabul edilmiş iyileştirme önerileri ve önlemler (PDF, Word, Excel)" />
          {duzenleyebilir && !yeni && (
            <button data-rehber="iyilestirme-yeni" className="btn-birincil" onClick={() => setYeni({ hedefTuru: 'OgrenmeCiktisi', hedefNo: '1', sorun: '', aciklama: '', oncekiBasari: '' })}>
              <Plus className="h-4 w-4" /> Yeni Önlem
            </button>
          )}
        </div>
      </div>
      {(hata || indirHata) && <div className="mt-3"><Uyari tur="hata">{indirHata ?? hataMesaji(hata)}</Uyari></div>}

      {yeni && (
        <div className="mt-4 grid gap-3 rounded-xl border border-slate-200 p-4 md:grid-cols-[180px_1fr]">
          <label className="text-xs font-semibold text-selcuk-metin-soluk">Hedef
            <select className={`${kutu} mt-1`} value={yeni.hedefTuru} onChange={(e) => setYeni({ ...yeni, hedefTuru: e.target.value as Onlem['hedefTuru'], hedefNo: '1' })}>
              <option value="OgrenmeCiktisi">Öğrenme çıktısı</option>
              <option value="ProgramCiktisi">Program çıktısı</option>
              <option value="Genel">Genel</option>
            </select>
          </label>
          {yeni.hedefTuru !== 'Genel' ? (
            <label className="text-xs font-semibold text-selcuk-metin-soluk">{yeni.hedefTuru === 'OgrenmeCiktisi' ? 'Öğrenme çıktısı' : 'Program çıktısı'}
              <select className={`${kutu} mt-1`} value={yeni.hedefNo} onChange={(e) => setYeni({ ...yeni, hedefNo: e.target.value })}>
                {yeni.hedefTuru === 'OgrenmeCiktisi'
                  ? ciktilar.map((c, i) => <option key={i} value={i + 1}>ÖÇ{i + 1}. {c.aciklama.slice(0, 90)}</option>)
                  : pcler.map((p) => <option key={p.id} value={p.siraNo}>PÇ{p.siraNo}. {p.aciklama.slice(0, 90)}</option>)}
              </select>
            </label>
          ) : <span />}
          <label className="text-xs font-semibold text-selcuk-metin-soluk md:col-span-2">Görülen sorun
            <input className={`${kutu} mt-1`} maxLength={1000} placeholder="Ör. ÖÇ4 başarısı %33,6 ile eşiğin altında kaldı" value={yeni.sorun} onChange={(e) => setYeni({ ...yeni, sorun: e.target.value })} />
          </label>
          <label className="text-xs font-semibold text-selcuk-metin-soluk md:col-span-2">Kararlaştırılan önlem
            <textarea className={`${kutu} mt-1`} rows={2} maxLength={2000} placeholder="Ör. Test yöntemleri için haftalık uygulama ve örnek soru çözümü eklenecek" value={yeni.aciklama} onChange={(e) => setYeni({ ...yeni, aciklama: e.target.value })} />
          </label>
          <label className="text-xs font-semibold text-selcuk-metin-soluk">Önceki başarı (%)
            <input className={`${kutu} mt-1`} inputMode="decimal" placeholder="Boş: analizden" value={yeni.oncekiBasari} onChange={(e) => setYeni({ ...yeni, oncekiBasari: e.target.value.trim() })} />
          </label>
          <p className="self-end text-xs text-selcuk-metin-soluk">
            Bu dönem ({buDonem}) görülen sorun için; önlem bir sonraki yılın aynı döneminde uygulanır. Önceki başarı boş bırakılırsa bu dönemin analizinden alınır.
          </p>
          <div className="flex justify-end gap-2 md:col-span-2">
            <button className="btn-ikincil" onClick={() => setYeni(null)}>Vazgeç</button>
            <button className="btn-birincil" disabled={yeni.sorun.trim().length < 5 || yeni.aciklama.trim().length < 5 || ekle.isPending} onClick={() => ekle.mutate()}>
              {ekle.isPending && <Loader2 className="h-4 w-4 animate-spin" />} Kaydet
            </button>
          </div>
        </div>
      )}

      {onlemler.isLoading ? <div className="flex justify-center p-6"><Loader2 className="h-5 w-5 animate-spin text-selcuk-mavi" /></div>
        : liste.length === 0 ? <p className="mt-3 text-sm text-selcuk-metin-soluk">Bu ders için kayıtlı önlem yok.</p>
          : (
            <ul className="mt-4 space-y-3">
              {liste.map((o) => (
                <li key={o.id} className="rounded-xl border border-slate-200 p-4">
                  <div className="flex flex-wrap items-center gap-2 text-xs">
                    <span className="rounded bg-selcuk-lacivert px-1.5 py-0.5 font-bold text-white">{hedefAdi(o)}</span>
                    <span className="text-selcuk-metin-soluk">{o.kaynakDonem}</span>
                    <ArrowRight className="h-3.5 w-3.5 text-slate-400" />
                    <span className="font-semibold">{o.uygulamaDonemAdi}</span>
                    <span className="rounded-full bg-slate-100 px-2 py-0.5 font-semibold text-slate-700">{DURUM_ADI[o.durum]}</span>
                    {o.etki && <span className={`rounded-full px-2 py-0.5 font-semibold ${ETKI[o.etki].stil}`}>{ETKI[o.etki].ad}</span>}
                    {o.kaynakOneriId && <span className="text-selcuk-metin-soluk">öneriden</span>}
                  </div>
                  <div className="mt-1.5 text-sm"><span className="text-selcuk-metin-soluk">Sorun:</span> {o.sorun}</div>
                  <div className="text-sm"><span className="text-selcuk-metin-soluk">Önlem:</span> <b>{o.aciklama}</b>{o.sorumlu && <span className="text-xs text-selcuk-metin-soluk"> · sorumlu {o.sorumlu}</span>}</div>

                  <div className="mt-2 flex flex-wrap items-center gap-4 rounded-lg bg-slate-50 px-3 py-2 text-sm">
                    <span><span className="text-xs text-selcuk-metin-soluk">Önceki</span> <b>{o.oncekiBasari == null ? '—' : yuzde(o.oncekiBasari)}</b>{o.oncekiBasariElle && <span className="text-[10px] text-selcuk-metin-soluk"> (elle)</span>}</span>
                    <ArrowRight className="h-4 w-4 text-slate-400" />
                    <span><span className="text-xs text-selcuk-metin-soluk">Sonraki</span> <b>{o.sonrakiBasari == null ? (o.uygulamaDersiVar ? 'henüz ölçülmedi' : 'dönem açılmadı') : yuzde(o.sonrakiBasari)}</b></span>
                    {o.fark != null && <span className={`font-bold ${o.fark >= 0 ? 'text-emerald-700' : 'text-red-700'}`}>{o.fark >= 0 ? '+' : ''}{o.fark.toLocaleString('tr-TR', { maximumFractionDigits: 1 })} puan</span>}
                  </div>
                  {o.tanimDegisti && (
                    <p className="mt-1 flex items-start gap-1 text-xs text-amber-800"><AlertTriangle className="mt-0.5 h-3.5 w-3.5 shrink-0" /> Çıktı tanımı değişti: "{o.hedefAciklamasi}" → "{o.yeniHedefAciklamasi}". Karşılaştırmayı buna göre yorumlayın.</p>
                  )}
                  {o.degerlendirmeNotu && <p className="mt-1 text-xs"><span className="text-selcuk-metin-soluk">Değerlendirme:</span> {o.degerlendirmeNotu}</p>}

                  {o.duzenleyebilir && <OnlemKarari onlem={o} kaydet={(durum, etki, not) => guncelle.mutate({ id: o.id, durum, etki, not })}
                    sil={o.durum === 'Planlandi' && o.kaynakDersId === dersId ? () => sil.mutate(o.id) : undefined} />}
                </li>
              ))}
            </ul>
          )}
    </section>
  )
}

function OnlemKarari({ onlem, kaydet, sil }: { onlem: Onlem; kaydet: (durum: string, etki: string | null, not: string) => void; sil?: () => void }) {
  const [durum, setDurum] = useState<string>(onlem.durum)
  const [etki, setEtki] = useState<string>(onlem.etki ?? '')
  const [not, setNot] = useState(onlem.degerlendirmeNotu ?? '')
  const degisti = durum !== onlem.durum || etki !== (onlem.etki ?? '') || not !== (onlem.degerlendirmeNotu ?? '')
  return (
    <div className="mt-2 flex flex-wrap items-end gap-2 border-t border-slate-100 pt-2">
      <label className="text-xs text-selcuk-metin-soluk">Durum
        <select className={`${kutu} mt-0.5 w-40 py-1.5`} value={durum} onChange={(e) => setDurum(e.target.value)}>
          <option value="Planlandi">Planlandı</option><option value="Uygulandi">Uygulandı</option><option value="Degerlendirildi">Değerlendirildi</option>
        </select>
      </label>
      {durum === 'Degerlendirildi' && (
        <label className="text-xs text-selcuk-metin-soluk">Etki
          <select className={`${kutu} mt-0.5 w-36 py-1.5`} value={etki} onChange={(e) => setEtki(e.target.value)}>
            <option value="">Seçin</option><option value="Etkili">Etkili</option><option value="KismenEtkili">Kısmen etkili</option><option value="Etkisiz">Etkisiz</option>
          </select>
        </label>
      )}
      <label className="min-w-[200px] flex-1 text-xs text-selcuk-metin-soluk">Değerlendirme notu
        <input className={`${kutu} mt-0.5 py-1.5`} maxLength={2000} value={not} onChange={(e) => setNot(e.target.value)} placeholder="Ör. Başarı 20 puan arttı; uygulama sürdürülecek" />
      </label>
      <button className="btn-birincil px-3 py-1.5 text-xs" disabled={!degisti || (durum === 'Degerlendirildi' && !etki)} onClick={() => kaydet(durum, etki || null, not)}>Kaydet</button>
      {sil && <button className="btn-ikincil px-2.5 py-1.5 text-xs text-red-700" onClick={sil} aria-label="Önlemi sil"><Trash2 className="h-3.5 w-3.5" /></button>}
    </div>
  )
}
