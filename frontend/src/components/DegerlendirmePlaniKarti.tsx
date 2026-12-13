import { useState } from 'react'
import { Link } from 'react-router-dom'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ClipboardList, FileCheck2, Loader2, PencilLine, Plus, Save, Trash2 } from 'lucide-react'
import SinavFormatSecimi from './SinavFormatSecimi'
import Modal from './Modal'
import RaporIndir from './RaporIndir'
import { Uyari } from './form'
import { api, hataMesaji } from '../lib/api'
import { bilesenTuruAdi, grupAdi, grupTurleri, planSorgusu, type Bilesen, type BilesenTuru, type DegerlendirmeGrubu, type DegerlendirmePlani } from '../lib/plan'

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
  const [indirHata, setIndirHata] = useState<string | null>(null)
  const [sinavSecimi, setSinavSecimi] = useState<Bilesen | null>(null)
  const p = plan.data

  return (
    <section data-rehber="degerlendirme-plani" className="kart mt-5 p-5">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 className="flex items-center gap-2 font-bold"><ClipboardList className="h-5 w-5 text-selcuk-mavi" /> Değerlendirme Planı</h2>
          <p className="mt-0.5 text-xs text-selcuk-metin-soluk">
            {p?.ozelPlan
              ? 'Dönem notu, ara sınav ve dönem sonu gruplarının ağırlıklı toplamıdır.'
              : 'Bu ders için plan tanımlanmadı; yönetmelikteki vize ve final ağırlıkları kullanılıyor.'}
          </p>
        </div>
        <div className="flex flex-wrap gap-2">
          <RaporIndir rehber="degerlendirme-plani-indir" yol={`/dersler/${dersId}/degerlendirme-plani/rapor`} etiket="Planı İndir" dosyaAdi="Degerlendirme_Plani" belgeAdi="Değerlendirme Planı" onHata={setIndirHata}
            title="Değerlendirme planı belgesi (PDF, Word, Excel)" />
          {p?.duzenleyebilir && (
            <button data-rehber="degerlendirme-plani-duzenle" className="btn-ikincil px-3 py-1.5 text-sm" onClick={() => setDuzenle(true)}>
              <PencilLine className="h-4 w-4" /> {p.ozelPlan ? 'Planı Düzenle' : 'Plan Oluştur'}
            </button>
          )}
        </div>
      </div>
      {indirHata && <div className="mt-3"><Uyari tur="hata">{indirHata}</Uyari></div>}

      {plan.isLoading && <div className="flex justify-center p-4"><Loader2 className="h-5 w-5 animate-spin text-selcuk-mavi" /></div>}
      {plan.isError && <div className="mt-3"><Uyari tur="hata">{hataMesaji(plan.error)}</Uyari></div>}
      {p && (
        <>
          {/* Dönem notuna etki çubuğu */}
          <div className="mt-4 flex h-3 overflow-hidden rounded-full bg-slate-100">
            {(['AraSinav', 'DonemSonu'] as const).flatMap((g) => p.bilesenler.filter((b) => b.grup === g).map((b, i) => (
              <div key={`${g}-${b.id}-${i}`} title={`${b.ad}: dönem notuna %${yuzde(b.etkin)}`} style={{ width: `${b.etkin}%` }}
                className={`${g === 'AraSinav' ? ARA_RENK[i % ARA_RENK.length] : SON_RENK[i % SON_RENK.length]} border-r border-white last:border-0`} />
            )))}
          </div>
          <div className="mt-3 grid grid-cols-1 gap-3 lg:grid-cols-2">
            {(['AraSinav', 'DonemSonu'] as const).map((g) => {
              const liste = p.bilesenler.filter((b) => b.grup === g)
              if (liste.length === 0) return null
              return (
                <div key={g} className={`rounded-lg border p-3 ${g === 'AraSinav' ? 'border-blue-200 bg-blue-50/40' : 'border-violet-200 bg-violet-50/40'}`}>
                  <div className="mb-2 flex items-baseline justify-between gap-2">
                    <h3 className="text-sm font-bold text-selcuk-lacivert">{grupAdi[g]}</h3>
                    <span className="text-xs font-semibold text-selcuk-metin-soluk">
                      dönem notuna <span className="text-base text-selcuk-lacivert">%{g === 'AraSinav' ? p.araGrupAgirligi : p.donemSonuGrupAgirligi}</span>
                    </span>
                  </div>
                  <ul className="space-y-1.5">
                    {liste.map((b, i) => <BilesenSatiri key={`${b.id}-${i}`} b={b} p={p} dersId={dersId} sinavGirebilir={sinavGirebilir} sinavSec={setSinavSecimi} />)}
                  </ul>
                </div>
              )
            })}
          </div>
          {p.bilesenler.filter((b) => b.grup === 'Bonus').map((b) => (
            <div key={b.id} className="mt-3 rounded-lg border border-amber-200 bg-amber-50/50 p-3">
              <div className="mb-1 flex items-baseline justify-between gap-2">
                <h3 className="text-sm font-bold text-amber-900">{grupAdi.Bonus}</h3>
                <span className="text-xs text-amber-900">dönem notuna en fazla <b className="text-base">+{b.agirlik}</b> puan · not 100'ü geçemez</span>
              </div>
              <ul><BilesenSatiri b={b} p={p} dersId={dersId} sinavGirebilir={false} sinavSec={setSinavSecimi} /></ul>
            </div>
          ))}
          <p className="mt-3 text-xs text-selcuk-metin-soluk">
            <b>Hesap:</b> her grubun puanı, gruptaki bileşenlerin grup içi ağırlıklarıyla ortalamasıdır. Dönem notu = Ara Sınav Grubu
            puanı × %{p.araGrupAgirligi} + Dönem Sonu Grubu puanı × %{p.donemSonuGrupAgirligi}
            {p.bilesenler.some((b) => b.grup === 'Bonus') && ' + bonus (en fazla 100)'}. Bütünleme, dönem sonu grubundaki finalin yerine geçer.
            {p.ozelPlan && !p.gruplu && ' Bu plan grup ayrımı olmadan kaydedilmiş; ağırlıklar aynen korunarak gruplar hâlinde gösteriliyor.'}
          </p>
        </>
      )}

      {duzenle && p && <PlanDuzenleyici dersId={dersId} plan={p} kapat={() => setDuzenle(false)} />}
      {sinavSecimi && <SinavFormatSecimi dersId={dersId} yol={`bilesen-${sinavSecimi.id}`} ad={sinavSecimi.ad} kapat={() => setSinavSecimi(null)} />}
    </section>
  )
}

const ARA_RENK = ['bg-blue-500', 'bg-sky-400', 'bg-cyan-500', 'bg-indigo-400']
const SON_RENK = ['bg-violet-500', 'bg-fuchsia-400', 'bg-purple-400', 'bg-pink-400']
const yuzde = (v: number) => v.toLocaleString('tr-TR', { maximumFractionDigits: 2 })

function BilesenSatiri({ b, p, dersId, sinavGirebilir, sinavSec }: {
  b: Bilesen; p: DegerlendirmePlani; dersId: number; sinavGirebilir: boolean; sinavSec: (b: Bilesen) => void
}) {
  const bonus = b.grup === 'Bonus'
  return (
    <li className="flex items-center gap-3 rounded-md border border-slate-200 bg-white px-3 py-2">
      {!bonus && (
        <div className="w-16 shrink-0 leading-tight">
          <div className="text-lg font-bold text-selcuk-lacivert">%{yuzde(b.grupIci)}</div>
          <div className="text-[11px] text-selcuk-metin-soluk" title="Dönem notuna yansıyan pay">notta %{yuzde(b.etkin)}</div>
        </div>
      )}
      <div className="min-w-0 flex-1">
        <div className="truncate text-sm font-semibold">{b.ad}</div>
        <div className="text-xs text-selcuk-metin-soluk">
          {b.sinavBileseni ? 'Notu sınav girişinden gelir'
            : bonus ? `0-${b.agirlik} puan arası girilir · ${b.notSayisi} öğrenciye ek puan verildi`
            : b.sinavYolu ? `${bilesenTuruAdi[b.tur]} · sınav ${b.sinavDurumu === 'Tamamlandi' ? 'tamamlandı' : `girişi ${b.sinavAdimi}/5 adımda`}`
            : `${bilesenTuruAdi[b.tur]} · ${b.notSayisi}/${p.ogrenciSayisi} not girildi`}
        </div>
      </div>
      {!b.sinavBileseni && b.id > 0 && (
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
                {p.notGirebilir ? (bonus ? 'Ek puanları gir' : 'Notları gir') : 'Notlar'}
              </Link>
              {sinavGirebilir && !bonus && b.notSayisi === 0 && (
                <button className="inline-flex items-center gap-1 text-selcuk-mavi hover:underline" onClick={() => sinavSec(b)}
                  title="Optik, açık uçlu veya karma sınav girişi yapın; sınav notu bu bileşenin notu olur">
                  <FileCheck2 className="h-3.5 w-3.5" /> Sınav girişi yap
                </button>
              )}
            </>
          )}
        </div>
      )}
    </li>
  )
}

interface Satir {
  id: number | null
  tur: BilesenTuru
  ad: string
  agirlik: number
  grup: DegerlendirmeGrubu
}

/** Eski (grupsuz) planın ağırlıklarını grup içi tam sayı yüzdelere çevirir; yuvarlama farkı en büyük bileşene eklenir */
function grupIciTamSayi(liste: Bilesen[]): number[] {
  const degerler = liste.map((b) => Math.round(b.grupIci))
  const fark = 100 - degerler.reduce((t, v) => t + v, 0)
  if (liste.length > 0 && fark !== 0) {
    const en = degerler.indexOf(Math.max(...degerler))
    degerler[en] += fark
  }
  return degerler
}

function baslangicSatirlari(plan: DegerlendirmePlani): Satir[] {
  const satirlar: Satir[] = []
  for (const g of ['AraSinav', 'DonemSonu', 'Bonus'] as const) {
    const liste = plan.bilesenler.filter((b) => b.grup === g)
    const ic = g === 'Bonus' ? liste.map((b) => b.agirlik) : grupIciTamSayi(liste)
    liste.forEach((b, i) => satirlar.push({ id: plan.ozelPlan ? b.id : null, tur: b.tur, ad: b.ad, agirlik: ic[i], grup: g }))
  }
  return satirlar
}

function PlanDuzenleyici({ dersId, plan, kapat }: { dersId: number; plan: DegerlendirmePlani; kapat: () => void }) {
  const queryClient = useQueryClient()
  const [satirlar, setSatirlar] = useState<Satir[]>(() => baslangicSatirlari(plan))
  const [araGrup, setAraGrup] = useState(plan.araGrupAgirligi)
  const grupToplami = (g: DegerlendirmeGrubu) => satirlar.filter((s) => s.grup === g).reduce((t, s) => t + (Number(s.agirlik) || 0), 0)
  const araVar = satirlar.some((s) => s.grup === 'AraSinav')
  const kaybolanNot = plan.ozelPlan
    ? plan.bilesenler.filter((b) => !b.sinavBileseni && b.notSayisi > 0 && satirlar.every((s) => s.id !== b.id)).reduce((t, b) => t + b.notSayisi, 0)
    : 0
  const sorunlar: string[] = []
  if (araVar && grupToplami('AraSinav') !== 100) sorunlar.push(`Ara sınav grubu içindeki toplam %${grupToplami('AraSinav')} (olmalı: %100)`)
  if (grupToplami('DonemSonu') !== 100) sorunlar.push(`Dönem sonu grubu içindeki toplam %${grupToplami('DonemSonu')} (olmalı: %100)`)
  if (satirlar.filter((s) => s.tur === 'Final').length !== 1) sorunlar.push('Dönem sonu grubunda tam bir final bulunmalı')
  if (araVar && (araGrup < 1 || araGrup > 99)) sorunlar.push('Ara sınav grubunun ağırlığı %1-99 arasında olmalı')

  const kaydet = useMutation({
    meta: { bildirim: 'Değerlendirme planı kaydedildi' },
    mutationFn: async (govde: unknown) => api.put(`/dersler/${dersId}/degerlendirme-plani`, govde),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['dersler'] })
      await queryClient.invalidateQueries({ queryKey: ['donem', dersId] })
      kapat()
    },
  })

  const guncelle = (i: number, d: Partial<Satir>) => setSatirlar((l) => l.map((s, j) => (j === i ? { ...s, ...d } : s)))
  const yeniAd = (tur: BilesenTuru) => {
    if (tur === 'Vize') return 'Vize'
    if (tur === 'Final') return 'Final'
    if (tur === 'Bonus') return 'Bonus'
    const sayi = satirlar.filter((s) => s.tur === tur).length
    return `${bilesenTuruAdi[tur]} ${sayi + 1}`
  }
  const ekle = (grup: DegerlendirmeGrubu) => {
    const tur: BilesenTuru = grup === 'Bonus' ? 'Bonus' : 'Odev'
    setSatirlar((l) => [...l, { id: null, tur, ad: yeniAd(tur), agirlik: grup === 'Bonus' ? 5 : 10, grup }])
    if (grup === 'AraSinav' && !araVar && araGrup === 0) setAraGrup(40)
  }
  const SIRA: Record<DegerlendirmeGrubu, number> = { AraSinav: 0, DonemSonu: 1, Bonus: 2 }
  const gonder = () => kaydet.mutate({
    araGrupAgirligi: araVar ? araGrup : 0,
    bilesenler: [...satirlar].sort((x, y) => SIRA[x.grup] - SIRA[y.grup]),
  })

  const grupBolumu = (g: DegerlendirmeGrubu) => {
    const toplam = grupToplami(g)
    const indeksler = satirlar.map((s, i) => (s.grup === g ? i : -1)).filter((i) => i >= 0)
    const renk = g === 'AraSinav' ? 'border-blue-200 bg-blue-50/40' : g === 'DonemSonu' ? 'border-violet-200 bg-violet-50/40' : 'border-amber-200 bg-amber-50/50'
    return (
      <div className={`rounded-lg border p-3 ${renk}`}>
        <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
          <h3 className="text-sm font-bold text-selcuk-lacivert">{grupAdi[g]}</h3>
          {g === 'AraSinav' && (
            <label className="flex items-center gap-2 text-xs font-semibold">
              Dönem notuna etkisi
              <span className="relative">
                <input type="number" min={0} max={99} className={`${kutu} w-20 py-1 pr-6`} value={araVar ? araGrup : 0} disabled={!araVar}
                  aria-label="Ara sınav grubunun dönem notuna etkisi" onChange={(e) => setAraGrup(Number(e.target.value))} />
                <span className="pointer-events-none absolute right-2 top-1/2 -translate-y-1/2 text-slate-400">%</span>
              </span>
            </label>
          )}
          {g === 'DonemSonu' && <span className="text-xs font-semibold">Dönem notuna etkisi <b className="text-base text-selcuk-lacivert">%{araVar ? 100 - araGrup : 100}</b></span>}
          {g === 'Bonus' && <span className="text-xs text-amber-900">İsteğe bağlı; dönem notuna eklenir, not 100'ü geçemez</span>}
        </div>
        <div className="space-y-2">
          {indeksler.map((i) => {
            const s = satirlar[i]
            return (
              <div key={i} className="grid grid-cols-[1fr_1fr_96px_36px] items-center gap-2">
                <select className={kutu} value={s.tur} aria-label="Bileşen türü" disabled={g === 'Bonus'}
                  onChange={(e) => { const tur = e.target.value as BilesenTuru; guncelle(i, { tur, ad: s.id ? s.ad : yeniAd(tur) }) }}>
                  {grupTurleri[g].map((t) => <option key={t} value={t}>{bilesenTuruAdi[t]}</option>)}
                </select>
                <input className={kutu} value={s.ad} maxLength={50} aria-label="Bileşen adı" onChange={(e) => guncelle(i, { ad: e.target.value })} />
                <div className="relative">
                  <input type="number" min={1} max={g === 'Bonus' ? 20 : 100} className={`${kutu} ${g === 'Bonus' ? 'pr-12' : 'pr-7'}`} value={s.agirlik}
                    aria-label={g === 'Bonus' ? 'En fazla ek puan' : 'Grup içi ağırlık'} onChange={(e) => guncelle(i, { agirlik: Number(e.target.value) })} />
                  <span className="pointer-events-none absolute right-3 top-1/2 -translate-y-1/2 text-sm text-slate-400">{g === 'Bonus' ? 'puan' : '%'}</span>
                </div>
                <button className="rounded p-1.5 text-red-600 hover:bg-red-50" aria-label={`${s.ad} sil`}
                  onClick={() => setSatirlar((l) => l.filter((_, j) => j !== i))}>
                  <Trash2 className="h-4 w-4" />
                </button>
              </div>
            )
          })}
        </div>
        <div className="mt-2 flex items-center justify-between gap-2">
          {(g !== 'Bonus' || indeksler.length === 0) ? (
            <button className="btn-ikincil px-3 py-1 text-xs" disabled={satirlar.length >= 12} onClick={() => ekle(g)}>
              <Plus className="h-3.5 w-3.5" /> {g === 'Bonus' ? 'Bonus Ekle' : 'Bileşen Ekle'}
            </button>
          ) : <span />}
          {g !== 'Bonus' && indeksler.length > 0 && (
            <span className={`text-xs font-semibold ${toplam === 100 ? 'text-emerald-700' : 'text-red-700'}`}>Grup içi toplam: %{toplam}</span>
          )}
        </div>
      </div>
    )
  }

  return (
    <Modal baslik="Değerlendirme Planı" aciklama="Her grubun içindeki ağırlıklar %100'e tamamlanır; grupların dönem notuna etkisi toplamı %100'dür." kapat={kapat} genis>
      <div className="space-y-3">
        {kaydet.isError && <Uyari tur="hata">{hataMesaji(kaydet.error)}</Uyari>}
        {kaybolanNot > 0 && <Uyari tur="uyari">Çıkarılan bileşenlerde girilmiş {kaybolanNot} not var; kaydederseniz silinecek.</Uyari>}
        {plan.ozelPlan && !plan.gruplu && (
          <Uyari tur="bilgi">Bu plan grup ayrımı olmadan kaydedilmişti; ağırlıklar gruplara çevrildi. Kaydetmeden önce kontrol edin.</Uyari>
        )}
        {grupBolumu('AraSinav')}
        {grupBolumu('DonemSonu')}
        {grupBolumu('Bonus')}
        <p className="text-xs text-selcuk-metin-soluk">
          Örnek: ara sınav grubu %40 (vize %70, proje %20, kısa sınav %10), dönem sonu grubu %60 (final %100). Dönem sonu grubunda tam bir
          final bulunur; bütünleme finalin yerine geçer. Kısa sınav, ödev, proje gibi bileşenlerin notu Excel'den girilebilir ya da plan
          kaydedildikten sonra bileşen için sınav girişi yapılabilir. Bonus, öğrenciye 0 ile belirlenen sınır arasında ek puan verir.
        </p>
        {sorunlar.length > 0 && <ul className="list-disc pl-5 text-xs text-red-700">{sorunlar.map((m) => <li key={m}>{m}</li>)}</ul>}
        <div className="flex flex-wrap justify-between gap-2 border-t border-slate-100 pt-3">
          {plan.ozelPlan ? (
            <button className="btn-ikincil text-sm" disabled={kaydet.isPending} onClick={() => kaydet.mutate([])}>
              Planı kaldır (yönetmelik ağırlıkları)
            </button>
          ) : <span />}
          <div className="flex gap-2">
            <button className="btn-ikincil" onClick={kapat}>Vazgeç</button>
            <button className="btn-birincil" disabled={kaydet.isPending || sorunlar.length > 0} onClick={gonder}>
              {kaydet.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Save className="h-4 w-4" />} Kaydet
            </button>
          </div>
        </div>
      </div>
    </Modal>
  )
}
