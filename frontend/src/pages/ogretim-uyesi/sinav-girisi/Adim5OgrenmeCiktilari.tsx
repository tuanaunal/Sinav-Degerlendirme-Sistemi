import { useEffect, useMemo, useRef, useState } from 'react'
import { isAxiosError } from 'axios'
import { useNavigate } from 'react-router-dom'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { BookOpen, Bot, Check, CheckCircle2, ChevronLeft, Download, Info, ListOrdered, Loader2, Plus, RotateCcw, Save, Trash2, Upload, X } from 'lucide-react'
import { Uyari } from '../../../components/form'
import YzUyarisi from '../../../components/YzUyarisi'
import { api, hataMesaji } from '../../../lib/api'
import { sinavAnahtari, type SinavBilgisi } from '../../../lib/sinav'

interface KitapcikEslestirme {
  soruSayisi: number
  gerekli: boolean
  kaydedildi: boolean
  kitapciklar: { kitapcik: string; anaSoruNolari: (number | null)[] }[]
}
interface Cikti {
  id: number
  siraNo: number
  aciklama: string
  sorular: number[]
}
/** Soru–çıktı ilişkisi: her soruda tek birincil; pay, soru puanının bu çıktıya düşen yüzdesi (bir sorunun payları toplamı 100). */
interface Iliski {
  soruNo: number
  ciktiId: number
  duzey: 'Birincil' | 'Ikincil'
  pay: number
  gerekce: string | null
  yzOnerisi: boolean
}
interface CiktiDurumu {
  soruSayisi: number
  kitapcikEslestirmeGerekli: boolean
  kitapcikEslestirmeKaydedildi: boolean
  ciktilar: Cikti[]
  getirilebilecekSayisi: number
  getirilecekDonem: string | null
  iliskiler: Iliski[] | null
  metniOlanSoruSayisi: number
}
interface CiktiOnerisi {
  oneriler: { soruNo: number; iliskiler: Iliski[] }[]
  uyarilar: string[]
  model: string
  cagriId: number
}

/** Bir sorunun ilişkilerine payı eşit böler (son pay yuvarlama farkını alır) ve tek birincil sağlar. */
function esitle(liste: Iliski[]): Iliski[] {
  if (liste.length === 0) return liste
  const pay = Math.round((100 / liste.length) * 100) / 100
  const birincilVar = liste.some((i) => i.duzey === 'Birincil')
  return liste.map((x, k) => ({
    ...x,
    pay: k === liste.length - 1 ? Math.round((100 - pay * (liste.length - 1)) * 100) / 100 : pay,
    duzey: birincilVar ? x.duzey : k === 0 ? 'Birincil' : 'Ikincil',
  }))
}

const toplamPay = (liste: Iliski[]) => Math.round(liste.reduce((t, i) => t + i.pay, 0) * 100) / 100

const secimKutusu =
  'w-14 rounded-md border border-slate-300 bg-white px-1 py-1 text-center text-xs font-semibold focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20'

/** 5. adım: kitapçık soru eşleştirmesi ve öğrenme çıktısı - soru ilişkilendirmesi. "Kaydet ve Analizi Gör" sınavı tamamlar. */
export default function Adim5OgrenmeCiktilari({ sinav, geri }: { sinav: SinavBilgisi; geri: () => void }) {
  return (
    <div className="space-y-5">
      {sinav.kitapcikSayisi > 1 && <KitapcikSoruEslestirme sinav={sinav} />}
      <OgrenmeCiktilari sinav={sinav} geri={geri} />
    </div>
  )
}

/**
 * Sütunlar A kitapçığının soruları; her kitapçık satırında o A sorusunun bu kitapçıkta kaçıncı soru olduğu seçilir.
 * API kitapçık sırasıyla (B'nin i. sorusu → A numarası) çalışır; burada ters çevrilerek gösterilir.
 */
function KitapcikSoruEslestirme({ sinav }: { sinav: SinavBilgisi }) {
  const queryClient = useQueryClient()
  const veri = useQuery({
    queryKey: ['kitapcik-eslestirme', sinav.id],
    queryFn: async () => (await api.get<KitapcikEslestirme>(`/sinavlar/${sinav.id}/kitapcik-eslestirme`)).data,
  })
  const n = sinav.soruSayisi
  // secim[kitapcik][a-1] = o kitapçıktaki soru no
  const [secim, setSecim] = useState<Record<string, (number | null)[]>>({})

  useEffect(() => {
    if (!veri.data) return
    const s: Record<string, (number | null)[]> = {}
    for (const k of veri.data.kitapciklar) {
      const satir = Array<number | null>(n).fill(null)
      k.anaSoruNolari.forEach((a, i) => { if (a) satir[a - 1] = i + 1 })
      s[k.kitapcik] = satir
    }
    setSecim(s)
  }, [veri.data, n])

  const kaydet = useMutation({
    meta: { bildirim: 'Kitapçık eşleştirmesi kaydedildi' },
    mutationFn: async () => {
      const kitapciklar = Object.entries(secim).map(([kitapcik, satir]) => {
        const anaSoruNolari = Array<number | null>(n).fill(null)
        satir.forEach((k, a) => { if (k) anaSoruNolari[k - 1] = a + 1 })
        return { kitapcik, anaSoruNolari }
      })
      return (await api.put<KitapcikEslestirme>(`/sinavlar/${sinav.id}/kitapcik-eslestirme`, { kitapciklar })).data
    },
    onSuccess: (d) => {
      queryClient.setQueryData(['kitapcik-eslestirme', sinav.id], d)
      queryClient.invalidateQueries({ queryKey: ['ogrenme-ciktilari', sinav.id] })
      queryClient.invalidateQueries({ queryKey: ['notlar', sinav.id] })
    },
  })

  const degistir = (k: string, a: number, deger: number | null) =>
    setSecim((s) => ({ ...s, [k]: s[k].map((x, i) => (i === a ? deger : x)) }))
  const eksik = Object.values(secim).reduce((t, satir) => t + satir.filter((x) => !x).length, 0)
  const degisti = veri.data && !kaydet.isPending &&
    JSON.stringify(secim) !== JSON.stringify(Object.fromEntries(veri.data.kitapciklar.map((k) => {
      const satir = Array<number | null>(n).fill(null)
      k.anaSoruNolari.forEach((a, i) => { if (a) satir[a - 1] = i + 1 })
      return [k.kitapcik, satir]
    })))
  const kayitli = veri.data?.kaydedildi && !degisti

  if (veri.isLoading) return <div className="kart flex justify-center p-8"><Loader2 className="h-6 w-6 animate-spin text-selcuk-mavi" /></div>

  return (
    <div data-rehber="sinav5-kitapcik" className="kart p-5 sm:p-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 className="flex items-center gap-2 text-lg font-bold text-selcuk-lacivert">
          <BookOpen className="h-5 w-5" /> Kitapçık Soru Eşleştirme
        </h2>
        <div className="flex items-center gap-2">
          {kayitli ? (
            <span className="flex items-center gap-1 text-sm font-semibold text-emerald-600"><CheckCircle2 className="h-4 w-4" /> Kaydedildi</span>
          ) : (
            <span className="text-xs text-selcuk-metin-soluk">{eksik > 0 ? `${eksik} soru eşleştirilmedi` : 'Tüm numaralar dolduruldu'}</span>
          )}
          <button className="btn-ikincil px-2.5 py-1.5" title="Sırayla doldur (1→1, 2→2…)" aria-label="Sırayla doldur"
            onClick={() => setSecim((s) => Object.fromEntries(Object.keys(s).map((k) => [k, Array.from({ length: n }, (_, i) => i + 1)])))}>
            <ListOrdered className="h-4 w-4" />
          </button>
          <button className="btn-ikincil px-2.5 py-1.5" title="Temizle" aria-label="Temizle"
            onClick={() => setSecim((s) => Object.fromEntries(Object.keys(s).map((k) => [k, Array<number | null>(n).fill(null)])))}>
            <RotateCcw className="h-4 w-4" />
          </button>
          <button className="btn-birincil py-1.5" disabled={eksik > 0 || kaydet.isPending || !!kayitli} onClick={() => kaydet.mutate()}>
            {kaydet.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Save className="h-4 w-4" />} Kaydet
          </button>
        </div>
      </div>
      <p className="mt-1 text-sm text-selcuk-metin-soluk">
        Her A kitapçığı sorusunun diğer kitapçıklarda kaçıncı soru olduğunu seçin. Analizler A kitapçığı sırasına göre yapılır.
      </p>

      {kaydet.isError && <div className="mt-3"><Uyari tur="hata">{hataMesaji(kaydet.error)}</Uyari></div>}

      <div className="mt-4 overflow-x-auto pb-2">
        <table className="text-sm">
          <thead>
            <tr>
              <th className="sticky left-0 bg-white pr-3 text-left text-xs font-semibold text-red-700">A Kitapçık</th>
              {Array.from({ length: n }, (_, i) => <th key={i} className="px-1 pb-1 text-center text-xs font-bold">{i + 1}</th>)}
            </tr>
          </thead>
          <tbody>
            {Object.entries(secim).map(([k, satir]) => {
              const kullanilan = new Set(satir.filter(Boolean))
              return (
                <tr key={k}>
                  <td className="sticky left-0 bg-white pr-3 text-xs font-semibold">{k} Kitapçık</td>
                  {satir.map((deger, a) => (
                    <td key={a} className="px-1 py-1">
                      <select className={`${secimKutusu} ${deger ? 'border-selcuk-altin bg-amber-50' : ''}`} value={deger ?? ''} aria-label={`A${a + 1} için ${k} kitapçığı sorusu`}
                        onChange={(e) => degistir(k, a, e.target.value ? Number(e.target.value) : null)}>
                        <option value="">–</option>
                        {Array.from({ length: n }, (_, i) => i + 1).map((no) => (
                          <option key={no} value={no} disabled={kullanilan.has(no) && no !== deger}>{no}</option>
                        ))}
                      </select>
                    </td>
                  ))}
                </tr>
              )
            })}
          </tbody>
        </table>
      </div>
    </div>
  )
}

function OgrenmeCiktilari({ sinav, geri }: { sinav: SinavBilgisi; geri: () => void }) {
  const queryClient = useQueryClient()
  const navigate = useNavigate()
  const anahtar = ['ogrenme-ciktilari', sinav.id]
  const veri = useQuery({
    queryKey: anahtar,
    queryFn: async () => (await api.get<CiktiDurumu>(`/sinavlar/${sinav.id}/ogrenme-ciktilari`)).data,
  })
  const [yeni, setYeni] = useState('')
  const [iliskiler, setIliskiler] = useState<Iliski[] | null>(null)
  const [oneri, setOneri] = useState<CiktiOnerisi | null>(null)
  const [kabulCagri, setKabulCagri] = useState<number | null>(null)

  useEffect(() => {
    if (veri.data && iliskiler === null) setIliskiler(veri.data.iliskiler ?? [])
  }, [veri.data, iliskiler])

  const islem = useMutation({
    meta: { bildirim: 'Öğrenme çıktıları güncellendi' },
    mutationFn: async (f: () => Promise<{ data: CiktiDurumu }>) => (await f()).data,
    onSuccess: (d) => {
      queryClient.setQueryData(anahtar, d)
      // Silinen çıktının ilişkileri taslaktan da düşer
      setIliskiler((l) => (l ?? []).filter((i) => d.ciktilar.some((c) => c.id === i.ciktiId)))
    },
  })

  // Metni kaydedilmemiş sorular yüklenmiş soru dosyasından okunur; PDF için kişisel veri onayı istenir
  const soruDosyasi = useQuery({
    queryKey: ['sinav', sinav.id, 'soru-dosyasi'],
    queryFn: async () => ((await api.get<{ dosyaAdi: string } | ''>(`/sinavlar/${sinav.id}/soru-dosyasi`)).data || null),
  })
  const [pdfOnayi, setPdfOnayi] = useState(false)
  const oner = useMutation({
    mutationFn: async (onay: boolean) =>
      (await api.post<CiktiOnerisi>(`/sinavlar/${sinav.id}/ogrenme-ciktilari/oneri`, { kisiselVeriYokOnayi: onay })).data,
    onSuccess: (o) => { setOneri(o); setPdfOnayi(false) },
  })
  const onayGerekli = isAxiosError(oner.error) && (oner.error.response?.data as { onayGerekli?: boolean })?.onayGerekli === true
  const soruInput = useRef<HTMLInputElement>(null)
  const soruYukle = useMutation({
    meta: { bildirim: 'Soru dosyası yüklendi' },
    mutationFn: async (f: File) => {
      const form = new FormData()
      form.append('dosya', f)
      return (await api.post(`/sinavlar/${sinav.id}/soru-dosyasi`, form)).data
    },
    onSuccess: () => { oner.reset(); return queryClient.invalidateQueries({ queryKey: ['sinav', sinav.id, 'soru-dosyasi'] }) },
  })
  const oneriYapilabilir = !!veri.data && (veri.data.metniOlanSoruSayisi > 0 || !!soruDosyasi.data)

  const kaydet = useMutation({
    meta: { bildirim: 'Sınav kaydedildi' },
    mutationFn: async (tamamla: boolean) =>
      (await api.put<CiktiDurumu>(`/sinavlar/${sinav.id}/ogrenme-ciktilari/eslestirme`, {
        tamamla,
        eslestirmeler: null,
        iliskiler: iliskiler ?? [],
        yzOneriCagriId: kabulCagri,
      })).data,
    onSuccess: (d, tamamla) => {
      queryClient.setQueryData(anahtar, d)
      setIliskiler(d.iliskiler ?? [])
      if (tamamla) {
        queryClient.setQueryData(sinavAnahtari(sinav.dersId, sinav.yol), { ...sinav, tamamlananAdim: 5, durum: 'Tamamlandi' })
        queryClient.invalidateQueries({ queryKey: ['dersler'] })
        navigate(`/dersler/${sinav.dersId}/sinav/${sinav.yol}/analiz`)
      }
    },
  })

  const kilitli = !!veri.data && veri.data.kitapcikEslestirmeGerekli && !veri.data.kitapcikEslestirmeKaydedildi
  const n = sinav.soruSayisi
  const liste = useMemo(() => iliskiler ?? [], [iliskiler])
  const soruIliskileri = (no: number) => liste.filter((i) => i.soruNo === no)
  const bosCikti = useMemo(() => (veri.data?.ciktilar ?? []).filter((c) => !liste.some((i) => i.ciktiId === c.id)), [veri.data, liste])
  const iliskili = (veri.data?.ciktilar.length ?? 0) - bosCikti.length
  const cokluSorular = [...new Set(liste.map((i) => i.soruNo))].filter((no) => soruIliskileri(no).length > 1).sort((a, b) => a - b)
  const hataliSorular = [...new Set(liste.map((i) => i.soruNo))].filter((no) => {
    const l = soruIliskileri(no)
    return Math.abs(toplamPay(l) - 100) > 0.05 || l.filter((i) => i.duzey === 'Birincil').length !== 1 || l.some((i) => !(i.pay > 0))
  })

  /** Sorunun ilişkilerini değiştirir (diğer soruların ilişkileri korunur). */
  const soruyuYaz = (no: number, yeniListe: Iliski[]) =>
    setIliskiler((l) => [...(l ?? []).filter((i) => i.soruNo !== no), ...yeniListe].sort((a, b) => a.soruNo - b.soruNo))

  /** Hücre: yoksa ekler (sorunun ilk çıktısıysa birincil), varsa çıkarır; paylar eşit bölünür. */
  const tikla = (ciktiId: number, no: number) => {
    const mevcut = soruIliskileri(no)
    if (mevcut.some((i) => i.ciktiId === ciktiId)) soruyuYaz(no, esitle(mevcut.filter((i) => i.ciktiId !== ciktiId)))
    else soruyuYaz(no, esitle([...mevcut, { soruNo: no, ciktiId, duzey: mevcut.length ? 'Ikincil' : 'Birincil', pay: 0, gerekce: null, yzOnerisi: false }]))
  }

  const oneriKabul = (o: CiktiOnerisi['oneriler'][number]) => {
    soruyuYaz(o.soruNo, o.iliskiler.map((i) => ({ ...i, yzOnerisi: true })))
    setOneri((x) => (x ? { ...x, oneriler: x.oneriler.filter((y) => y.soruNo !== o.soruNo) } : x))
    setKabulCagri(oneri?.cagriId ?? null)
  }
  const oneriSil = (no: number) => setOneri((x) => (x ? { ...x, oneriler: x.oneriler.filter((y) => y.soruNo !== no) } : x))

  if (veri.isLoading || iliskiler === null) return <div className="kart flex justify-center p-8"><Loader2 className="h-6 w-6 animate-spin text-selcuk-mavi" /></div>
  if (veri.isError || !veri.data) return <Uyari tur="hata">{hataMesaji(veri.error)}</Uyari>
  const d = veri.data
  const ciktiAdi = (id: number) => `ÖÇ${d.ciktilar.find((c) => c.id === id)?.siraNo ?? '?'}`

  return (
    <>
      {kilitli && <Uyari tur="uyari">Kazanım girişi için önce kitapçık soru eşleştirmesini tamamlayıp kaydedin.</Uyari>}

      <div data-rehber="sinav5-yeni-cikti" className={`kart p-5 sm:p-6 ${kilitli ? 'pointer-events-none opacity-50' : ''}`} aria-disabled={kilitli}>
        <h2 className="text-lg font-bold text-selcuk-lacivert">Yeni Öğrenme Çıktısı Ekle</h2>
        <label className="mt-3 block text-sm font-semibold" htmlFor="cikti">Çıktı Açıklaması</label>
        <textarea id="cikti" rows={2} value={yeni} onChange={(e) => setYeni(e.target.value)}
          placeholder="ör: Programlama temel kavramlarını anlama ve uygulama"
          className="mt-1.5 w-full rounded-lg border border-slate-300 px-3 py-2.5 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20" />
        <div className="mt-3 flex flex-wrap gap-2">
          <button className="btn-birincil" disabled={yeni.trim().length < 5 || islem.isPending}
            onClick={() => islem.mutate(() => api.post(`/sinavlar/${sinav.id}/ogrenme-ciktilari`, { aciklama: yeni }), { onSuccess: () => setYeni('') })}>
            <Plus className="h-4 w-4" /> Öğrenme Çıktısı Ekle
          </button>
          <button className="btn-birincil" disabled={d.getirilebilecekSayisi === 0 || islem.isPending}
            title={d.getirilecekDonem ? `${d.getirilecekDonem} döneminden ${d.getirilebilecekSayisi} çıktı` : 'Önceki dönemlerde tanımlı çıktı yok'}
            onClick={() => islem.mutate(() => api.post(`/sinavlar/${sinav.id}/ogrenme-ciktilari/getir`))}>
            <Download className="h-4 w-4" /> Öğrenme Çıktılarını Getir
          </button>
        </div>
        {d.getirilebilecekSayisi > 0 && (
          <p className="mt-2 flex items-center gap-1 text-xs text-selcuk-metin-soluk">
            <Info className="h-3.5 w-3.5" /> Bu dersin {d.getirilecekDonem} döneminde tanımlı {d.getirilebilecekSayisi} öğrenme çıktısı getirilebilir.
          </p>
        )}
        {islem.isError && <div className="mt-3"><Uyari tur="hata">{hataMesaji(islem.error)}</Uyari></div>}
      </div>

      {d.ciktilar.length === 0 ? (
        <Uyari tur="uyari">Analiz için en az bir öğrenme çıktısı eklemelisiniz.</Uyari>
      ) : (
        <>
          <div data-rehber="sinav5-yz" className={`kart border-l-4 border-l-indigo-400 p-5 sm:p-6 ${kilitli ? 'pointer-events-none opacity-50' : ''}`}>
            <div className="flex flex-wrap items-start justify-between gap-3">
              <div>
                <h2 className="flex items-center gap-2 text-lg font-bold text-selcuk-lacivert"><Bot className="h-5 w-5 text-indigo-600" /> Yapay Zekâ Önerisi</h2>
                <p className="mt-1 max-w-3xl text-sm text-selcuk-metin-soluk">
                  Soru metinlerine göre her soru için birincil/ikincil çıktı, puan payı ve kısa gerekçe önerilir. Metni kayıtlı olmayan
                  sorular yüklenmiş soru dosyasından okunur. Öneriler kendiliğinden uygulanmaz; her birini kabul edin, sonra matriste
                  düzenleyin ya da silin.
                </p>
                <YzUyarisi className="mt-2 max-w-3xl" />
              </div>
              <button className="btn-mavi" disabled={!oneriYapilabilir || oner.isPending} onClick={() => oner.mutate(false)}>
                {oner.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Bot className="h-4 w-4" />} Yapay Zekâ ile Öner
              </button>
            </div>
            {d.metniOlanSoruSayisi === 0 && !soruDosyasi.data && !soruDosyasi.isLoading && (
              <div className="mt-3 flex flex-wrap items-center gap-3 rounded-lg border border-dashed border-indigo-200 bg-indigo-50/40 p-3">
                <p className="flex-1 text-xs text-selcuk-metin-soluk">
                  Soru metni yok. Öneri için soru dosyasını (PDF veya Word) yükleyin; yapay zekâ soruları dosyadan numarasına göre okur.
                  Eşleştirmeyi aşağıda elle de yapabilirsiniz.
                </p>
                <input ref={soruInput} type="file" accept=".pdf,.docx" hidden
                  onChange={(e) => { if (e.target.files?.[0]) soruYukle.mutate(e.target.files[0]); e.target.value = '' }} />
                <button className="btn-ikincil px-3 py-1.5 text-sm" disabled={soruYukle.isPending} onClick={() => soruInput.current?.click()}>
                  {soruYukle.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Upload className="h-4 w-4" />} Soru Dosyası Yükle
                </button>
              </div>
            )}
            {d.metniOlanSoruSayisi === 0 && soruDosyasi.data && (
              <p className="mt-2 text-xs text-selcuk-metin-soluk">Sorular yüklenmiş soru dosyasından ({soruDosyasi.data.dosyaAdi}) okunacak.</p>
            )}
            {soruYukle.isError && <div className="mt-3"><Uyari tur="hata">{hataMesaji(soruYukle.error)}</Uyari></div>}
            {onayGerekli ? (
              <div className="mt-3 space-y-2 rounded-lg border border-amber-200 bg-amber-50 p-3 text-sm">
                <p>{hataMesaji(oner.error)}</p>
                <label className="flex items-start gap-2">
                  <input type="checkbox" className="mt-0.5 h-4 w-4 accent-selcuk-mavi" checked={pdfOnayi} onChange={(e) => setPdfOnayi(e.target.checked)} />
                  <span>Soru dosyası öğrenci adı, numarası veya başka kişisel veri içermiyor.</span>
                </label>
                <button className="btn-mavi px-3 py-1.5 text-sm" disabled={!pdfOnayi || oner.isPending} onClick={() => oner.mutate(true)}>
                  {oner.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Bot className="h-4 w-4" />} Onayla ve Öner
                </button>
              </div>
            ) : oner.isError && <div className="mt-3"><Uyari tur="hata">{hataMesaji(oner.error)}</Uyari></div>}
            {oneri && (
              <div className="mt-4 space-y-3">
                {oneri.uyarilar.length > 0 && <Uyari tur="uyari"><ul className="list-disc pl-4">{oneri.uyarilar.map((u) => <li key={u}>{u}</li>)}</ul></Uyari>}
                {oneri.oneriler.length > 0 ? (
                  <>
                    <div className="flex flex-wrap items-center justify-between gap-2 text-sm">
                      <span>{oneri.oneriler.length} soru için öneri · model {oneri.model}</span>
                      <button className="btn-ikincil px-3 py-1.5 text-sm" onClick={() => { oneri.oneriler.forEach(oneriKabul); setOneri((x) => (x ? { ...x, oneriler: [] } : x)) }}>
                        <Check className="h-4 w-4" /> Tümünü Kabul Et
                      </button>
                    </div>
                    <div className="max-h-80 overflow-auto rounded-lg border border-slate-200">
                      <table className="w-full min-w-[620px] text-sm">
                        <thead className="sticky top-0 bg-slate-50 text-left text-xs text-selcuk-metin-soluk">
                          <tr><th className="px-3 py-2">Soru</th><th className="px-3 py-2">Önerilen çıktılar (pay) ve gerekçe</th><th className="w-40 px-3 py-2" /></tr>
                        </thead>
                        <tbody>
                          {oneri.oneriler.map((o) => (
                            <tr key={o.soruNo} className="border-t border-slate-100 align-top">
                              <td className="px-3 py-2 font-semibold">S{o.soruNo}</td>
                              <td className="px-3 py-2">
                                {o.iliskiler.map((i) => (
                                  <div key={i.ciktiId} className="mb-1">
                                    <span className={`mr-1 rounded px-1.5 text-[11px] font-bold ${i.duzey === 'Birincil' ? 'bg-selcuk-lacivert text-white' : 'bg-slate-200 text-slate-700'}`}>{i.duzey === 'Birincil' ? 'B' : 'İ'}</span>
                                    <b>{ciktiAdi(i.ciktiId)}</b> %{i.pay.toLocaleString('tr-TR')}
                                    {i.gerekce && <span className="text-xs text-selcuk-metin-soluk"> — {i.gerekce}</span>}
                                  </div>
                                ))}
                                {soruIliskileri(o.soruNo).length > 0 && <div className="text-xs text-amber-700">Kabul edilirse mevcut eşleştirmesinin ({soruIliskileri(o.soruNo).map((i) => ciktiAdi(i.ciktiId)).join(', ')}) yerini alır.</div>}
                              </td>
                              <td className="px-3 py-2 text-right">
                                <button className="btn-birincil mr-1 px-2.5 py-1 text-xs" onClick={() => oneriKabul(o)}><Check className="h-3.5 w-3.5" /> Kabul</button>
                                <button className="btn-ikincil px-2.5 py-1 text-xs" onClick={() => oneriSil(o.soruNo)}><X className="h-3.5 w-3.5" /> Sil</button>
                              </td>
                            </tr>
                          ))}
                        </tbody>
                      </table>
                    </div>
                  </>
                ) : <p className="text-sm text-selcuk-metin-soluk">Bekleyen öneri kalmadı. Kabul edilenler aşağıdaki matriste; kaydetmeyi unutmayın.</p>}
              </div>
            )}
          </div>

          <div data-rehber="sinav5-matris" className={`kart p-5 sm:p-6 ${kilitli ? 'pointer-events-none opacity-50' : ''}`}>
            <h2 className="text-lg font-bold text-selcuk-lacivert">Öğrenme Çıktıları - Soru İlişkilendirmesi</h2>
            <p className="mt-1 text-sm text-selcuk-metin-soluk">
              Hücreye tıklayarak soruyu çıktıyla ilişkilendirin{sinav.format === 'CoktanSecmeli' && ' (A kitapçığı soru numaraları)'}.
              <b className="mx-1 rounded bg-selcuk-lacivert px-1 text-white">B</b> birincil (sorunun asıl ölçtüğü çıktı),
              <b className="mx-1 rounded bg-slate-200 px-1 text-slate-700">İ</b> ikincil. Bir soru birden fazla çıktıyı ölçüyorsa puanı aşağıda paylara bölünür; aynı puan iki kez sayılmaz.
            </p>
            <div className="mt-4 overflow-x-auto pb-2">
              <table className="text-sm">
                <thead>
                  <tr className="border-b border-slate-200">
                    <th className="sticky left-0 min-w-[260px] bg-white py-2 pr-3 text-left font-semibold">Öğrenme Çıktısı</th>
                    {Array.from({ length: n }, (_, i) => <th key={i} className="w-9 py-2 text-center text-xs font-bold">{i + 1}</th>)}
                    <th className="w-10" />
                  </tr>
                </thead>
                <tbody>
                  {d.ciktilar.map((c) => (
                    <tr key={c.id} className={`border-b border-slate-100 ${liste.some((i) => i.ciktiId === c.id) ? '' : 'bg-amber-50/50'}`}>
                      <td className="sticky left-0 max-w-[320px] bg-inherit py-2 pr-3 text-xs leading-snug">
                        <span className="font-semibold">ÖÇ{c.siraNo}.</span> {c.aciklama}
                      </td>
                      {Array.from({ length: n }, (_, k) => {
                        const i = liste.find((x) => x.soruNo === k + 1 && x.ciktiId === c.id)
                        return (
                          <td key={k} className="text-center">
                            <button aria-label={`ÖÇ${c.siraNo} - Soru ${k + 1}${i ? (i.duzey === 'Birincil' ? ' (birincil)' : ' (ikincil)') : ''}`}
                              title={i ? `${i.duzey === 'Birincil' ? 'Birincil' : 'İkincil'} · %${i.pay.toLocaleString('tr-TR')}${i.gerekce ? ` · ${i.gerekce}` : ''}${i.yzOnerisi ? ' · yapay zekâ önerisi' : ''}` : 'İlişkilendir'}
                              onClick={() => tikla(c.id, k + 1)}
                              className={`h-6 w-6 rounded text-[11px] font-bold ${i ? (i.duzey === 'Birincil' ? 'bg-selcuk-lacivert text-white' : 'bg-slate-300 text-slate-800') : 'border border-slate-300 bg-white hover:border-selcuk-altin'} ${i?.yzOnerisi ? 'ring-2 ring-indigo-300' : ''}`}>
                              {i ? (i.duzey === 'Birincil' ? 'B' : 'İ') : ''}
                            </button>
                          </td>
                        )
                      })}
                      <td className="text-center">
                        <button className="rounded p-1 text-slate-400 hover:bg-red-50 hover:text-red-600" aria-label={`ÖÇ${c.siraNo} sil`}
                          onClick={() => islem.mutate(() => api.delete(`/sinavlar/${sinav.id}/ogrenme-ciktilari/${c.id}`))}>
                          <Trash2 className="h-4 w-4" />
                        </button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <p className="mt-1 text-xs text-selcuk-metin-soluk">Mor çerçeveli hücreler yapay zekâ önerisinden kabul edildi.</p>
            {bosCikti.length > 0 && iliskili > 0 && (
              <p className="mt-2 text-xs text-amber-700">
                {bosCikti.map((c) => `ÖÇ${c.siraNo}`).join(', ')} henüz hiçbir soruyla ilişkilendirilmedi; analizde gösterilmeyecek.
              </p>
            )}

            {cokluSorular.length > 0 && (
              <div className="mt-5 border-t border-slate-100 pt-4">
                <h3 className="font-semibold">Puan Dağılımı <span className="text-xs font-normal text-selcuk-metin-soluk">(birden fazla çıktıyı ölçen sorular)</span></h3>
                <div className="mt-2 grid gap-2 lg:grid-cols-2">
                  {cokluSorular.map((no) => {
                    const l = soruIliskileri(no)
                    const toplam = toplamPay(l)
                    const hatali = hataliSorular.includes(no)
                    return (
                      <div key={no} className={`rounded-lg border p-3 ${hatali ? 'border-red-300 bg-red-50/50' : 'border-slate-200'}`}>
                        <div className="mb-1 flex items-center justify-between text-sm">
                          <b>S{no}</b>
                          <span className={`text-xs font-semibold ${Math.abs(toplam - 100) > 0.05 ? 'text-red-600' : 'text-emerald-600'}`}>Toplam %{toplam.toLocaleString('tr-TR')}</span>
                        </div>
                        {l.map((i) => (
                          <div key={i.ciktiId} className="flex flex-wrap items-center gap-2 py-0.5 text-sm">
                            <span className="w-12 font-semibold">{ciktiAdi(i.ciktiId)}</span>
                            <label className="flex items-center gap-1 text-xs">
                              <input type="radio" name={`birincil-${no}`} className="accent-selcuk-altin" checked={i.duzey === 'Birincil'}
                                onChange={() => soruyuYaz(no, l.map((x) => ({ ...x, duzey: x.ciktiId === i.ciktiId ? 'Birincil' : 'Ikincil' })))} /> Birincil
                            </label>
                            <span className="flex items-center gap-1 text-xs">
                              % <input type="number" min={0.01} max={100} step={1} value={i.pay} aria-label={`S${no} ${ciktiAdi(i.ciktiId)} payı`}
                                onChange={(e) => soruyuYaz(no, l.map((x) => (x.ciktiId === i.ciktiId ? { ...x, pay: Number(e.target.value) } : x)))}
                                className="w-16 rounded border border-slate-300 px-1.5 py-0.5 text-right" />
                            </span>
                            {i.gerekce && <span className="w-full truncate pl-14 text-[11px] text-selcuk-metin-soluk" title={i.gerekce}>{i.gerekce}</span>}
                          </div>
                        ))}
                      </div>
                    )
                  })}
                </div>
              </div>
            )}
            {hataliSorular.length > 0 && (
              <div className="mt-3"><Uyari tur="hata">{hataliSorular.map((x) => `S${x}`).join(', ')}: her soruda tek birincil çıktı olmalı ve paylar toplamı %100 olmalıdır.</Uyari></div>
            )}
          </div>
        </>
      )}

      {kaydet.isError && <Uyari tur="hata">{hataMesaji(kaydet.error)}</Uyari>}
      {kaydet.isSuccess && !kaydet.variables && <Uyari tur="basari">İlişkilendirmeler kaydedildi.</Uyari>}

      <div className="flex flex-wrap items-center justify-between gap-3">
        <button className="btn-ikincil" onClick={geri}><ChevronLeft className="h-4 w-4" /> Geri</button>
        <div className="flex flex-wrap gap-2">
          <button className="btn-ikincil" disabled={kilitli || hataliSorular.length > 0 || kaydet.isPending} onClick={() => kaydet.mutate(false)}>
            <Save className="h-4 w-4" /> Kaydet
          </button>
          <button data-rehber="sinav5-analiz" className="btn-birincil px-6" disabled={kilitli || iliskili === 0 || hataliSorular.length > 0 || kaydet.isPending} onClick={() => kaydet.mutate(true)}>
            {kaydet.isPending && <Loader2 className="h-4 w-4 animate-spin" />} Kaydet ve Analizi Gör
          </button>
        </div>
      </div>
    </>
  )
}
