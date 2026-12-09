import { useState } from 'react'
import { Link } from 'react-router-dom'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ClipboardList, FileCheck2, Loader2, PencilLine, Plus, Save, Trash2 } from 'lucide-react'
import SinavFormatSecimi from './SinavFormatSecimi'
import Modal from './Modal'
import { Uyari } from './form'
import { api, hataMesaji } from '../lib/api'
import { bilesenTuruAdi, planSorgusu, type Bilesen, type BilesenTuru, type DegerlendirmePlani } from '../lib/plan'

const kutu =
  'w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20'

/**
 * Ders sayfasındaki değerlendirme planı: bileşenler ve ağırlıkları. Sınav dışı bileşenin (kısa sınav, ödev, proje…) notu ya Excel'den
 * girilir ya da bileşen için sınav girişi yapılır (optik/açık uçlu/karma; notu bileşenin notu olur). Sorumlu öğretim elemanı
 * planı düzenler. Plan yoksa yönetmelikteki vize/final ağırlıkları gösterilir.
 * sinavGirebilir: kullanıcı dersin eğitmeni ve dönem arşivde değil.
 */
export default function DegerlendirmePlaniKarti({ dersId, sinavGirebilir = false }: { dersId: number; sinavGirebilir?: boolean }) {
  const plan = useQuery(planSorgusu(dersId))
  const [duzenle, setDuzenle] = useState(false)
  const [sinavSecimi, setSinavSecimi] = useState<Bilesen | null>(null)
  const p = plan.data

  return (
    <section data-rehber="degerlendirme-plani" className="kart mt-5 p-5">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 className="flex items-center gap-2 font-bold"><ClipboardList className="h-5 w-5 text-selcuk-mavi" /> Değerlendirme Planı</h2>
          <p className="mt-0.5 text-xs text-selcuk-metin-soluk">
            {p?.ozelPlan
              ? 'Dönem notu bu bileşenlerin ağırlıklı toplamıdır; bütünleme finalin yerine geçer.'
              : 'Bu ders için plan tanımlanmadı; yönetmelikteki vize ve final ağırlıkları kullanılıyor.'}
          </p>
        </div>
        {p?.duzenleyebilir && (
          <button data-rehber="degerlendirme-plani-duzenle" className="btn-ikincil px-3 py-1.5 text-sm" onClick={() => setDuzenle(true)}>
            <PencilLine className="h-4 w-4" /> {p.ozelPlan ? 'Planı Düzenle' : 'Plan Oluştur'}
          </button>
        )}
      </div>

      {plan.isLoading && <div className="flex justify-center p-4"><Loader2 className="h-5 w-5 animate-spin text-selcuk-mavi" /></div>}
      {plan.isError && <div className="mt-3"><Uyari tur="hata">{hataMesaji(plan.error)}</Uyari></div>}
      {p && (
        <>
          {/* Ağırlık çubuğu */}
          <div className="mt-4 flex h-3 overflow-hidden rounded-full bg-slate-100">
            {p.bilesenler.map((b, i) => (
              <div key={`${b.id}-${i}`} title={`${b.ad} %${b.agirlik}`} style={{ width: `${b.agirlik}%` }}
                className={`${b.sinavBileseni ? (b.tur === 'Vize' ? 'bg-blue-500' : 'bg-violet-500') : ['bg-amber-400', 'bg-emerald-500', 'bg-rose-400', 'bg-cyan-500'][i % 4]} border-r border-white last:border-0`} />
            ))}
          </div>
          <ul className="mt-3 grid gap-2 sm:grid-cols-2 lg:grid-cols-3">
            {p.bilesenler.map((b, i) => (
              <li key={`${b.id}-${i}`} className="flex items-center gap-3 rounded-lg border border-slate-200 px-3 py-2">
                <span className="w-12 shrink-0 text-lg font-bold text-selcuk-lacivert">%{b.agirlik}</span>
                <div className="min-w-0 flex-1">
                  <div className="truncate text-sm font-semibold">{b.ad}</div>
                  <div className="text-xs text-selcuk-metin-soluk">
                    {b.sinavBileseni ? 'Notu sınav girişinden gelir'
                      : b.sinavYolu ? `${bilesenTuruAdi[b.tur]} · sınav ${b.sinavDurumu === 'Tamamlandi' ? 'tamamlandı' : `girişi ${b.sinavAdimi}/5 adımda`}`
                      : `${bilesenTuruAdi[b.tur]} · ${b.notSayisi}/${p.ogrenciSayisi} not girildi`}
                  </div>
                </div>
                {!b.sinavBileseni && (
                  <div className="flex shrink-0 flex-col items-end gap-0.5 text-xs font-semibold">
                    {b.sinavYolu ? (
                      <>
                        <Link to={`/dersler/${dersId}/sinav/${b.sinavYolu}`} className="text-selcuk-mavi hover:underline">
                          {sinavGirebilir ? 'Sınav girişi' : 'Sınav'}
                        </Link>
                        {b.sinavAdimi >= 4 && <Link to={`/dersler/${dersId}/sinav/${b.sinavYolu}/analiz`} className="text-selcuk-mavi hover:underline">Analiz</Link>}
                      </>
                    ) : (
                      <>
                        <Link to={`/dersler/${dersId}/bilesen/${b.id}`} className="text-selcuk-mavi hover:underline">
                          {p.notGirebilir ? 'Notları gir' : 'Notlar'}
                        </Link>
                        {sinavGirebilir && b.notSayisi === 0 && (
                          <button className="inline-flex items-center gap-1 text-selcuk-mavi hover:underline" onClick={() => setSinavSecimi(b)}
                            title="Optik, açık uçlu veya karma sınav girişi yapın; sınav notu bu bileşenin notu olur">
                            <FileCheck2 className="h-3.5 w-3.5" /> Sınav girişi yap
                          </button>
                        )}
                      </>
                    )}
                  </div>
                )}
              </li>
            ))}
          </ul>
        </>
      )}

      {duzenle && p && <PlanDuzenleyici dersId={dersId} plan={p} kapat={() => setDuzenle(false)} />}
      {sinavSecimi && <SinavFormatSecimi dersId={dersId} yol={`bilesen-${sinavSecimi.id}`} ad={sinavSecimi.ad} kapat={() => setSinavSecimi(null)} />}
    </section>
  )
}

interface Satir {
  id: number | null
  tur: BilesenTuru
  ad: string
  agirlik: number
}

function PlanDuzenleyici({ dersId, plan, kapat }: { dersId: number; plan: DegerlendirmePlani; kapat: () => void }) {
  const queryClient = useQueryClient()
  const [satirlar, setSatirlar] = useState<Satir[]>(() =>
    plan.bilesenler.map((b: Bilesen) => ({ id: plan.ozelPlan ? b.id : null, tur: b.tur, ad: b.ad, agirlik: b.agirlik })))
  const toplam = satirlar.reduce((t, s) => t + (Number(s.agirlik) || 0), 0)
  const kaybolanNot = plan.ozelPlan
    ? plan.bilesenler.filter((b) => !b.sinavBileseni && b.notSayisi > 0 && satirlar.every((s) => s.id !== b.id)).reduce((t, b) => t + b.notSayisi, 0)
    : 0

  const kaydet = useMutation({
    meta: { bildirim: 'Değerlendirme planı kaydedildi' },
    mutationFn: async (liste: Satir[]) => api.put(`/dersler/${dersId}/degerlendirme-plani`, liste),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['dersler'] })
      await queryClient.invalidateQueries({ queryKey: ['donem', dersId] })
      kapat()
    },
  })

  const guncelle = (i: number, d: Partial<Satir>) => setSatirlar((l) => l.map((s, j) => (j === i ? { ...s, ...d } : s)))
  const yeniAd = (tur: BilesenTuru) => {
    const ad = bilesenTuruAdi[tur].replace(' (Vize)', '')
    const sayi = satirlar.filter((s) => s.tur === tur).length
    return tur === 'Vize' || tur === 'Final' ? (tur === 'Vize' ? 'Vize' : 'Final') : `${ad} ${sayi + 1}`
  }

  return (
    <Modal baslik="Değerlendirme Planı" aciklama="Bileşen ağırlıklarının toplamı %100 olmalıdır." kapat={kapat} genis>
      <div className="space-y-3">
        {kaydet.isError && <Uyari tur="hata">{hataMesaji(kaydet.error)}</Uyari>}
        {kaybolanNot > 0 && <Uyari tur="uyari">Çıkarılan bileşenlerde girilmiş {kaybolanNot} not var; kaydederseniz silinecek.</Uyari>}
        <div className="space-y-2">
          {satirlar.map((s, i) => (
            <div key={i} className="grid grid-cols-[1fr_1fr_90px_36px] items-center gap-2">
              <select className={kutu} value={s.tur} aria-label="Bileşen türü"
                onChange={(e) => { const tur = e.target.value as BilesenTuru; guncelle(i, { tur, ad: s.id ? s.ad : yeniAd(tur) }) }}>
                {(Object.keys(bilesenTuruAdi) as BilesenTuru[]).map((t) => <option key={t} value={t}>{bilesenTuruAdi[t]}</option>)}
              </select>
              <input className={kutu} value={s.ad} maxLength={50} aria-label="Bileşen adı" onChange={(e) => guncelle(i, { ad: e.target.value })} />
              <div className="relative">
                <input type="number" min={1} max={100} className={`${kutu} pr-7`} value={s.agirlik} aria-label="Ağırlık"
                  onChange={(e) => guncelle(i, { agirlik: Number(e.target.value) })} />
                <span className="pointer-events-none absolute right-3 top-1/2 -translate-y-1/2 text-sm text-slate-400">%</span>
              </div>
              <button className="rounded p-1.5 text-red-600 hover:bg-red-50" aria-label={`${s.ad} sil`}
                onClick={() => setSatirlar((l) => l.filter((_, j) => j !== i))}>
                <Trash2 className="h-4 w-4" />
              </button>
            </div>
          ))}
        </div>
        <div className="flex flex-wrap items-center justify-between gap-3">
          <button className="btn-ikincil px-3 py-1.5 text-sm" disabled={satirlar.length >= 12}
            onClick={() => setSatirlar((l) => [...l, { id: null, tur: 'Odev', ad: yeniAd('Odev'), agirlik: 10 }])}>
            <Plus className="h-4 w-4" /> Bileşen Ekle
          </button>
          <span className={`text-sm font-semibold ${toplam === 100 ? 'text-emerald-700' : 'text-red-700'}`}>Toplam: %{toplam}</span>
        </div>
        <p className="text-xs text-selcuk-metin-soluk">
          Planda tam bir final ve en fazla bir vize bulunur; diğer sınavlar için Kısa Sınav türünü kullanın. Bütünleme finalin yerine geçer.
          Kısa sınav, ödev, proje gibi bileşenlerin notu Excel'den girilebilir ya da plan kaydedildikten sonra bileşen için sınav girişi yapılabilir.
        </p>
        <div className="flex flex-wrap justify-between gap-2 border-t border-slate-100 pt-3">
          {plan.ozelPlan ? (
            <button className="btn-ikincil text-sm" disabled={kaydet.isPending} onClick={() => kaydet.mutate([])}>
              Planı kaldır (yönetmelik ağırlıkları)
            </button>
          ) : <span />}
          <div className="flex gap-2">
            <button className="btn-ikincil" onClick={kapat}>Vazgeç</button>
            <button className="btn-birincil" disabled={kaydet.isPending || toplam !== 100} onClick={() => kaydet.mutate(satirlar)}>
              {kaydet.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Save className="h-4 w-4" />} Kaydet
            </button>
          </div>
        </div>
      </div>
    </Modal>
  )
}
