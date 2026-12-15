import { useMemo, useRef, useState } from 'react'
import { Link } from 'react-router-dom'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { AlertTriangle, BookOpen, CheckCircle2, ChevronDown, ChevronRight, CloudDownload, Download, FileUp, Globe, Loader2, Save, Upload, UserCheck } from 'lucide-react'
import Sayfa from '../../components/layout/Sayfa'
import { Uyari } from '../../components/form'
import { api, dosyaIndir, hataMesaji } from '../../lib/api'
import { bildir } from '../../lib/bildirim'
import { tanimSorgulari } from '../../lib/tanimlar'

type Durum = 'Yeni' | 'Degisen' | 'Kilitli' | 'Ayni' | 'BaskaDonem' | 'Hatali' | 'Cakisma'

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
  /** Bologna'daki öğretim elemanı adı ve sistemdeki eşleşmesi */
  ogretimElemani: string | null
  ekipDurumu: EkipDurumu | null
  onerilenEgitmenId: number | null
  onerilenEgitmen: string | null
  mevcutSorumlu: string | null
}

type EkipDurumu = 'Atanacak' | 'Ayni' | 'Farkli' | 'Bulunamadi' | 'Belirsiz'

interface AktarimOnizleme { akademikYil: string; donem: string; ogretimTuru: string; dersler: AktarimSatiri[]; uyarilar: string[] }
interface AktarimSonucu { acilan: number; guncellenen: number; atlanan: number; uyarilar: string[]; ekipAtanan: number }
interface BolognaKaynak { adres: string; programKodu: string | null; tamAdres: string | null; hazirListeTarihi: string | null }

const durumBilgisi: Record<Durum, { ad: string; renk: string; secilebilir: boolean }> = {
  Yeni: { ad: 'Yeni', renk: 'bg-emerald-100 text-emerald-800', secilebilir: true },
  Degisen: { ad: 'Değişen', renk: 'bg-amber-100 text-amber-800', secilebilir: true },
  Kilitli: { ad: 'Kilitli (rapor gönderilmiş)', renk: 'bg-violet-100 text-violet-800', secilebilir: false },
  Ayni: { ad: 'Aynı', renk: 'bg-slate-100 text-slate-700', secilebilir: false },
  BaskaDonem: { ad: 'Başka dönem', renk: 'bg-slate-100 text-slate-500', secilebilir: false },
  Hatali: { ad: 'Hatalı', renk: 'bg-red-100 text-red-700', secilebilir: false },
  Cakisma: { ad: 'Çakışma', renk: 'bg-red-100 text-red-700', secilebilir: false },
}
const secimSinifi = 'rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20'

/**
 * "Bologna'dan Dersleri Getir" (bölüm başkanı). Dersler Bologna sisteminden canlı çekilir (yedek yol: Excel şablonu): önce her ders seçilen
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
  // Bologna'daki öğretim elemanı, ekibi olmayan derse sorumlu olarak atansın mı
  const [ekipAta, setEkipAta] = useState(true)
  /** Bilgileri aynı ders yalnızca sorumlu ataması için seçilebilir */
  const secilebilir = (d: AktarimSatiri) => durumBilgisi[d.durum].secilebilir || (ekipAta && d.durum === 'Ayni' && d.ekipDurumu === 'Atanacak')
  const dosyaGirdisi = useRef<HTMLInputElement>(null)
  // Önizlemenin kaynağı: Bologna sistemi (canlı) veya Excel şablonu; uygulama aynı kaynakla yapılır
  const [kaynakTuru, setKaynakTuru] = useState<'canli' | 'excel'>('canli')
  const kaynak = useQuery({ queryKey: ['bologna-kaynak'], queryFn: async () => (await api.get<BolognaKaynak>('/birim/bologna/kaynak')).data })
  const [adresTaslak, setAdresTaslak] = useState<string | null>(null)
  const adres = adresTaslak ?? kaynak.data?.tamAdres ?? ''
  const adresKaydet = useMutation({
    meta: { bildirim: 'Bologna program adresi kaydedildi' },
    mutationFn: async () => (await api.put<BolognaKaynak>('/birim/bologna/kaynak', { programKodu: adres })).data,
    onSuccess: (k) => { queryClient.setQueryData(['bologna-kaynak'], k); setAdresTaslak(null) },
  })

  const varsayilan = acikDonemler.find((d) => d.guncel) ?? acikDonemler[0]
  const secilenDonem = donemAnahtari || (varsayilan ? `${varsayilan.akademikYil}|${varsayilan.donem}` : '')
  const [yil, donem] = secilenDonem.split('|')

  const form = (secilenler?: string[], d: File | null = dosya) => {
    const f = new FormData()
    f.append('dosya', d!)
    f.append('akademikYil', yil)
    f.append('donem', donem)
    f.append('ogretimTuru', ogretimTuru)
    if (secilenler) f.append('secilenler', secilenler.join(','))
    if (secilenler) f.append('ekipAta', String(ekipAta))
    return f
  }

  const onizle = useMutation({
    /** hazir: dosya seçmek yerine Bologna sitesinin sistemdeki hazır kopyası karşılaştırılır */
    mutationFn: async ({ hazir }: { hazir: boolean }) => {
      let d = dosya
      if (hazir) {
        const { data } = await api.get<Blob>('/birim/bologna/hazir-liste', { responseType: 'blob' })
        d = new File([data], 'Bologna_Hazir_Ders_Listesi.xlsx')
        setDosya(d)
      }
      return (await api.post<AktarimOnizleme>('/birim/bologna/onizle', form(undefined, d))).data
    },
    onSuccess: (o) => {
      setKaynakTuru('excel')
      setOnizleme(o)
      setSonuc(null)
      setSecili(new Set(o.dersler.filter(secilebilir).map((d) => d.kod)))
    },
  })
  // Canlı: Bologna'da açılmamış seçmeliler de "Yeni" gelir; yalnızca değişenler hazır seçilir, açılacak yeni dersleri başkan işaretler
  const canliOnizle = useMutation({
    mutationFn: async () => (await api.post<AktarimOnizleme>('/birim/bologna/canli/onizle', { akademikYil: yil, donem, ogretimTuru })).data,
    onSuccess: (o) => {
      setKaynakTuru('canli')
      setOnizleme(o)
      setSonuc(null)
      setSecili(new Set(o.dersler.filter((d) => d.durum === 'Degisen' || (ekipAta && d.durum === 'Ayni' && d.ekipDurumu === 'Atanacak')).map((d) => d.kod)))
    },
  })
  const uygula = useMutation({
    mutationFn: async () => (kaynakTuru === 'canli'
      ? await api.post<AktarimSonucu>('/birim/bologna/canli/uygula', { akademikYil: yil, donem, ogretimTuru, secilenler: [...secili], ekipAta })
      : await api.post<AktarimSonucu>('/birim/bologna/uygula', form([...secili]))).data,
    onSuccess: (s) => {
      setSonuc(s)
      setOnizleme(null)
      bildir(`${s.acilan} ders açıldı, ${s.guncellenen} ders güncellendi${s.ekipAtanan > 0 ? `, ${s.ekipAtanan} derse sorumlu atandı` : ''}.`)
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
        <div data-rehber="bologna-aktarim-donem" className="flex flex-wrap items-end gap-3">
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
        </div>
        <p className="text-xs text-selcuk-metin-soluk">Tek yarıyıllar güz, çift yarıyıllar bahar dönemine aittir; yalnızca seçilen döneme ait dersler getirilir.</p>
        {acikDonemler.length === 0 && donemler.isSuccess && <Uyari tur="uyari">Açık akademik dönem yok; aktarım yalnızca açık döneme yapılır.</Uyari>}

        <div data-rehber="bologna-aktarim-canli" className="rounded-lg border border-selcuk-mavi/30 bg-blue-50/40 p-4">
          <h2 className="flex items-center gap-2 font-semibold text-selcuk-lacivert"><Globe className="h-4 w-4" /> Bologna sisteminden (canlı)</h2>
          <p className="mt-0.5 text-xs text-selcuk-metin-soluk">
            Dersler, öğrenme çıktıları ve program çıktısı ilişkileri bölümün Bologna Bilgi Paketi sayfasından doğrudan okunur ({kaynak.data?.adres ?? 'Bologna'}).
          </p>
          <div className="mt-3 flex flex-wrap items-end gap-2">
            <label className="min-w-[320px] flex-1 text-xs font-semibold text-selcuk-metin-soluk">
              <span className="mb-1 block">Bölümün Bologna program adresi</span>
              <input className={`${secimSinifi} w-full`} value={adres} onChange={(e) => setAdresTaslak(e.target.value)}
                placeholder={`${kaynak.data?.adres ?? 'https://bolognayeni.selcuk.edu.tr'}/teknoloji_fakultesi-bilgisayar_muhendisligi/dersler`} />
            </label>
            <button className="btn-ikincil" disabled={!adres || adresTaslak === null || adresKaydet.isPending} onClick={() => adresKaydet.mutate()}>
              {adresKaydet.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Save className="h-4 w-4" />} Kaydet
            </button>
            <button data-rehber="bologna-aktarim-getir" className="btn-birincil" disabled={!kaynak.data?.programKodu || adresTaslak !== null || !secilenDonem || canliOnizle.isPending} onClick={() => canliOnizle.mutate()}>
              {canliOnizle.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <CloudDownload className="h-4 w-4" />} Bologna'dan Getir
            </button>
          </div>
          {canliOnizle.isPending && <p className="mt-2 text-xs text-selcuk-metin-soluk">Bologna sisteminden dersler okunuyor…</p>}
          {adresKaydet.isError && <div className="mt-2"><Uyari tur="hata">{hataMesaji(adresKaydet.error)}</Uyari></div>}
          {canliOnizle.isError && <div className="mt-2"><Uyari tur="hata">{hataMesaji(canliOnizle.error)}</Uyari></div>}
        </div>

        {kaynak.data?.hazirListeTarihi && (
          <div data-rehber="bologna-aktarim-hazir" className="rounded-lg border border-slate-200 p-4">
            <h2 className="flex items-center gap-2 font-semibold text-selcuk-lacivert"><BookOpen className="h-4 w-4" /> Hazır ders listesiyle (Bologna'ya ulaşılamazsa)</h2>
            <p className="mt-0.5 text-xs text-selcuk-metin-soluk">
              Bölümün Bologna sayfasının {new Date(kaynak.data.hazirListeTarihi).toLocaleDateString('tr-TR')} tarihli kopyası sistemde hazırdır; dosya yüklemeniz gerekmez.
              Dersler, öğrenme çıktıları ve öğretim elemanları aynı karşılaştırma ekranına gelir.
            </p>
            <button className="btn-ikincil mt-3" disabled={!secilenDonem || onizle.isPending} onClick={() => onizle.mutate({ hazir: true })}>
              {onizle.isPending && onizle.variables?.hazir ? <Loader2 className="h-4 w-4 animate-spin" /> : <BookOpen className="h-4 w-4" />} Hazır Listeyle Karşılaştır
            </button>
            {onizle.isError && onizle.variables?.hazir && <div className="mt-2"><Uyari tur="hata">{hataMesaji(onizle.error)}</Uyari></div>}
          </div>
        )}

        <div data-rehber="bologna-aktarim-excel" className="rounded-lg border border-slate-200 p-4">
          <h2 className="font-semibold text-selcuk-lacivert">Excel şablonuyla (Bologna'ya ulaşılamazsa)</h2>
          <div className="mt-3 flex flex-wrap items-end gap-3">
          <button className="btn-ikincil" onClick={() => dosyaIndir('/birim/bologna/sablon', 'Bologna_Ders_Listesi.xlsx')}>
            <Download className="h-4 w-4" /> Şablonu İndir
          </button>
          <button className="btn-ikincil" onClick={() => dosyaGirdisi.current?.click()}>
            <FileUp className="h-4 w-4" /> {dosya ? dosya.name : 'Dosya Seç (.xlsx)'}
          </button>
          <input ref={dosyaGirdisi} type="file" accept=".xlsx" className="hidden" onChange={(e) => { setDosya(e.target.files?.[0] ?? null); setOnizleme(null); e.target.value = '' }} />
          <button className="btn-birincil" disabled={!dosya || !secilenDonem || onizle.isPending} onClick={() => onizle.mutate({ hazir: false })}>
            {onizle.isPending && !onizle.variables?.hazir ? <Loader2 className="h-4 w-4 animate-spin" /> : <Upload className="h-4 w-4" />} Karşılaştır
          </button>
          </div>
          <p className="mt-2 text-xs text-selcuk-metin-soluk">Şablon bölümün mevcut derslerinin en son bilgileriyle doludur; düzenleyip yükleyin.</p>
          {onizle.isError && !onizle.variables?.hazir && <div className="mt-2"><Uyari tur="hata">{hataMesaji(onizle.error)}</Uyari></div>}
        </div>
      </section>

      {sonuc && (
        <div className="mt-5">
          <Uyari tur="basari">
            <b>{sonuc.acilan}</b> ders açıldı, <b>{sonuc.guncellenen}</b> ders güncellendi{sonuc.atlanan > 0 && <>, {sonuc.atlanan} ders atlandı</>}
            {sonuc.ekipAtanan > 0 && <>, <b>{sonuc.ekipAtanan}</b> derse Bologna'daki öğretim elemanı sorumlu olarak atandı</>}.
            Sorumlusu atanmamış derslere öğretim elemanını <Link to="/birim" className="font-semibold underline">Bölüm Panosu</Link>'ndaki "Ekibi düzenle" ile atayın.
            {sonuc.uyarilar.length > 0 && <ul className="mt-1 list-disc pl-5">{sonuc.uyarilar.map((u) => <li key={u}>{u}</li>)}</ul>}
          </Uyari>
        </div>
      )}

      {onizleme && (
        <section data-rehber="bologna-aktarim-karsilastirma" className="kart mt-5 overflow-x-auto">
          <div className="flex flex-wrap items-center gap-2 border-b border-slate-100 px-5 py-3">
            <h2 className="mr-2 font-bold text-selcuk-lacivert">Karşılaştırma <span className="text-xs font-normal text-selcuk-metin-soluk">({kaynakTuru === 'canli' ? 'Bologna sisteminden' : onizle.variables?.hazir ? 'hazır listeden' : 'Excel şablonundan'})</span></h2>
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
                <th className="px-3 py-2">Değişiklikler</th><th className="px-3 py-2">Öğretim elemanı (Bologna)</th>
              </tr>
            </thead>
            <tbody>
              {onizleme.dersler.map((d) => {
                const b = durumBilgisi[d.durum]
                return (
                  <tr key={d.kod} className="border-b border-slate-100 align-top last:border-0">
                    <td className="px-5 py-2.5">
                      {secilebilir(d) && (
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
                      {d.hatalar.length > 0 && <ul className={`list-disc pl-4 ${d.durum === 'Kilitli' ? 'text-violet-800' : 'text-red-700'}`}>{d.hatalar.map((h) => <li key={h}>{h}</li>)}</ul>}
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
                    <td className="px-3 py-2.5 text-xs"><EkipOnerisi d={d} ata={ekipAta} /></td>
                  </tr>
                )
              })}
            </tbody>
          </table>
          <div className="flex flex-wrap items-center justify-end gap-3 border-t border-slate-100 px-5 py-3">
            {onizleme.dersler.some((d) => d.ekipDurumu === 'Atanacak') && (
              <label data-rehber="bologna-aktarim-ekip" className="mr-auto flex items-center gap-2 text-sm"
                title="Bologna'daki öğretim elemanı sistemde bulunduysa ve dersin ekibi yoksa sorumlu olarak atanır. Mevcut ekip değiştirilmez.">
                <input type="checkbox" className="h-4 w-4 accent-selcuk-mavi" checked={ekipAta} onChange={(e) => setEkipAta(e.target.checked)} />
                Bologna'daki öğretim elemanlarını sorumlu olarak ata ({onizleme.dersler.filter((d) => d.ekipDurumu === 'Atanacak').length} ders)
              </label>
            )}
            {uygula.isError && <span className="text-sm text-red-600">{hataMesaji(uygula.error)}</span>}
            <button className="text-xs font-semibold text-selcuk-mavi" onClick={() => setSecili(new Set(onizleme.dersler.filter(secilebilir).map((d) => d.kod)))}>Seçilebilenlerin tümünü seç</button>
            <button className="text-xs font-semibold text-selcuk-mavi" onClick={() => setSecili(new Set())}>Seçimi temizle</button>
            <span className="text-xs text-selcuk-metin-soluk">{secili.size} ders seçildi</span>
            <button data-rehber="bologna-aktarim-uygula" className="btn-birincil" disabled={secili.size === 0 || uygula.isPending} onClick={() => uygula.mutate()}>
              {uygula.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <CheckCircle2 className="h-4 w-4" />} Seçilenleri Aktar
            </button>
          </div>
        </section>
      )}
    </Sayfa>
  )
}

/** Bologna'daki öğretim elemanı ve sistemdeki eşleşmesi: atanacak, zaten sorumlu, başka sorumlu var, bulunamadı veya belirsiz */
function EkipOnerisi({ d, ata }: { d: AktarimSatiri; ata: boolean }) {
  if (!d.ogretimElemani) return <span className="text-slate-400">—</span>
  const ad = <div className="text-selcuk-metin-soluk">{d.ogretimElemani}</div>
  switch (d.ekipDurumu) {
    case 'Atanacak':
      return (
        <>
          {ad}
          <div className={`mt-0.5 inline-flex items-center gap-1 font-semibold ${ata ? 'text-emerald-700' : 'text-selcuk-metin-soluk'}`}>
            <UserCheck className="h-3.5 w-3.5" /> {d.onerilenEgitmen} {ata ? 'sorumlu atanacak' : '(atanmayacak)'}
          </div>
        </>
      )
    case 'Ayni':
      return <>{ad}<div className="mt-0.5 text-selcuk-metin-soluk">Zaten dersin sorumlusu.</div></>
    case 'Farkli':
      return <>{ad}<div className="mt-0.5 text-amber-700">Dersin sorumlusu {d.mevcutSorumlu ?? 'başka bir öğretim elemanı'}; ekip değiştirilmez.</div></>
    case 'Belirsiz':
      return <>{ad}<div className="mt-0.5 text-amber-700">Bu adda birden çok hesap var; ekibi elle atayın.</div></>
    default:
      return <>{ad}<div className="mt-0.5 text-amber-700">Sistemde bu adda öğretim elemanı yok.</div></>
  }
}
