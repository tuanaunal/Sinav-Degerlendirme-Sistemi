import { useEffect, useMemo, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Ban, CheckCircle2, ChevronLeft, ChevronRight, Loader2 } from 'lucide-react'
import { Uyari } from '../../../components/form'
import NotDosyasiOnayPenceresi, { notDosyasiOnayi } from '../../../components/NotDosyasiOnayi'
import { api, hataMesaji } from '../../../lib/api'
import { esitDagit, puanYaz, sinavAnahtari, type AnahtarOnerisi, type CevapAnahtari, type SinavBilgisi, type SoruMetni } from '../../../lib/sinav'
import { SIKLAR as TUM_SIKLAR, bosEsleme, type KitapcikEslestirmeBilgisi, type SoruEsleme } from '../../../lib/kitapcik'
import { KitapcikEslestirme, type YzEslestirme } from './KitapcikEslestirme'
import { SoruDosyasiKarti } from './SoruDosyasiKarti'

const SIKLAR = ['A', 'B', 'C', 'D', 'E']
const harf = (i: number) => String.fromCharCode(65 + i)

const kutu =
  'rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20 disabled:bg-slate-50 disabled:text-slate-400'

/**
 * 2. adım: maksimum puan, kitapçık sayısı, soru puanları, her kitapçığın cevap anahtarı ve kitapçıkların A ile eşleştirmesi.
 * İptal edilen soru herkese tam puan verir; iptal A kitapçığındaki soru numarasına göre işaretlenir.
 */
export default function Adim2CevapAnahtari({ sinav, geri, ileri }: { sinav: SinavBilgisi; geri: () => void; ileri: () => void }) {
  const queryClient = useQueryClient()
  const veri = useQuery({
    queryKey: ['cevap-anahtari', sinav.id],
    queryFn: async () => (await api.get<CevapAnahtari>(`/sinavlar/${sinav.id}/cevap-anahtari`)).data,
  })

  const eslestirme = useQuery({
    queryKey: ['kitapcik-eslestirme', sinav.id],
    queryFn: async () => (await api.get<KitapcikEslestirmeBilgisi>(`/sinavlar/${sinav.id}/kitapcik-eslestirme`)).data,
  })

  const [maks, setMaks] = useState(100)
  const [soruSayisi, setSoruSayisi] = useState(25)
  const [kitapcikSayisi, setKitapcikSayisi] = useState(1)
  const [dinamik, setDinamik] = useState(true)
  const [coklu, setCoklu] = useState(false)
  const [elPuanlari, setElPuanlari] = useState<number[]>([])
  const [cevaplar, setCevaplar] = useState<string[][]>([])
  const [iptalListesi, setIptalListesi] = useState<boolean[]>([])
  // Yapay zekâ önerisinden aktarılan soru metinleri ve çağrı (kaydedilince kesinleşir)
  const [eslemeler, setEslemeler] = useState<Record<string, SoruEsleme[]>>({})
  const [yzEslestirme, setYzEslestirme] = useState<Record<string, YzEslestirme>>({})
  const [aktarilan, setAktarilan] = useState<{ cagriId: number; metinler: SoruMetni[]; ozet: string } | null>(null)

  useEffect(() => {
    if (!veri.data) return
    const d = veri.data
    setMaks(d.maksimumPuan)
    setSoruSayisi(d.soruSayisi)
    setKitapcikSayisi(d.kitapcikSayisi)
    setDinamik(d.puanlariDinamikDagit)
    setCoklu(d.birdenFazlaDogruKabul)
    setElPuanlari(d.sorular.map((s) => s.puan))
    setCevaplar(d.kitapciklar.map((k) => k.cevaplar))
    setIptalListesi(d.sorular.map((s) => s.iptal))
  }, [veri.data])

  useEffect(() => {
    if (!eslestirme.data) return
    setEslemeler(Object.fromEntries(eslestirme.data.kitapciklar.map((k) => [k.kitapcik,
      k.anaSoruNolari.map((a, i) => ({ a, sik: k.sikEslemeleri?.[i] ?? TUM_SIKLAR }))])))
    setYzEslestirme({})
  }, [eslestirme.data])

  // Soru veya kitapçık sayısı değişince dizileri boyutlandır (girilenler korunur)
  const boyutla = (dizi: string[], n: number) => Array.from({ length: n }, (_, i) => dizi[i] ?? '')
  const tumCevaplar = useMemo(
    () => Array.from({ length: kitapcikSayisi }, (_, k) => boyutla(cevaplar[k] ?? [], soruSayisi)),
    [cevaplar, kitapcikSayisi, soruSayisi],
  )
  const puanlar = dinamik ? esitDagit(maks, soruSayisi) : Array.from({ length: soruSayisi }, (_, i) => elPuanlari[i] ?? 0)
  const iptaller = Array.from({ length: soruSayisi }, (_, i) => iptalListesi[i] ?? false)
  /** A dışındaki kitapçıklar ve eşleştirmeleri; soru sayısı azaldıysa olmayan A sorusuna bağlı satırlar boşalır */
  const digerKitapciklar = Array.from({ length: kitapcikSayisi - 1 }, (_, i) => harf(i + 1))
  const tumEslemeler = Object.fromEntries(digerKitapciklar.map((k) => [k, Array.from({ length: soruSayisi }, (_, i) => {
    const e = eslemeler[k]?.[i] ?? bosEsleme()
    return e.a !== null && e.a > soruSayisi ? bosEsleme() : e
  })]))
  const iptalDegistir = (soru: number) => setIptalListesi(iptaller.map((x, i) => (i === soru ? !x : x)))
  const puanToplami = Math.round(puanlar.reduce((a, b) => a + b, 0) * 100) / 100

  const sikSec = (k: number, soru: number, sik: string) =>
    setCevaplar(() => {
      const yeni = tumCevaplar.map((x) => [...x])
      const mevcut = yeni[k][soru]
      if (coklu) yeni[k][soru] = mevcut.includes(sik) ? mevcut.replace(sik, '') : [...mevcut + sik].sort().join('')
      else yeni[k][soru] = mevcut === sik ? '' : sik
      return yeni
    })

  const kitapcigaYukle = (k: number, metin: string) =>
    setCevaplar(() => {
      const yeni = tumCevaplar.map((x) => [...x])
      // Boş (' ') ve çoklu işaretleme ('*') optikte anahtar olamaz; o sorular boş bırakılır
      yeni[k] = Array.from({ length: soruSayisi }, (_, i) => (SIKLAR.includes(metin[i] ?? '') ? metin[i] : ''))
      return yeni
    })

  /** Öneriyi düzenleyiciye aktarır: A kitapçığı cevapları, (hepsinde varsa) puanlar ve soru metinleri. Kaydetmez. */
  const oneriyiAktar = (o: AnahtarOnerisi) => {
    // Karma sınavda klasik sorular ayrı; anahtar yalnızca test sorularını kapsar
    const n = sinav.format === 'Karma' ? soruSayisi : Math.max(soruSayisi, ...o.sorular.map((s) => s.soruNo))
    const secilenler = o.sorular.filter((s) => s.soruNo <= n)
    setSoruSayisi(n)
    setCevaplar(() => {
      const yeni = Array.from({ length: kitapcikSayisi }, (_, k) => boyutla(tumCevaplar[k] ?? [], n))
      for (const s of secilenler) if (s.cevap) yeni[0][s.soruNo - 1] = coklu ? s.cevap : s.cevap[0]
      return yeni
    })
    if (secilenler.length === n && secilenler.every((s) => s.puan)) {
      setDinamik(false)
      setElPuanlari(Array.from({ length: n }, (_, i) => secilenler.find((s) => s.soruNo === i + 1)!.puan!))
      setMaks(Math.round(secilenler.reduce((t, s) => t + s.puan!, 0) * 100) / 100)
    }
    setAktarilan({
      cagriId: o.cagriId,
      metinler: secilenler.map((s) => ({ soruNo: s.soruNo, metin: s.metin, secenekler: s.secenekler })),
      ozet: `${secilenler.filter((s) => s.cevap).length} cevap A kitapçığına aktarıldı (model ${o.model}).`,
    })
  }

  // Notlar hesaplandıktan sonra anahtar değişip puanlar değişiyorsa sunucu 409 ile listeyi döner; gerekçeyle yeniden gönderilir
  const kaydet = useMutation({
    meta: { bildirim: 'Cevap anahtarı kaydedildi' },
    mutationFn: async (gerekce?: string) =>
      (await api.put<SinavBilgisi>(`/sinavlar/${sinav.id}/cevap-anahtari`, {
        soruSayisi,
        maksimumPuan: maks,
        kitapcikSayisi,
        puanlariDinamikDagit: dinamik,
        birdenFazlaDogruKabul: coklu,
        sorular: puanlar.map((p, i) => ({ soruNo: i + 1, puan: p, iptal: iptaller[i] })),
        kitapciklar: tumCevaplar.map((c, i) => ({ kitapcik: harf(i), cevaplar: c })),
        soruMetinleri: aktarilan?.metinler ?? null,
        yzOneriCagriId: aktarilan?.cagriId ?? null,
        gerekce: gerekce ?? null,
        eslestirme: kitapcikSayisi < 2 ? null : digerKitapciklar.map((k) => ({
          kitapcik: k,
          anaSoruNolari: tumEslemeler[k].map((e) => e.a),
          sikEslemeleri: tumEslemeler[k].map((e) => (e.sik === TUM_SIKLAR ? null : e.sik)),
        })),
        eslestirmeCagrilari: digerKitapciklar.map((k) => yzEslestirme[k]?.cagriId).filter(Boolean),
      })).data,
    onSuccess: (s) => {
      queryClient.setQueryData(sinavAnahtari(s.dersId, s.yol), s)
      for (const a of ['cevap-anahtari', 'kitapcik-eslestirme', 'ogrenme-ciktilari', 'notlar']) queryClient.invalidateQueries({ queryKey: [a, s.id] })
      ileri()
    },
  })

  if (veri.isLoading || eslestirme.isLoading) return <div className="kart flex justify-center p-10"><Loader2 className="h-6 w-6 animate-spin text-selcuk-mavi" /></div>
  if (veri.isError || eslestirme.isError) return <Uyari tur="hata">{hataMesaji(veri.error ?? eslestirme.error)}</Uyari>

  // İptal edilen sorunun (diğer kitapçıklardaki karşılığının da) cevabı girilmeyebilir
  const iptalMi = (k: number, i: number) => {
    const a = k === 0 ? i + 1 : tumEslemeler[harf(k)][i].a
    return a !== null && iptaller[a - 1]
  }
  const eksik = tumCevaplar.reduce((t, c, k) => t + c.filter((x, i) => !x && !iptalMi(k, i)).length, 0)
  const eslesmeyen = digerKitapciklar.reduce((t, k) => t + tumEslemeler[k].filter((e) => e.a === null).length, 0)
  const onaysiz = digerKitapciklar.filter((k) => yzEslestirme[k] && !yzEslestirme[k].onay)
  const iptalSayisi = iptaller.filter(Boolean).length

  return (
    <div className="kart p-5 sm:p-6">
      <SoruDosyasiKarti sinav={sinav} aktar={oneriyiAktar} />
      {aktarilan && (
        <div className="mb-4"><Uyari tur="bilgi">Yapay zekâ önerisi: {aktarilan.ozet} Cevapları kontrol edin; "Kaydet ve İleri" ile onayladığınızda anahtar kesinleşir.</Uyari></div>
      )}
      <div data-rehber="sinav2-ayarlar" className="flex flex-wrap items-end gap-x-6 gap-y-4 border-b border-slate-100 pb-5">
        <label className="text-sm font-semibold">
          Maksimum Puan
          <input type="number" min={1} max={1000} className={`${kutu} mt-1.5 block w-32`} value={maks}
            onChange={(e) => setMaks(Number(e.target.value))} />
        </label>
        <label className="text-sm font-semibold">
          Soru Sayısı
          <input type="number" min={1} max={200} className={`${kutu} mt-1.5 block w-28`} value={soruSayisi}
            onChange={(e) => setSoruSayisi(Math.max(1, Math.min(200, Number(e.target.value))))} />
        </label>
        <label className="text-sm font-semibold">
          Kitapçık Sayısı
          <select className={`${kutu} mt-1.5 block w-40`} value={kitapcikSayisi} onChange={(e) => setKitapcikSayisi(Number(e.target.value))}>
            {[1, 2, 3, 4, 5].map((n) => (
              <option key={n} value={n}>{n} ({Array.from({ length: n }, (_, i) => harf(i)).join(', ')})</option>
            ))}
          </select>
        </label>
        <label className="flex items-center gap-2 pb-2 text-sm font-semibold">
          <input type="checkbox" className="h-4 w-4 accent-selcuk-altin" checked={dinamik} onChange={(e) => {
            if (!e.target.checked) setElPuanlari(puanlar)
            setDinamik(e.target.checked)
          }} />
          Puanları Dinamik Dağıt
        </label>
        <label className="flex items-center gap-2 pb-2 text-sm font-semibold">
          <input type="checkbox" className="h-4 w-4 accent-selcuk-altin" checked={coklu} onChange={(e) => setCoklu(e.target.checked)} />
          Birden fazla şıkkı doğru kabul et
        </label>
      </div>

      {!dinamik && (
        <p className={`mt-3 text-sm font-semibold ${Math.abs(puanToplami - maks) < 0.01 ? 'text-emerald-600' : 'text-red-600'}`}>
          Soru puanları toplamı: {puanYaz(puanToplami)} / {puanYaz(maks)}
        </p>
      )}

      <div className={`mt-5 grid gap-5 ${kitapcikSayisi > 1 ? 'xl:grid-cols-2' : ''}`}>
        {tumCevaplar.map((kitapcik, k) => (
          <KitapcikKarti
            key={k}
            harf={harf(k)}
            cevaplar={kitapcik}
            puanlar={puanlar}
            dinamik={dinamik}
            secenekler={veri.data!.optikSecenekleri}
            sikSec={(soru, sik) => sikSec(k, soru, sik)}
            puanDegistir={(soru, p) => setElPuanlari(puanlar.map((x, i) => (i === soru ? p : x)))}
            optiktenYukle={(m) => kitapcigaYukle(k, m)}
            iptaller={k === 0 ? iptaller : undefined}
            iptalDegistir={k === 0 ? iptalDegistir : undefined}
          />
        ))}
      </div>

      {iptalSayisi > 0 && (
        <div className="mt-4">
          <Uyari tur="uyari">
            {iptaller.map((x, i) => (x ? `${i + 1}` : null)).filter(Boolean).join(', ')}. {iptalSayisi === 1 ? 'soru' : 'sorular'} iptal edildi; tüm öğrencilere bu {iptalSayisi === 1 ? 'sorunun' : 'soruların'} tam puanı verilecek.
            {kitapcikSayisi > 1 && ' Diğer kitapçıklardaki karşılıkları kitapçık eşleştirmesiyle bulunur.'}
          </Uyari>
        </div>
      )}

      {kitapcikSayisi > 1 && (
        <KitapcikEslestirme sinav={sinav} soruSayisi={soruSayisi} kitapciklar={digerKitapciklar} eslemeler={tumEslemeler}
          degistir={(k, satirlar) => setEslemeler((s) => ({ ...s, [k]: satirlar }))}
          aCevaplari={tumCevaplar[0]} iptaller={iptaller}
          cevaplar={Object.fromEntries(digerKitapciklar.map((k, i) => [k, tumCevaplar[i + 1]]))}
          cevaplariYaz={(k, yeni) => setCevaplar(tumCevaplar.map((c, i) => (harf(i) === k ? yeni : c)))}
          yz={yzEslestirme}
          yzDegistir={(k, d) => setYzEslestirme((s) => {
            const yeni = { ...s }
            if (d) yeni[k] = d
            else delete yeni[k]
            return yeni
          })} />
      )}

      <AnahtarSurumleri sinavId={sinav.id} />
      {kaydet.isError && !notDosyasiOnayi(kaydet.error) && <div className="mt-4"><Uyari tur="hata">{hataMesaji(kaydet.error)}</Uyari></div>}
      {notDosyasiOnayi(kaydet.error) && (
        <NotDosyasiOnayPenceresi onay={notDosyasiOnayi(kaydet.error)!} gonder={(g) => kaydet.mutate(g)} bekliyor={kaydet.isPending}
          hata={kaydet.error} kapat={() => kaydet.reset()} />
      )}

      <div className="mt-6 flex flex-wrap items-center justify-between gap-3">
        <button className="btn-ikincil" onClick={geri}><ChevronLeft className="h-4 w-4" /> Geri</button>
        <div className="flex flex-wrap items-center justify-end gap-3">
          {eksik > 0 ? (
            <span className="text-sm text-amber-700">{eksik} cevap eksik</span>
          ) : onaysiz.length > 0 ? (
            <span className="text-sm text-amber-700">{onaysiz.join(', ')} kitapçığı eşleştirmesini inceleyip onaylayın</span>
          ) : eslesmeyen > 0 ? (
            <span className="text-sm text-amber-700">Kitapçık eşleştirmesi eksik; 5. adımdan önce tamamlanmalıdır</span>
          ) : (
            <span className="flex items-center gap-1 text-sm text-emerald-600"><CheckCircle2 className="h-4 w-4" /> Tüm cevaplar girildi</span>
          )}
          <button data-rehber="sinav2-kaydet" className="btn-birincil" disabled={kaydet.isPending || eksik > 0 || onaysiz.length > 0} onClick={() => kaydet.mutate(undefined)}>
            {kaydet.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : null} Kaydet ve İleri <ChevronRight className="h-4 w-4" />
          </button>
        </div>
      </div>
    </div>
  )
}

function KitapcikKarti({
  harf, cevaplar, puanlar, dinamik, secenekler, sikSec, puanDegistir, optiktenYukle, iptaller, iptalDegistir,
}: {
  harf: string
  cevaplar: string[]
  puanlar: number[]
  dinamik: boolean
  secenekler: CevapAnahtari['optikSecenekleri']
  sikSec: (soru: number, sik: string) => void
  puanDegistir: (soru: number, puan: number) => void
  optiktenYukle: (cevaplar: string) => void
  /** Yalnızca A kitapçığında verilir: iptal soru numaraları A'ya göredir */
  iptaller?: boolean[]
  iptalDegistir?: (soru: number) => void
}) {
  const [manuel, setManuel] = useState(false)
  const [secili, setSecili] = useState('')
  // Önce bu kitapçığın cevap anahtarı kağıdı, sonra diğer anahtarlar, sonra öğrenci kağıtları
  const sirali = [...secenekler].sort(
    (a, b) => Number(b.cevapAnahtariMi && b.kitapcik === harf) - Number(a.cevapAnahtariMi && a.kitapcik === harf),
  )
  const girilen = cevaplar.filter((c, i) => c || iptaller?.[i]).length

  return (
    <div data-rehber="sinav2-kitapcik" className="rounded-xl border border-slate-200 p-4">
      <div className="flex items-center justify-between">
        <h3 className="text-lg font-semibold">Kitapçık {harf}</h3>
        <span className="text-xs text-selcuk-metin-soluk">{girilen}/{cevaplar.length} cevap</span>
      </div>

      <div className="mt-3 rounded-xl border border-selcuk-altin bg-amber-50/60 p-3">
        <label className="text-sm font-semibold">
          Optikten seç
          <select
            className={`${kutu} mt-1.5 block w-full`}
            disabled={manuel}
            value={secili}
            onChange={(e) => {
              setSecili(e.target.value)
              const s = secenekler.find((x) => String(x.id) === e.target.value)
              if (s) optiktenYukle(s.cevaplar)
            }}
          >
            <option value="">Satır seçin…</option>
            {sirali.map((s) => <option key={s.id} value={s.id}>{s.etiket}</option>)}
          </select>
        </label>
        <label className="mt-2 flex items-center gap-2 text-sm font-semibold">
          <input type="checkbox" className="h-4 w-4 accent-selcuk-altin" checked={manuel} onChange={(e) => {
            setManuel(e.target.checked)
            if (e.target.checked) setSecili('')
          }} />
          Optik dosyası kullanmadan manuel giriş yap
        </label>
      </div>

      <div className="mt-4 text-sm font-semibold">Sorular ({cevaplar.length})</div>
      <div className="mt-2 max-h-[560px] space-y-2 overflow-y-auto pr-1">
        {cevaplar.map((c, i) => {
          const iptal = iptaller?.[i] ?? false
          return (
          <div key={i} className={`rounded-lg border px-3 py-2.5 ${iptal ? 'border-red-200 bg-red-50/50' : c ? 'border-slate-200' : 'border-amber-300 bg-amber-50/40'}`}>
            <div className="flex items-center justify-between gap-3">
              <span className="text-sm font-semibold">
                Soru {i + 1}
                {iptal && <span className="ml-2 rounded-full bg-red-100 px-2 py-0.5 text-xs font-semibold text-red-700">İptal · herkese tam puan</span>}
              </span>
              <div className="flex items-center gap-3">
              {iptalDegistir && (
                <button type="button" onClick={() => iptalDegistir(i)} aria-pressed={iptal}
                  className={`inline-flex items-center gap-1 rounded-md border px-2 py-1 text-xs font-semibold ${
                    iptal ? 'border-red-300 bg-red-100 text-red-700' : 'border-slate-200 text-selcuk-metin-soluk hover:bg-slate-50'
                  }`}>
                  <Ban className="h-3.5 w-3.5" /> {iptal ? 'İptali kaldır' : 'İptal'}
                </button>
              )}
              <label className="flex items-center gap-2 text-xs font-semibold text-selcuk-metin-soluk">
                Puan
                {dinamik ? (
                  <span className="w-14 text-right text-sm text-selcuk-metin">{puanYaz(puanlar[i])}</span>
                ) : (
                  <input type="number" min={0} step={0.5} className={`${kutu} w-20 px-2 py-1 text-right`} value={puanlar[i]}
                    aria-label={`Soru ${i + 1} puanı`} onChange={(e) => puanDegistir(i, Number(e.target.value))} />
                )}
              </label>
              </div>
            </div>
            <div className={`mt-2 flex gap-2 ${iptal ? 'opacity-50' : ''}`}>
              {SIKLAR.map((s) => {
                const secik = c.includes(s)
                return (
                  <button
                    key={s}
                    type="button"
                    onClick={() => sikSec(i, s)}
                    aria-pressed={secik}
                    aria-label={`Soru ${i + 1} şık ${s}`}
                    className={`h-9 w-10 rounded-lg border text-sm font-bold transition-colors ${
                      secik ? 'border-selcuk-altin bg-selcuk-altin text-selcuk-lacivert' : 'border-slate-200 bg-slate-50 text-selcuk-metin hover:bg-slate-100'
                    }`}
                  >
                    {s}
                  </button>
                )
              })}
            </div>
          </div>
          )
        })}
      </div>
    </div>
  )
}

interface AnahtarSurumu { surumNo: number; tarih: string; kaydedenAdi: string; gerekce: string | null; ozet: string }

/** Cevap anahtarının sürüm geçmişi: her kayıtta değişenler, kaydeden, tarih ve (varsa) gerekçe. Yönerge: cevap anahtarları sürümlenir. */
function AnahtarSurumleri({ sinavId }: { sinavId: number }) {
  const [acik, setAcik] = useState(false)
  const veri = useQuery({
    queryKey: ['cevap-anahtari', sinavId, 'surumler'],
    queryFn: async () => (await api.get<AnahtarSurumu[]>(`/sinavlar/${sinavId}/cevap-anahtari/surumler`)).data,
  })
  if (!veri.data?.length) return null
  return (
    <div className="mt-4 rounded-lg border border-slate-200">
      <button className="flex w-full items-center justify-between px-4 py-2.5 text-left text-sm font-semibold" onClick={() => setAcik((a) => !a)}>
        <span>Cevap anahtarı sürüm geçmişi ({veri.data.length})</span>
        <span className="text-xs font-normal text-selcuk-metin-soluk">{acik ? 'Gizle' : 'Göster'}</span>
      </button>
      {acik && (
        <ol className="space-y-2 border-t border-slate-100 px-4 py-3">
          {veri.data.map((v) => (
            <li key={v.surumNo} className="text-sm">
              <div className="flex flex-wrap items-center gap-x-2 text-xs text-selcuk-metin-soluk">
                <b className="text-selcuk-lacivert">Sürüm {v.surumNo}</b>
                <span>{new Date(v.tarih).toLocaleString('tr-TR')} · {v.kaydedenAdi}</span>
              </div>
              <div className="mt-0.5">{v.ozet}</div>
              {v.gerekce && <div className="mt-0.5 text-xs text-selcuk-metin-soluk">Gerekçe: {v.gerekce}</div>}
            </li>
          ))}
        </ol>
      )}
    </div>
  )
}
