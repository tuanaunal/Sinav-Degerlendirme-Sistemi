import { useRef, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { AlertTriangle, ArrowDownToLine, BookOpen, Bot, CheckCircle2, Download, FileText, FileUp, KeyRound, ListOrdered, Loader2, RotateCcw, Trash2 } from 'lucide-react'
import { PdfOnizleDugmesi } from '../../../components/BelgeOnizleme'
import { Uyari } from '../../../components/form'
import { api, dosyaIndir, hataMesaji } from '../../../lib/api'
import { tarihSaat } from '../../../lib/bicim'
import { SIKLAR, aCevabindan, bosEsleme, cevapUyusmaz, type SoruEsleme } from '../../../lib/kitapcik'
import type { SinavBilgisi } from '../../../lib/sinav'

interface KitapcikOnerisi {
  kitapcik: string
  sorular: { soruNo: number; anaSoruNo: number | null; sikEslemesi: string | null; guven: 'yuksek' | 'orta' | 'dusuk'; not: string | null; metin: string }[]
  uyarilar: string[]
  model: string
  cagriId: number
  tarih: string
}

interface KitapcikDosyasi {
  dosyaAdi: string
  mimeTuru: string
  yuklemeTarihi: string
  yukleyenAdi: string
  eslestirme: KitapcikOnerisi | null
}

/** Yapay zekâ önerisinden aktarılan eşleştirme: öğretim elemanı inceleyip onaylamadan kaydedilmez. */
export interface YzEslestirme { cagriId: number; onay: boolean }

const kutu = 'rounded-md border bg-white px-1.5 py-1 text-sm font-semibold focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20'

/**
 * 2. adım: B, C… kitapçıklarının sorularını ve şıklarını A kitapçığıyla eşler. Soru dosyaları yüklenirse yapay zekâ önerir; her
 * satır elle değiştirilebilir. Eşleştirmeyle bu kitapçıkların cevap anahtarı A kitapçığından çıkarılır.
 */
export function KitapcikEslestirme({ sinav, soruSayisi, kitapciklar, eslemeler, degistir, aCevaplari, cevaplar, cevaplariYaz, iptaller, yz, yzDegistir }: {
  sinav: SinavBilgisi
  soruSayisi: number
  /** Eşleştirilecek kitapçıklar: B, C… */
  kitapciklar: string[]
  eslemeler: Record<string, SoruEsleme[]>
  degistir: (kitapcik: string, satirlar: SoruEsleme[]) => void
  aCevaplari: string[]
  cevaplar: Record<string, string[]>
  cevaplariYaz: (kitapcik: string, cevaplar: string[]) => void
  iptaller: boolean[]
  yz: Record<string, YzEslestirme>
  yzDegistir: (kitapcik: string, deger: YzEslestirme | null) => void
}) {
  const [secili, setSecili] = useState(kitapciklar[0])
  const k = kitapciklar.includes(secili) ? secili : kitapciklar[0]
  const tamam = (h: string) => eslemeler[h].every((e, i) => e.a !== null && !cevapUyusmaz(e, cevaplar[h][i], aCevaplari, iptaller))

  return (
    <section data-rehber="sinav2-eslestirme" className="mt-5 rounded-xl border border-slate-200 p-4 sm:p-5">
      <h3 className="flex items-center gap-2 text-lg font-bold text-selcuk-lacivert"><BookOpen className="h-5 w-5" /> Kitapçık Eşleştirme</h3>
      <p className="mt-0.5 max-w-4xl text-sm text-selcuk-metin-soluk">
        Kitapçıklarda aynı sorular farklı sırada sorulur. Her sorunun ve şıkkın A kitapçığındaki karşılığı burada belirlenir; analizler A
        kitapçığına göre tek soru üzerinden yapılır. Kitapçığın soru dosyasını yüklerseniz yapay zekâ eşleştirmeyi önerir; dilerseniz
        tamamını elle seçebilirsiniz.
      </p>
      {kitapciklar.length > 1 && (
        <div role="tablist" aria-label="Kitapçık seçimi" className="mt-3 flex flex-wrap gap-1 border-b border-slate-200">
          {kitapciklar.map((h) => (
            <button key={h} type="button" role="tab" aria-selected={h === k} onClick={() => setSecili(h)}
              className={`-mb-px flex items-center gap-1.5 border-b-2 px-4 py-2 text-sm font-semibold ${h === k ? 'border-selcuk-altin text-selcuk-lacivert' : 'border-transparent text-selcuk-metin-soluk hover:text-selcuk-lacivert'}`}>
              {h} Kitapçığı {tamam(h) && <CheckCircle2 className="h-4 w-4 text-emerald-600" aria-label="eşleştirildi" />}
            </button>
          ))}
        </div>
      )}
      <TekKitapcik key={k} sinav={sinav} soruSayisi={soruSayisi} k={k} satirlar={eslemeler[k]} degistir={(s) => degistir(k, s)} aCevaplari={aCevaplari}
        cevaplar={cevaplar[k]} cevaplariYaz={(c) => cevaplariYaz(k, c)} iptaller={iptaller} yz={yz[k]} yzDegistir={(d) => yzDegistir(k, d)} />
    </section>
  )
}

function TekKitapcik({ sinav, soruSayisi, k, satirlar, degistir, aCevaplari, cevaplar, cevaplariYaz, iptaller, yz, yzDegistir }: {
  sinav: SinavBilgisi
  soruSayisi: number
  k: string
  satirlar: SoruEsleme[]
  degistir: (s: SoruEsleme[]) => void
  aCevaplari: string[]
  cevaplar: string[]
  cevaplariYaz: (c: string[]) => void
  iptaller: boolean[]
  yz: YzEslestirme | undefined
  yzDegistir: (d: YzEslestirme | null) => void
}) {
  const queryClient = useQueryClient()
  const anahtar = ['sinav', sinav.id, 'soru-dosyasi', k]
  const yol = `/sinavlar/${sinav.id}/soru-dosyasi`
  const dosya = useQuery({
    queryKey: anahtar,
    queryFn: async () => ((await api.get<KitapcikDosyasi | ''>(`${yol}?kitapcik=${k}`)).data || null),
  })
  const input = useRef<HTMLInputElement>(null)
  const [kvkkOnay, setKvkkOnay] = useState(false)
  const [hata, setHata] = useState<string | null>(null)
  const [sikAcik, setSikAcik] = useState(false)
  const [yalnizSorunlu, setYalnizSorunlu] = useState(false)
  // Düğmelerin sonucu: tablo uzun olduğundan değişiklik gözden kaçmasın diye kısa bir bilgi gösterilir
  const [sonuc, setSonuc] = useState<string | null>(null)
  const siklarGorunur = sikAcik || satirlar.some((s) => s.sik !== SIKLAR)

  const uygula = (o: KitapcikOnerisi) => {
    const yeni = satirlar.map((_, i): SoruEsleme => {
      const s = o.sorular.find((x) => x.soruNo === i + 1)
      return s ? { a: s.anaSoruNo, sik: s.sikEslemesi ?? SIKLAR, guven: s.guven, not: s.not, metin: s.metin } : bosEsleme()
    })
    degistir(yeni)
    yzDegistir({ cagriId: o.cagriId, onay: false })
    // Girilmiş cevap (ör. optikten) ezilmez; farklıysa satır kırmızı görünür
    cevaplariYaz(cevaplar.map((c, i) => c || aCevabindan(yeni[i], aCevaplari)))
  }

  const yukle = useMutation({
    meta: { bildirim: `${k} kitapçığının soru dosyası yüklendi` },
    mutationFn: async (f: File) => {
      const form = new FormData()
      form.append('dosya', f)
      return (await api.post<KitapcikDosyasi>(`${yol}?kitapcik=${k}`, form)).data
    },
    onSuccess: (d) => { queryClient.setQueryData(anahtar, d); setKvkkOnay(false) },
  })
  const sil = useMutation({
    meta: { bildirim: `${k} kitapçığının soru dosyası kaldırıldı` },
    mutationFn: async () => api.delete(`${yol}?kitapcik=${k}`),
    onSuccess: () => queryClient.setQueryData(anahtar, null),
  })
  const eslestir = useMutation({
    mutationFn: async () => (await api.post<KitapcikOnerisi>(`${yol}/kitapcik-eslestir`, { kitapcik: k, soruSayisi, kisiselVeriYokOnayi: kvkkOnay })).data,
    onSuccess: (o) => {
      queryClient.setQueryData(anahtar, (d: KitapcikDosyasi | null) => (d ? { ...d, eslestirme: o } : d))
      uygula(o)
    },
  })

  /** Elle değişiklik: satırın önerisi artık geçerli değildir, notu kaldırılır. */
  const satirYaz = (i: number, yeni: Partial<SoruEsleme>) =>
    degistir(satirlar.map((s, j) => (j === i ? { ...s, ...yeni, guven: undefined, not: null } : s)))
  /** Seçilen A sorusu başka satırdaysa iki satır yer değiştirir; böylece aynı soru iki kez kullanılamaz. */
  const soruSec = (i: number, a: number | null) =>
    degistir(satirlar.map((s, j) => (j === i ? { ...s, a, guven: undefined, not: null } : a !== null && s.a === a ? { ...s, a: satirlar[i].a, guven: undefined, not: null } : s)))
  /** Seçilen karşılık başka şıktaysa iki şık yer değiştirir; eşleme her zaman birebir kalır. */
  const sikSec = (i: number, j: number, harf: string) => {
    const e = [...satirlar[i].sik]
    const diger = e.indexOf(harf)
    ;[e[j], e[diger]] = [harf, e[j]]
    satirYaz(i, { sik: e.join('') })
  }

  const uyusmaz = (i: number) => cevapUyusmaz(satirlar[i], cevaplar[i], aCevaplari, iptaller)
  const eksik = satirlar.filter((s) => s.a === null).length
  const uyusmayan = satirlar.filter((_, i) => uyusmaz(i)).length
  const aAnahtariBos = aCevaplari.every((c) => !c)
  const cikarilamaz = aAnahtariBos
    ? 'Önce A kitapçığının cevap anahtarını girin.'
    : eksik === soruSayisi ? `Önce ${k} kitapçığının sorularını A kitapçığıyla eşleştirin.` : null

  const sirayla = () => {
    // Soru sırası aynıysa şık sırası da aynı kabul edilir; önceki bir eşleştirmeden kalan şık eşlemesi sıfırlanır
    degistir(satirlar.map((_, i): SoruEsleme => ({ a: i + 1, sik: SIKLAR })))
    setSonuc(`${k}1 → A1, ${k}2 → A2… biçiminde ${soruSayisi} soru sırayla eşleştirildi; şıkların sırası aynı kabul edildi.`)
  }
  const anahtariCikar = () => {
    const yeni = cevaplar.map((c, i) => (satirlar[i].a === null ? c : aCevabindan(satirlar[i], aCevaplari)))
    const degisen = yeni.filter((c, i) => c !== cevaplar[i]).length
    const bos = yeni.filter((c) => !c).length
    cevaplariYaz(yeni)
    setSonuc(`${k} kitapçığının cevap anahtarı A kitapçığından çıkarıldı: ${degisen > 0 ? `${degisen} cevap güncellendi` : 'cevapların hepsi zaten aynıydı'}` +
      `${bos > 0 ? `; ${bos} sorunun cevabı boş kaldı (eşleştirilmedi veya A'daki cevabı boş)` : ''}.`)
  }
  const dusuk = satirlar.filter((s) => s.guven && s.guven !== 'yuksek').length
  const sorunlu = (i: number) => satirlar[i].a === null || uyusmaz(i) || (!!satirlar[i].guven && satirlar[i].guven !== 'yuksek')
  const sorunluSayi = satirlar.filter((_, i) => sorunlu(i)).length
  const d = dosya.data
  const o = d?.eslestirme

  return (
    <div className="mt-4 space-y-4">
      <div className="rounded-xl border border-indigo-200 bg-indigo-50/40 p-4">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div className="flex items-center gap-2 font-semibold text-selcuk-lacivert"><Bot className="h-5 w-5 text-indigo-600" /> Yapay zekâ ile eşleştir <span className="text-xs font-normal text-selcuk-metin-soluk">(isteğe bağlı)</span></div>
          <input ref={input} type="file" accept=".pdf,.docx" hidden aria-label={`${k} kitapçığının soru dosyası`}
            onChange={(e) => { if (e.target.files?.[0]) yukle.mutate(e.target.files[0]); e.target.value = '' }} />
          <button type="button" className="btn-ikincil px-3 py-1.5 text-sm" disabled={yukle.isPending} onClick={() => input.current?.click()}>
            {yukle.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <FileUp className="h-4 w-4" />} {d ? 'Dosyayı Değiştir' : `${k} Kitapçığının Soru Dosyasını Yükle`}
          </button>
        </div>
        {!d && <p className="mt-1 text-xs text-selcuk-metin-soluk">A kitapçığının dosyası yukarıdaki "Soru Dosyasından Ayrıştır" bölümünden, {k} kitapçığının dosyası buradan yüklenir (PDF veya Word).</p>}
        {d && (
          <div className="mt-3 space-y-3">
            <div className="flex flex-wrap items-center gap-3 rounded-lg border border-slate-200 bg-white px-3 py-2 text-sm">
              <FileText className="h-5 w-5 text-indigo-600" />
              <span className="min-w-0 break-all font-semibold">{d.dosyaAdi}</span>
              <span className="text-xs text-selcuk-metin-soluk">{tarihSaat(d.yuklemeTarihi)} · {d.yukleyenAdi}</span>
              <span className="ml-auto flex gap-1">
                {d.mimeTuru === 'application/pdf' && <PdfOnizleDugmesi yol={`${yol}/indir?kitapcik=${k}`} ad={d.dosyaAdi} etiket={`${k} kitapçığının soru dosyasını önizle`} />}
                <button type="button" className="rounded p-1.5 text-slate-500 hover:bg-slate-100" title="İndir" aria-label={`${k} kitapçığının soru dosyasını indir`}
                  onClick={() => { setHata(null); dosyaIndir(`${yol}/indir?kitapcik=${k}`, d.dosyaAdi).catch((e) => setHata(hataMesaji(e))) }}>
                  <Download className="h-4 w-4" />
                </button>
                <button type="button" className="rounded p-1.5 text-red-600 hover:bg-red-50" title="Kaldır" aria-label={`${k} kitapçığının soru dosyasını kaldır`} disabled={sil.isPending} onClick={() => sil.mutate()}>
                  <Trash2 className="h-4 w-4" />
                </button>
              </span>
            </div>
            <div className="flex flex-wrap items-center justify-between gap-3">
              <label className="flex max-w-2xl items-start gap-2 text-sm">
                <input type="checkbox" className="mt-0.5 h-4 w-4 accent-selcuk-altin" checked={kvkkOnay} onChange={(e) => setKvkkOnay(e.target.checked)} />
                <span>A ve {k} kitapçığının dosyaları öğrenci kişisel verisi içermiyor; yapay zekâya gönderilmesini onaylıyorum.</span>
              </label>
              <div className="flex flex-wrap gap-2">
                {o && yz?.cagriId !== o.cagriId && (
                  <button type="button" className="btn-ikincil" title={`${tarihSaat(o.tarih)} tarihli öneri`} onClick={() => uygula(o)}>
                    <ArrowDownToLine className="h-4 w-4" /> Son Öneriyi Tabloya Aktar
                  </button>
                )}
                <button type="button" className="btn-mavi" disabled={!kvkkOnay || eslestir.isPending} onClick={() => eslestir.mutate()}>
                  {eslestir.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Bot className="h-4 w-4" />} {o ? 'Yeniden Eşleştir' : 'Yapay Zekâ ile Eşleştir'}
                </button>
              </div>
            </div>
          </div>
        )}
        {yukle.isError && <div className="mt-3"><Uyari tur="hata">{hataMesaji(yukle.error)}</Uyari></div>}
        {eslestir.isError && <div className="mt-3"><Uyari tur="hata">{hataMesaji(eslestir.error)}</Uyari></div>}
        {hata && <div className="mt-3"><Uyari tur="hata">{hata}</Uyari></div>}
        {o && yz?.cagriId === o.cagriId && o.uyarilar.length > 0 && (
          <div className="mt-3"><Uyari tur="uyari"><ul className="list-disc pl-4">{o.uyarilar.map((u) => <li key={u}>{u}</li>)}</ul></Uyari></div>
        )}
      </div>

      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="text-sm" role="status">
          {eksik > 0 ? <span className="text-amber-700">{soruSayisi - eksik}/{soruSayisi} soru eşleştirildi</span>
            : uyusmayan > 0 ? <span className="font-semibold text-red-700">{uyusmayan} sorunun cevabı A kitapçığıyla uyuşmuyor</span>
              : <span className="flex items-center gap-1 text-emerald-700"><CheckCircle2 className="h-4 w-4" /> Bütün sorular eşleştirildi</span>}
          {dusuk > 0 && <span className="text-xs text-amber-700">{dusuk} öneri kontrol istiyor</span>}
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <button type="button" className="btn-ikincil px-3 py-1.5 text-sm" title="1→1, 2→2… (kitapçıklarda soru sırası aynıysa)"
            onClick={sirayla}>
            <ListOrdered className="h-4 w-4" /> Sırayla Doldur
          </button>
          <button type="button" className="btn-ikincil px-3 py-1.5 text-sm" onClick={() => { degistir(satirlar.map(() => bosEsleme())); yzDegistir(null); setSonuc('Eşleştirme temizlendi.') }}>
            <RotateCcw className="h-4 w-4" /> Temizle
          </button>
          <button type="button" data-rehber="sinav2-anahtar-cikar" className="btn-mavi px-3 py-1.5 text-sm" disabled={!!cikarilamaz}
            title={cikarilamaz ?? `${k} kitapçığının doğru cevaplarını A kitapçığının anahtarından ve bu eşleştirmeden hesaplar`}
            onClick={anahtariCikar}>
            <KeyRound className="h-4 w-4" /> {k} Anahtarını A'dan Çıkar
          </button>
        </div>
      </div>

      {aAnahtariBos && (
        <Uyari tur="uyari">
          A kitapçığının cevap anahtarı henüz girilmedi. Bu yüzden tabloda doğru cevaplar "–" görünür ve "{k} Anahtarını A'dan Çıkar"
          kullanılamaz. Önce A anahtarını doldurun: yukarıdaki "Soru Dosyasından Ayrıştır" önerisini "Anahtara Aktar" ile aktarın, A kitapçığı
          tablosunda "Optikten seç" ile optikteki cevap anahtarı kâğıdını seçin ya da cevapları elle girin.
        </Uyari>
      )}
      {sonuc && <Uyari tur="basari">{sonuc}</Uyari>}

      <div className="flex flex-wrap gap-x-6 gap-y-1 text-sm">
        <label className="flex items-center gap-2">
          <input type="checkbox" className="h-4 w-4 accent-selcuk-altin" checked={siklarGorunur} disabled={siklarGorunur && !sikAcik} onChange={(e) => setSikAcik(e.target.checked)} />
          Bu kitapçıkta şıkların sırası da değişik
        </label>
        <label className="flex items-center gap-2">
          <input type="checkbox" className="h-4 w-4 accent-selcuk-altin" checked={yalnizSorunlu} onChange={(e) => setYalnizSorunlu(e.target.checked)} />
          Yalnızca kontrol edilecek soruları göster ({sorunluSayi})
        </label>
      </div>

      <div className="max-h-[560px] overflow-auto rounded-lg border border-slate-200">
        <table className="w-full text-sm">
          <thead className="sticky top-0 z-10 bg-slate-50 text-left text-xs text-selcuk-metin-soluk">
            <tr>
              <th className="px-3 py-2">{k} kitapçığı</th>
              <th className="px-3 py-2">A'daki soru</th>
              {siklarGorunur && <th className="px-3 py-2">{k} şıkkı → A şıkkı</th>}
              <th className="px-3 py-2">Doğru cevap</th>
              <th className="px-3 py-2">Durum</th>
            </tr>
          </thead>
          <tbody>
            {satirlar.map((s, i) => {
              if (yalnizSorunlu && !sorunlu(i)) return null
              const iptal = s.a !== null && iptaller[s.a - 1]
              const beklenen = aCevabindan(s, aCevaplari)
              return (
                <tr key={i} className={`border-t border-slate-100 align-top ${uyusmaz(i) ? 'bg-red-50/60' : sorunlu(i) ? 'bg-amber-50/50' : ''}`}>
                  <td className="min-w-40 max-w-sm px-3 py-2">
                    <b>{k}{i + 1}</b>
                    {s.metin && <div className="line-clamp-2 text-xs text-selcuk-metin-soluk">{s.metin}</div>}
                  </td>
                  <td className="px-3 py-2">
                    <select className={`${kutu} w-20 ${s.a === null ? 'border-amber-400' : 'border-slate-300'}`} value={s.a ?? ''} aria-label={`${k}${i + 1} sorusunun A kitapçığındaki karşılığı`}
                      onChange={(e) => soruSec(i, e.target.value ? Number(e.target.value) : null)}>
                      <option value="">Seçin</option>
                      {Array.from({ length: soruSayisi }, (_, x) => <option key={x} value={x + 1}>A{x + 1}</option>)}
                    </select>
                  </td>
                  {siklarGorunur && (
                    <td className="px-3 py-2">
                      <div className="flex gap-1.5">
                        {[...s.sik].map((h, j) => (
                          <label key={j} className="flex flex-col items-center text-[11px] text-selcuk-metin-soluk">
                            {SIKLAR[j]}
                            <select className={`${kutu} w-11 px-0.5 text-center ${h !== SIKLAR[j] ? 'border-violet-400 bg-violet-50 text-violet-900' : 'border-slate-200 text-selcuk-metin'}`} value={h}
                              aria-label={`${k}${i + 1} sorusunun ${SIKLAR[j]} şıkkının A kitapçığındaki karşılığı`} onChange={(e) => sikSec(i, j, e.target.value)}>
                              {[...SIKLAR].map((x) => <option key={x}>{x}</option>)}
                            </select>
                          </label>
                        ))}
                      </div>
                    </td>
                  )}
                  <td className="whitespace-nowrap px-3 py-2">
                    <b>{cevaplar[i] || '–'}</b>
                    {s.a !== null && <span className="text-xs text-selcuk-metin-soluk"> (A{s.a}: {aCevaplari[s.a - 1] || '–'})</span>}
                  </td>
                  <td className="min-w-44 px-3 py-2 text-xs">
                    {s.a === null ? <span className="text-amber-800">Karşılığı seçilmedi</span>
                      : iptal ? <span className="text-selcuk-metin-soluk">İptal edilen soru</span>
                        : uyusmaz(i) ? <span className="font-semibold text-red-700">Uyuşmuyor: A'ya göre doğru cevap {beklenen}</span>
                          : !cevaplar[i] ? <span className="text-amber-800">Cevap girilmedi</span>
                            : s.guven && s.guven !== 'yuksek' ? <span className="flex items-center gap-1 text-amber-800"><AlertTriangle className="h-3.5 w-3.5" /> Kontrol edin</span>
                              : <span className="text-emerald-700">Uyumlu</span>}
                    {s.not && <div className="mt-0.5 text-amber-800">{s.not}</div>}
                  </td>
                </tr>
              )
            })}
            {yalnizSorunlu && sorunluSayi === 0 && <tr><td colSpan={5} className="px-3 py-6 text-center text-selcuk-metin-soluk">Kontrol edilecek soru yok.</td></tr>}
          </tbody>
        </table>
      </div>

      {yz && (
        <label className="flex items-start gap-2 rounded-lg border border-selcuk-altin bg-amber-50/60 p-3 text-sm font-semibold">
          <input type="checkbox" className="mt-0.5 h-4 w-4 accent-selcuk-altin" checked={yz.onay} onChange={(e) => yzDegistir({ ...yz, onay: e.target.checked })} />
          {k} kitapçığının yapay zekâ tarafından önerilen eşleştirmesini inceledim, onaylıyorum.
        </label>
      )}
    </div>
  )
}
