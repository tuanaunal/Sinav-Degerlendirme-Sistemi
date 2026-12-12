import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { AlertTriangle, Bot, Check, Loader2, Pencil, Plus, RefreshCcw, Trash2, UserRound, X } from 'lucide-react'
import { BolumBasligi } from '../../components/RaporIndir'
import { onlemSorgusu } from '../../lib/onlemler'
import { Uyari } from '../../components/form'
import YzUyarisi from '../../components/YzUyarisi'
import { api, hataMesaji } from '../../lib/api'
import { tarihSaat } from '../../lib/bicim'

interface Dayanak { tur: string; soruNo: number | null; ciktiNo: number | null; sik: string | null; deger: number; gercekDeger: number | null; tutarli: boolean }
interface Oneri {
  id: number; sira: number; tur: 'Konu' | 'Soru' | 'Cikti' | 'Genel'; baslik: string; metin: string; dayanaklar: Dayanak[]
  ogretimElemaniYazdi: boolean; model: string | null; tutarli: boolean; tutarlilikNotu: string | null
  durum: 'Bekliyor' | 'Kabul' | 'Duzenlendi' | 'Reddedildi'; duzenlenmisMetin: string | null; kararVeren: string | null; kararTarihi: string | null
}

const TUR_ADI: Record<Oneri['tur'], string> = { Konu: 'Öğretim', Soru: 'Soru', Cikti: 'Öğrenme çıktısı', Genel: 'Genel' }
const DURUM: Record<Oneri['durum'], { ad: string; stil: string }> = {
  Bekliyor: { ad: 'Karar bekliyor', stil: 'bg-amber-100 text-amber-800' },
  Kabul: { ad: 'Kabul edildi', stil: 'bg-emerald-100 text-emerald-800' },
  Duzenlendi: { ad: 'Düzenlenerek kabul', stil: 'bg-emerald-100 text-emerald-800' },
  Reddedildi: { ad: 'Reddedildi', stil: 'bg-slate-100 text-slate-500' },
}

const sayi = (d: number) => d.toLocaleString('tr-TR', { maximumFractionDigits: 2 })
function dayanakMetni(d: Dayanak) {
  switch (d.tur) {
    case 'soruBasari': return `S${d.soruNo} başarısı %${sayi(d.deger)}`
    case 'sikOrani': return `S${d.soruNo} ${d.sik} şıkkı %${sayi(d.deger)}`
    case 'guclik': return `S${d.soruNo} güçlük ${sayi(d.deger)}`
    case 'ayirtEdicilik': return `S${d.soruNo} ayırt edicilik ${sayi(d.deger)}`
    case 'ciktiBasari': return `ÖÇ${d.ciktiNo} başarısı %${sayi(d.deger)}`
    case 'sinavBasari': return `sınav başarısı %${sayi(d.deger)}`
    case 'ortalama': return `ortalama ${sayi(d.deger)}`
    default: return d.tur
  }
}

const kutu = 'w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20'

/**
 * İyileştirme önerileri. Yapay zekâ analiz verilerine dayanarak öneri üretir; her önerinin gerekçe sayıları analizle
 * karşılaştırılır (tutarsız olanlar işaretlenir). Öğretim elemanı kabul eder, düzenler, reddeder veya kendi önerisini yazar.
 * Bölüm başkanı / dekanlık yalnızca kabul edilen önerileri görür.
 */
export default function IyilestirmeOnerileri({ sinavId, dersId, egitmen }: { sinavId: number; dersId: number; egitmen: boolean }) {
  const queryClient = useQueryClient()
  const anahtar = ['oneriler', sinavId]
  const oneriler = useQuery({ queryKey: anahtar, queryFn: async () => (await api.get<Oneri[]>(`/sinavlar/${sinavId}/oneriler`)).data })
  const [duzenlenen, setDuzenlenen] = useState<{ id: number; metin: string } | null>(null)
  const [yeni, setYeni] = useState<{ baslik: string; metin: string } | null>(null)

  const uret = useMutation({
    meta: { bildirim: 'Öneriler üretildi' },
    mutationFn: async () => (await api.post<Oneri[]>(`/sinavlar/${sinavId}/oneriler/uret`)).data,
    onSuccess: (d) => queryClient.setQueryData(anahtar, d),
  })
  const karar = useMutation({
    mutationFn: async ({ id, durum, metin }: { id: number; durum: string; metin?: string }) =>
      (await api.put<Oneri>(`/sinavlar/${sinavId}/oneriler/${id}`, { durum, metin })).data,
    onSuccess: (o) => { queryClient.setQueryData<Oneri[]>(anahtar, (l) => l?.map((x) => (x.id === o.id ? o : x))); setDuzenlenen(null) },
  })
  const ekle = useMutation({
    meta: { bildirim: 'Öneriniz eklendi' },
    mutationFn: async () => (await api.post<Oneri>(`/sinavlar/${sinavId}/oneriler`, { tur: 'Genel', ...yeni })).data,
    onSuccess: (o) => { queryClient.setQueryData<Oneri[]>(anahtar, (l) => [...(l ?? []), o]); setYeni(null) },
  })
  const onlemler = useQuery({ ...onlemSorgusu(dersId), enabled: egitmen })
  const onlemeDonustur = useMutation({
    meta: { bildirim: 'Öneri önleme dönüştürüldü; ders sayfasındaki Sürekli İyileştirme bölümünde izlenir' },
    mutationFn: async (o: Oneri) => (await api.post(`/dersler/${dersId}/onlemler`, {
      hedefTuru: o.dayanaklar.some((d) => d.ciktiNo != null) ? 'OgrenmeCiktisi' : 'Genel', hedefNo: null, sorun: null, aciklama: null, oneriId: o.id,
    })).data,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['dersler', dersId, 'onlemler'] }),
  })
  const onlemeDonusmus = new Set((onlemler.data ?? []).map((x) => x.kaynakOneriId).filter((x): x is number => x != null))
  const sil = useMutation({
    mutationFn: async (id: number) => api.delete(`/sinavlar/${sinavId}/oneriler/${id}`),
    onSuccess: (_, id) => queryClient.setQueryData<Oneri[]>(anahtar, (l) => l?.filter((x) => x.id !== id)),
  })

  const liste = oneriler.data ?? []
  const hata = uret.error ?? karar.error ?? ekle.error ?? sil.error ?? onlemeDonustur.error

  return (
    <section data-rehber="analiz-oneriler" className="kart mt-5 p-5">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <BolumBasligi rapor={`/sinavlar/${sinavId}/analiz/rapor`} kisim="iyilestirme-onerileri" ad={<h2 className="flex items-center gap-2 font-bold"><Bot className="h-5 w-5 text-indigo-600" /> İyileştirme Önerileri</h2>} />
          <p className="max-w-3xl text-sm text-selcuk-metin-soluk">
            {egitmen
              ? 'Yapay zekâ bu sınavın analiz verilerine dayanarak öneri üretir; her önerinin gerekçe sayıları analizle karşılaştırılır. Önerileri kabul edin, düzenleyin, reddedin veya kendi önerinizi ekleyin. Kabul edilenler resmi forma girer.'
              : 'Dersin öğretim elemanının kabul ettiği iyileştirme önerileri.'}
          </p>
          {egitmen && <YzUyarisi className="mt-2 max-w-3xl" />}
        </div>
        {egitmen && (
          <div className="flex flex-wrap gap-2">
            <button data-rehber="analiz-kendi-oneri" className="btn-ikincil" onClick={() => setYeni({ baslik: '', metin: '' })}><Plus className="h-4 w-4" /> Kendi Önerim</button>
            <button data-rehber="analiz-oneri-uret" className="btn-mavi" disabled={uret.isPending} onClick={() => uret.mutate()}>
              {uret.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Bot className="h-4 w-4" />} {liste.some((o) => !o.ogretimElemaniYazdi) ? 'Yeniden Üret' : 'Öneri Üret'}
            </button>
          </div>
        )}
      </div>
      {hata && <div className="mt-3"><Uyari tur="hata">{hataMesaji(hata)}</Uyari></div>}

      {yeni && (
        <div className="mt-4 space-y-2 rounded-xl border border-slate-200 p-4">
          <input className={kutu} placeholder="Başlık (ör. Laboratuvar saatini artırmak)" value={yeni.baslik} maxLength={200} onChange={(e) => setYeni({ ...yeni, baslik: e.target.value })} aria-label="Öneri başlığı" />
          <textarea className={kutu} rows={3} placeholder="Değerlendirmeniz ve alacağınız önlem" value={yeni.metin} maxLength={2000} onChange={(e) => setYeni({ ...yeni, metin: e.target.value })} aria-label="Öneri metni" />
          <div className="flex justify-end gap-2">
            <button className="btn-ikincil" onClick={() => setYeni(null)}>Vazgeç</button>
            <button className="btn-birincil" disabled={yeni.baslik.trim().length < 3 || yeni.metin.trim().length < 5 || ekle.isPending} onClick={() => ekle.mutate()}>Ekle</button>
          </div>
        </div>
      )}

      {oneriler.isLoading ? <div className="flex justify-center p-6"><Loader2 className="h-5 w-5 animate-spin text-selcuk-mavi" /></div>
        : liste.length === 0 ? (
          <p className="mt-3 text-sm text-selcuk-metin-soluk">{egitmen ? 'Henüz öneri yok. "Öneri Üret" ile analizden öneri alın veya kendi önerinizi ekleyin.' : 'Kabul edilmiş öneri yok.'}</p>
        ) : (
          <ol className="mt-4 space-y-3">
            {liste.map((o) => (
              <li key={o.id} className={`rounded-xl border p-4 ${!o.tutarli ? 'border-red-300 bg-red-50/40' : o.durum === 'Reddedildi' ? 'border-slate-200 opacity-60' : 'border-slate-200'}`}>
                <div className="flex flex-wrap items-center gap-2">
                  <span className="rounded bg-slate-100 px-1.5 py-0.5 text-[11px] font-semibold text-slate-700">{TUR_ADI[o.tur]}</span>
                  <span className={`rounded-full px-2 py-0.5 text-[11px] font-semibold ${DURUM[o.durum].stil}`}>{DURUM[o.durum].ad}</span>
                  {o.ogretimElemaniYazdi
                    ? <span className="flex items-center gap-1 text-[11px] text-selcuk-metin-soluk"><UserRound className="h-3.5 w-3.5" /> öğretim elemanı</span>
                    : <span className="flex items-center gap-1 text-[11px] text-selcuk-metin-soluk"><Bot className="h-3.5 w-3.5" /> {o.model}</span>}
                  {!o.tutarli && <span className="flex items-center gap-1 text-[11px] font-semibold text-red-700"><AlertTriangle className="h-3.5 w-3.5" /> sayılar analizle tutmuyor</span>}
                </div>
                <div className="mt-1.5 font-semibold">{o.baslik}</div>
                {o.durum === 'Duzenlendi' && o.duzenlenmisMetin ? (
                  <>
                    <p className="mt-1 text-sm">{o.duzenlenmisMetin}</p>
                    <p className="mt-1 text-xs text-selcuk-metin-soluk line-through">{o.metin}</p>
                  </>
                ) : <p className="mt-1 text-sm">{o.metin}</p>}
                {o.dayanaklar.length > 0 && (
                  <div className="mt-2 flex flex-wrap gap-1.5">
                    {o.dayanaklar.map((d, i) => (
                      <span key={i} title={d.tutarli ? 'Analizle tutarlı' : d.gercekDeger == null ? 'Analizde böyle bir değer yok' : `Analizde ${sayi(d.gercekDeger)}`}
                        className={`rounded-md px-1.5 py-0.5 text-xs ${d.tutarli ? 'bg-indigo-50 text-indigo-800' : 'bg-red-100 text-red-800'}`}>
                        {dayanakMetni(d)}{!d.tutarli && d.gercekDeger != null && ` (gerçek: ${sayi(d.gercekDeger)})`}
                      </span>
                    ))}
                  </div>
                )}
                {o.tutarlilikNotu && <p className="mt-1 text-xs text-red-700">{o.tutarlilikNotu}</p>}
                {o.kararVeren && o.kararTarihi && <p className="mt-1 text-[11px] text-selcuk-metin-soluk">{o.kararVeren} · {tarihSaat(o.kararTarihi)}</p>}

                {egitmen && duzenlenen?.id === o.id && (
                  <div className="mt-2 space-y-2">
                    <textarea className={kutu} rows={3} value={duzenlenen.metin} maxLength={2000} onChange={(e) => setDuzenlenen({ id: o.id, metin: e.target.value })} aria-label="Düzenlenmiş öneri" />
                    <div className="flex justify-end gap-2">
                      <button className="btn-ikincil px-3 py-1 text-xs" onClick={() => setDuzenlenen(null)}>Vazgeç</button>
                      <button className="btn-birincil px-3 py-1 text-xs" disabled={duzenlenen.metin.trim().length < 5 || karar.isPending}
                        onClick={() => karar.mutate({ id: o.id, durum: 'Duzenlendi', metin: duzenlenen.metin })}>Düzenleyerek Kabul Et</button>
                    </div>
                  </div>
                )}
                {egitmen && duzenlenen?.id !== o.id && (
                  <div className="mt-2 flex flex-wrap justify-end gap-1.5">
                    {(o.durum === 'Kabul' || o.durum === 'Duzenlendi') && (onlemeDonusmus.has(o.id)
                      ? <span className="self-center text-xs font-semibold text-emerald-700">Önleme dönüştürüldü</span>
                      : <button className="btn-mavi px-2.5 py-1 text-xs" disabled={onlemeDonustur.isPending} onClick={() => onlemeDonustur.mutate(o)}><RefreshCcw className="h-3.5 w-3.5" /> Önleme Dönüştür</button>)}
                    {o.ogretimElemaniYazdi ? (
                      <button className="btn-ikincil px-2.5 py-1 text-xs text-red-700" onClick={() => sil.mutate(o.id)}><Trash2 className="h-3.5 w-3.5" /> Sil</button>
                    ) : (
                      <>
                        {o.durum !== 'Kabul' && <button className="btn-birincil px-2.5 py-1 text-xs" disabled={karar.isPending} onClick={() => karar.mutate({ id: o.id, durum: 'Kabul' })}><Check className="h-3.5 w-3.5" /> Kabul</button>}
                        <button className="btn-ikincil px-2.5 py-1 text-xs" onClick={() => setDuzenlenen({ id: o.id, metin: o.duzenlenmisMetin ?? o.metin })}><Pencil className="h-3.5 w-3.5" /> Düzenle</button>
                        {o.durum !== 'Reddedildi' && <button className="btn-ikincil px-2.5 py-1 text-xs" disabled={karar.isPending} onClick={() => karar.mutate({ id: o.id, durum: 'Reddedildi' })}><X className="h-3.5 w-3.5" /> Reddet</button>}
                      </>
                    )}
                  </div>
                )}
              </li>
            ))}
          </ol>
        )}
    </section>
  )
}
