import { useMemo, useRef, useState } from 'react'
import { Link } from 'react-router-dom'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { AlertTriangle, CheckCircle2, ChevronDown, ChevronRight, Download, FileUp, Loader2, Upload } from 'lucide-react'
import Sayfa from '../../components/layout/Sayfa'
import { Uyari } from '../../components/form'
import { api, dosyaIndir, hataMesaji } from '../../lib/api'
import { bildir } from '../../lib/bildirim'
import { tanimSorgulari } from '../../lib/tanimlar'

type Durum = 'Yeni' | 'Degisen' | 'Ayni' | 'BaskaDonem' | 'Hatali' | 'Cakisma'

interface AktarimSatiri {
  kod: string
  ad: string
  yariyil: number | null
  durum: Durum
  dersId: number | null
  degisiklikler: string[]
  oncekiDonem: string | null
  hatalar: string[]
  ciktiSayisi: number
}

interface AktarimOnizleme { akademikYil: string; donem: string; ogretimTuru: string; dersler: AktarimSatiri[]; uyarilar: string[] }
interface AktarimSonucu { acilan: number; guncellenen: number; atlanan: number; uyarilar: string[] }

const durumBilgisi: Record<Durum, { ad: string; renk: string; secilebilir: boolean }> = {
  Yeni: { ad: 'Yeni', renk: 'bg-emerald-100 text-emerald-800', secilebilir: true },
  Degisen: { ad: 'Değişen', renk: 'bg-amber-100 text-amber-800', secilebilir: true },
  Ayni: { ad: 'Aynı', renk: 'bg-slate-100 text-slate-700', secilebilir: false },
  BaskaDonem: { ad: 'Başka dönem', renk: 'bg-slate-100 text-slate-500', secilebilir: false },
  Hatali: { ad: 'Hatalı', renk: 'bg-red-100 text-red-700', secilebilir: false },
  Cakisma: { ad: 'Çakışma', renk: 'bg-red-100 text-red-700', secilebilir: false },
}
const secimSinifi = 'rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20'

/**
 * "Bologna'dan Dersleri Getir" (bölüm başkanı). Bölümün Bologna ders listesi şablonla toplu aktarılır: önce her ders seçilen
 * dönemdeki (yoksa önceki dönemdeki) kayıtla alan alan karşılaştırılır, bölüm başkanı seçtiklerini onaylayınca dersler açılır veya
 * güncellenir. Geçmiş ve arşivdeki dönemler değişmez.
 */
export default function BolognaAktarim() {
  const queryClient = useQueryClient()
  const donemler = useQuery(tanimSorgulari.donemler)
  const acikDonemler = (donemler.data ?? []).filter((d) => d.durum === 'Acik')
  const [donemAnahtari, setDonemAnahtari] = useState('')
  const [ogretimTuru, setOgretimTuru] = useState('NormalOgretim')
  const [dosya, setDosya] = useState<File | null>(null)
  const [onizleme, setOnizleme] = useState<AktarimOnizleme | null>(null)
  const [secili, setSecili] = useState<Set<string>>(new Set())
  const [acik, setAcik] = useState<Record<string, boolean>>({})
  const [sonuc, setSonuc] = useState<AktarimSonucu | null>(null)
  const dosyaGirdisi = useRef<HTMLInputElement>(null)

  const varsayilan = acikDonemler.find((d) => d.guncel) ?? acikDonemler[0]
  const secilenDonem = donemAnahtari || (varsayilan ? `${varsayilan.akademikYil}|${varsayilan.donem}` : '')
  const [yil, donem] = secilenDonem.split('|')

  const form = (secilenler?: string[]) => {
    const f = new FormData()
    f.append('dosya', dosya!)
    f.append('akademikYil', yil)
    f.append('donem', donem)
    f.append('ogretimTuru', ogretimTuru)
    if (secilenler) f.append('secilenler', secilenler.join(','))
    return f
  }

  const onizle = useMutation({
    mutationFn: async () => (await api.post<AktarimOnizleme>('/birim/bologna/onizle', form())).data,
    onSuccess: (o) => {
      setOnizleme(o)
      setSonuc(null)
      setSecili(new Set(o.dersler.filter((d) => durumBilgisi[d.durum].secilebilir).map((d) => d.kod)))
    },
  })
  const uygula = useMutation({
    mutationFn: async () => (await api.post<AktarimSonucu>('/birim/bologna/uygula', form([...secili]))).data,
    onSuccess: (s) => {
      setSonuc(s)
      setOnizleme(null)
      bildir(`${s.acilan} ders açıldı, ${s.guncellenen} ders güncellendi.`)
      queryClient.invalidateQueries({ queryKey: ['birim'] })
      queryClient.invalidateQueries({ queryKey: ['birim-raporu'] })
    },
  })

  const sayilar = useMemo(() => {
    const s: Partial<Record<Durum, number>> = {}
    onizleme?.dersler.forEach((d) => { s[d.durum] = (s[d.durum] ?? 0) + 1 })
    return s
  }, [onizleme])

  return (
    <Sayfa breadcrumb={[{ etiket: 'Sınav Değerlendirme Sistemi' }, { etiket: 'Bölüm Panosu', yol: '/birim' }, { etiket: "Bologna'dan Dersleri Getir" }]}>
      <h1 className="text-2xl font-bold text-selcuk-lacivert">Bologna'dan Dersleri Getir</h1>
      <p className="mt-1 max-w-3xl text-sm text-selcuk-metin-soluk">
        Bölümün Bologna ders listesini (kod, ad, yarıyıl, kredi, AKTS, saatler, öğrenme çıktıları ve program çıktısı katkıları) toplu aktarın.
        Her ders önce mevcut kayıtla karşılaştırılır; yalnızca onayladığınız dersler açılır veya güncellenir. Geçmiş ve arşivdeki dönemler değişmez.
      </p>

      <section className="kart mt-5 space-y-4 p-5">
        <div className="flex flex-wrap items-end gap-3">
          <button className="btn-ikincil" onClick={() => dosyaIndir('/birim/bologna/sablon', 'Bologna_Ders_Listesi.xlsx')}>
            <Download className="h-4 w-4" /> Şablonu İndir
          </button>
          <span className="text-xs text-selcuk-metin-soluk">Şablon bölümün mevcut derslerinin en son bilgileriyle doludur; düzenleyip yükleyin.</span>
        </div>
        <div className="flex flex-wrap items-end gap-3">
          <label className="text-xs font-semibold text-selcuk-metin-soluk">
            <span className="mb-1 block">Aktarılacak dönem</span>
            <select className={secimSinifi} value={secilenDonem} onChange={(e) => { setDonemAnahtari(e.target.value); setOnizleme(null) }}>
              {acikDonemler.map((d) => <option key={d.id} value={`${d.akademikYil}|${d.donem}`}>{d.ad}{d.guncel ? ' (güncel)' : ''}</option>)}
            </select>
          </label>
          <label className="text-xs font-semibold text-selcuk-metin-soluk">
            <span className="mb-1 block">Öğretim türü</span>
            <select className={secimSinifi} value={ogretimTuru} onChange={(e) => { setOgretimTuru(e.target.value); setOnizleme(null) }}>
              <option value="NormalOgretim">Normal öğretim</option>
              <option value="IkinciOgretim">İkinci öğretim</option>
            </select>
          </label>
          <button className="btn-ikincil" onClick={() => dosyaGirdisi.current?.click()}>
            <FileUp className="h-4 w-4" /> {dosya ? dosya.name : 'Dosya Seç (.xlsx)'}
          </button>
          <input ref={dosyaGirdisi} type="file" accept=".xlsx" className="hidden" onChange={(e) => { setDosya(e.target.files?.[0] ?? null); setOnizleme(null); e.target.value = '' }} />
          <button className="btn-birincil" disabled={!dosya || !secilenDonem || onizle.isPending} onClick={() => onizle.mutate()}>
            {onizle.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Upload className="h-4 w-4" />} Karşılaştır
          </button>
        </div>
        <p className="text-xs text-selcuk-metin-soluk">Tek yarıyıllar güz, çift yarıyıllar bahar dönemine aittir; seçilen döneme ait olmayan dersler atlanır.</p>
        {acikDonemler.length === 0 && donemler.isSuccess && <Uyari tur="uyari">Açık akademik dönem yok; aktarım yalnızca açık döneme yapılır.</Uyari>}
        {onizle.isError && <Uyari tur="hata">{hataMesaji(onizle.error)}</Uyari>}
      </section>

      {sonuc && (
        <div className="mt-5">
          <Uyari tur="basari">
            <b>{sonuc.acilan}</b> ders açıldı, <b>{sonuc.guncellenen}</b> ders güncellendi{sonuc.atlanan > 0 && <>, {sonuc.atlanan} ders atlandı</>}.
            Yeni açılan derslere öğretim elemanını <Link to="/birim" className="font-semibold underline">Bölüm Panosu</Link>'ndaki "Ekibi düzenle" ile atayın.
            {sonuc.uyarilar.length > 0 && <ul className="mt-1 list-disc pl-5">{sonuc.uyarilar.map((u) => <li key={u}>{u}</li>)}</ul>}
          </Uyari>
        </div>
      )}

      {onizleme && (
        <section className="kart mt-5 overflow-x-auto">
          <div className="flex flex-wrap items-center gap-2 border-b border-slate-100 px-5 py-3">
            <h2 className="mr-2 font-bold text-selcuk-lacivert">Karşılaştırma</h2>
            {(Object.keys(durumBilgisi) as Durum[]).filter((d) => sayilar[d]).map((d) => (
              <span key={d} className={`rounded-full px-2 py-0.5 text-xs font-semibold ${durumBilgisi[d].renk}`}>{durumBilgisi[d].ad}: {sayilar[d]}</span>
            ))}
          </div>
          {onizleme.uyarilar.length > 0 && (
            <div className="border-b border-slate-100 px-5 py-2 text-xs text-amber-800">
              {onizleme.uyarilar.map((u) => <div key={u} className="flex gap-1"><AlertTriangle className="mt-0.5 h-3 w-3 shrink-0" /> {u}</div>)}
            </div>
          )}
          <table className="w-full min-w-[760px] text-sm">
            <thead className="text-left text-xs font-semibold text-selcuk-metin-soluk">
              <tr className="border-b border-slate-100">
                <th className="w-10 px-5 py-2" /><th className="py-2 pr-3">Ders</th><th className="px-3 py-2">Yarıyıl</th><th className="px-3 py-2">Durum</th>
                <th className="px-3 py-2">Değişiklikler</th>
              </tr>
            </thead>
            <tbody>
              {onizleme.dersler.map((d) => {
                const b = durumBilgisi[d.durum]
                return (
                  <tr key={d.kod} className="border-b border-slate-100 align-top last:border-0">
                    <td className="px-5 py-2.5">
                      {b.secilebilir && (
                        <input type="checkbox" aria-label={`${d.kod} aktar`} checked={secili.has(d.kod)}
                          onChange={(e) => setSecili((s) => { const n = new Set(s); if (e.target.checked) n.add(d.kod); else n.delete(d.kod); return n })} />
                      )}
                    </td>
                    <td className="py-2.5 pr-3">
                      <span className="font-mono text-xs">{d.kod}</span> <span className="font-semibold">{d.ad}</span>
                      <div className="text-xs text-selcuk-metin-soluk">{d.ciktiSayisi} öğrenme çıktısı</div>
                    </td>
                    <td className="px-3 py-2.5 text-xs">{d.yariyil ?? '—'}</td>
                    <td className="px-3 py-2.5"><span className={`rounded-full px-2 py-0.5 text-xs font-semibold ${b.renk}`}>{b.ad}</span></td>
                    <td className="px-3 py-2.5 text-xs">
                      {d.hatalar.length > 0 && <ul className="list-disc pl-4 text-red-700">{d.hatalar.map((h) => <li key={h}>{h}</li>)}</ul>}
                      {d.durum === 'Yeni' && <div className="text-selcuk-metin-soluk">{d.oncekiDonem ? `Bu dönem yeni; ${d.oncekiDonem} kaydına göre:` : 'Daha önce açılmamış ders.'}</div>}
                      {d.durum === 'Ayni' && <span className="text-selcuk-metin-soluk">Kayıtlı bilgilerle aynı.</span>}
                      {d.durum === 'BaskaDonem' && <span className="text-selcuk-metin-soluk">Yarıyılı seçilen döneme ait değil; atlanır.</span>}
                      {d.degisiklikler.length > 0 && (
                        <button className="mt-0.5 flex items-center gap-1 font-semibold text-selcuk-mavi" onClick={() => setAcik((o) => ({ ...o, [d.kod]: !o[d.kod] }))}>
                          {acik[d.kod] ? <ChevronDown className="h-3.5 w-3.5" /> : <ChevronRight className="h-3.5 w-3.5" />} {d.degisiklikler.length} değişiklik
                        </button>
                      )}
                      {acik[d.kod] && <ul className="mt-1 list-disc space-y-0.5 pl-5">{d.degisiklikler.map((x) => <li key={x}>{x}</li>)}</ul>}
                    </td>
                  </tr>
                )
              })}
            </tbody>
          </table>
          <div className="flex flex-wrap items-center justify-end gap-3 border-t border-slate-100 px-5 py-3">
            {uygula.isError && <span className="text-sm text-red-600">{hataMesaji(uygula.error)}</span>}
            <span className="text-xs text-selcuk-metin-soluk">{secili.size} ders seçildi</span>
            <button className="btn-birincil" disabled={secili.size === 0 || uygula.isPending} onClick={() => uygula.mutate()}>
              {uygula.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <CheckCircle2 className="h-4 w-4" />} Seçilenleri Aktar
            </button>
          </div>
        </section>
      )}
    </Sayfa>
  )
}
