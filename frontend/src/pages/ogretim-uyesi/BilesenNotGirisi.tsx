import { useEffect, useMemo, useRef, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ArrowLeft, Check, Download, FileUp, History, Loader2, Save, Search, X } from 'lucide-react'
import RaporIndir from '../../components/RaporIndir'
import Sayfa from '../../components/layout/Sayfa'
import { Uyari } from '../../components/form'
import { api, dosyaIndir, hataMesaji } from '../../lib/api'
import { dersKokYolu, dersSorgulari } from '../../lib/dersler'
import { GerekceAlani, NotGecmisiTablosu } from '../../components/NotGecmisi'
import { gerekceGecerli } from '../../lib/notGecmisi'
import { bilesenNotlariSorgusu, planSorgusu, type BilesenNotlari, type NotOnizlemeSatiri } from '../../lib/plan'

const durumRozeti: Record<NotOnizlemeSatiri['durum'], { ad: string; stil: string }> = {
  Yeni: { ad: 'Yeni', stil: 'bg-emerald-100 text-emerald-800' },
  Degisti: { ad: 'Değişti', stil: 'bg-amber-100 text-amber-800' },
  Ayni: { ad: 'Aynı', stil: 'bg-slate-100 text-slate-600' },
  Silinecek: { ad: 'Silinecek', stil: 'bg-red-100 text-red-700' },
  Hatali: { ad: 'Hatalı', stil: 'bg-red-600 text-white' },
}

/** Taslak: öğrenci no → not metni ('' = not yok). */
type Taslak = Record<string, string>

const taslakOlustur = (l: BilesenNotlari): Taslak =>
  Object.fromEntries(l.ogrenciler.map((o) => [o.ogrenciNo, o.puan === null ? '' : String(o.puan)]))

/**
 * Sınav dışı bileşen (ödev, proje, kısa sınav…) not girişi. Notlar Excel şablonuyla yüklenir (önce önizlenir) veya
 * tabloda elle girilir/düzeltilir; Kaydet yalnızca değişen notları gönderir.
 */
export default function BilesenNotGirisi() {
  const params = useParams()
  const dersId = Number(params.dersId)
  const bilesenId = Number(params.bilesenId)
  const queryClient = useQueryClient()
  const ders = useQuery(dersSorgulari.detay(dersId))
  const plan = useQuery(planSorgusu(dersId))
  const notlar = useQuery(bilesenNotlariSorgusu(dersId, bilesenId))
  const [taslak, setTaslak] = useState<Taslak | null>(null)
  const [onizleme, setOnizleme] = useState<{ satirlar: NotOnizlemeSatiri[]; uyarilar: string[] } | null>(null)
  const [arama, setArama] = useState('')
  const [hata, setHata] = useState<string | null>(null)
  const [gerekce, setGerekce] = useState('')
  const dosyaInput = useRef<HTMLInputElement>(null)

  useEffect(() => {
    if (notlar.data && taslak === null) setTaslak(taslakOlustur(notlar.data))
  }, [notlar.data, taslak])

  // Bileşenin sınav girişi varsa notu sınavdan gelir; bu ekran salt okunurdur
  const sinavYolu = notlar.data?.sinavYolu ?? null
  const notGirebilir = !!plan.data?.notGirebilir && !sinavYolu
  const l = notlar.data

  const degisenler = useMemo(() => {
    if (!l || !taslak) return []
    const mevcut = taslakOlustur(l)
    const yeniNumaralar = Object.keys(taslak).filter((no) => !(no in mevcut))
    return [...l.ogrenciler.map((o) => o.ogrenciNo), ...yeniNumaralar].filter((no) => (taslak[no] ?? '') !== (mevcut[no] ?? ''))
  }, [l, taslak])

  // Mevcut bir notu değiştirmek veya silmek gerekçe ister (ilk not girişi istemez)
  const mevcutDegisen = useMemo(() => {
    if (!l || !taslak) return 0
    return l.ogrenciler.filter((o) => o.puan !== null && (taslak[o.ogrenciNo] ?? '') !== String(o.puan)).length
  }, [l, taslak])

  const enYuksek = l?.enYuksekNot ?? 100
  const gecersiz = taslak ? Object.entries(taslak).filter(([, v]) => v !== '' && (isNaN(Number(v.replace(',', '.'))) || Number(v.replace(',', '.')) < 0 || Number(v.replace(',', '.')) > enYuksek)).map(([k]) => k) : []

  const kaydet = useMutation({
    meta: { bildirim: 'Notlar kaydedildi' },
    mutationFn: async () => {
      const adlar = Object.fromEntries((onizleme?.satirlar ?? []).map((s) => [s.ogrenciNo, s.adSoyad]))
      const govde = degisenler.map((no) => ({
        ogrenciNo: no,
        adSoyad: l?.ogrenciler.find((o) => o.ogrenciNo === no)?.adSoyad ?? adlar[no] ?? '',
        puan: taslak![no] === '' ? null : Number(taslak![no].replace(',', '.')),
      }))
      return (await api.put<BilesenNotlari>(`/dersler/${dersId}/degerlendirme-plani/${bilesenId}/notlar`, { notlar: govde, gerekce: mevcutDegisen > 0 ? gerekce : null })).data
    },
    onSuccess: async (guncel) => {
      queryClient.setQueryData(bilesenNotlariSorgusu(dersId, bilesenId).queryKey, guncel)
      setTaslak(taslakOlustur(guncel))
      setOnizleme(null)
      setGerekce('')
      await queryClient.invalidateQueries({ queryKey: ['dersler', dersId, 'plan'], exact: true })
      await queryClient.invalidateQueries({ queryKey: ['donem', dersId] })
    },
  })

  const excelOku = useMutation({
    mutationFn: async (f: File) => {
      const form = new FormData()
      form.append('dosya', f)
      return (await api.post<{ satirlar: NotOnizlemeSatiri[]; uyarilar: string[] }>(`/dersler/${dersId}/degerlendirme-plani/${bilesenId}/notlar/onizle`, form)).data
    },
    onSuccess: (o) => { kaydet.reset(); setOnizleme(o) },
  })

  /** Önizlemedeki hatasız satırları tabloya yerleştirir (henüz kaydetmez). */
  const onizlemeyiUygula = () => {
    if (!onizleme) return
    setTaslak((t) => {
      const y = { ...t }
      for (const s of onizleme.satirlar) if (s.durum !== 'Hatali') y[s.ogrenciNo] = s.yeni === null ? '' : String(s.yeni)
      return y
    })
  }

  const breadcrumb = [
    { etiket: 'Sınav Değerlendirme Sistemi', yol: dersKokYolu(ders.data) },
    { etiket: ders.data?.ad ?? 'Ders', yol: `/dersler/${dersId}` },
    { etiket: l?.ad ?? 'Bileşen Notları' },
  ]

  if (!l || !taslak) {
    return (
      <Sayfa breadcrumb={breadcrumb}>
        {notlar.isError ? <Uyari tur="hata">{hataMesaji(notlar.error)}</Uyari> :
          <div className="flex justify-center p-10"><Loader2 className="h-6 w-6 animate-spin text-selcuk-mavi" /></div>}
      </Sayfa>
    )
  }

  const anahtar = arama.trim().toLocaleUpperCase('tr-TR')
  const ekstra = Object.keys(taslak).filter((no) => !l.ogrenciler.some((o) => o.ogrenciNo === no))
  const satirlar = [
    ...l.ogrenciler,
    ...ekstra.map((no) => ({ ogrenciNo: no, adSoyad: onizleme?.satirlar.find((s) => s.ogrenciNo === no)?.adSoyad ?? '', puan: null })),
  ].filter((o) => !anahtar || o.ogrenciNo.includes(anahtar) || o.adSoyad.includes(anahtar))
  const girilen = Object.values(taslak).filter((v) => v !== '').length

  return (
    <Sayfa breadcrumb={breadcrumb}>
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h1 className="text-2xl font-bold text-selcuk-lacivert">{l.ad} Notları</h1>
          <p className="mt-1 text-sm text-selcuk-metin-soluk">
            {ders.data?.kod} · {ders.data?.ad} · {l.bonus ? `Bonus: dönem notuna 0-${l.enYuksekNot} puan eklenir (not 100'ü geçemez)` : `Grup içi ağırlık %${l.agirlik}`} · {girilen}/{Object.keys(taslak).length} öğrencinin notu var
          </p>
        </div>
        <div className="flex flex-wrap gap-2">
          <RaporIndir rehber="bilesen-liste" yol={`/dersler/${dersId}/degerlendirme-plani/${bilesenId}/notlar/rapor`} etiket="Not Listesi" dosyaAdi="Not_Listesi" onHata={setHata}
            title="Kaydedilmiş notların listesi (PDF, Word, Excel)" />
          <button data-rehber="bilesen-sablon" className="btn-ikincil" onClick={() => { setHata(null); dosyaIndir(`/dersler/${dersId}/degerlendirme-plani/${bilesenId}/notlar/excel`, `${l.ad}_Notlari.xlsx`).catch((e) => setHata(hataMesaji(e))) }}>
            <Download className="h-4 w-4" /> Excel Şablonu
          </button>
          {notGirebilir && (
            <>
              <input ref={dosyaInput} type="file" accept=".xlsx" hidden
                onChange={(e) => { if (e.target.files?.[0]) excelOku.mutate(e.target.files[0]); e.target.value = '' }} />
              <button data-rehber="bilesen-excel-yukle" className="btn-ikincil" disabled={excelOku.isPending} onClick={() => dosyaInput.current?.click()}>
                {excelOku.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <FileUp className="h-4 w-4" />} Excel'den Yükle
              </button>
              <button data-rehber="bilesen-kaydet" className="btn-birincil" disabled={degisenler.length === 0 || gecersiz.length > 0 || (mevcutDegisen > 0 && !gerekceGecerli(gerekce)) || kaydet.isPending} onClick={() => kaydet.mutate()}>
                {kaydet.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Save className="h-4 w-4" />}
                Kaydet{degisenler.length > 0 && ` (${degisenler.length})`}
              </button>
            </>
          )}
        </div>
      </div>

      <div className="mt-4 space-y-3">
        {sinavYolu ? (
          <Uyari tur="bilgi">
            Bu bileşen için sınav girişi yapıldı; notlar sınavdan gelir.{' '}
            <Link className="font-semibold underline" to={`/dersler/${dersId}/sinav/${sinavYolu}`}>Sınav girişine git</Link>
          </Uyari>
        ) : !notGirebilir && <Uyari tur="bilgi">Notları salt okunur görüntülüyorsunuz; not girişi dersin eğitmenlerine aittir.</Uyari>}
        {hata && <Uyari tur="hata">{hata}</Uyari>}
        {excelOku.isError && <Uyari tur="hata">{hataMesaji(excelOku.error)}</Uyari>}
        {kaydet.isError && <Uyari tur="hata">{hataMesaji(kaydet.error)}</Uyari>}
        {gecersiz.length > 0 && <Uyari tur="hata">{gecersiz.join(', ')} numaralı öğrencilerin notu 0 ile {enYuksek} arasında bir sayı olmalıdır.</Uyari>}
        {notGirebilir && mevcutDegisen > 0 && (
          <div className="kart border-l-4 border-l-amber-400 p-4">
            <p className="mb-2 text-sm"><b>{mevcutDegisen}</b> öğrencinin kayıtlı notunu değiştiriyorsunuz; kaydetmek için gerekçe yazın.</p>
            <GerekceAlani deger={gerekce} degistir={setGerekce} ornek="Ör. Geç teslim cezası itiraz üzerine kaldırıldı" />
          </div>
        )}
      </div>

      {onizleme && (
        <section className="kart mt-5 overflow-hidden">
          <div className="flex flex-wrap items-center justify-between gap-3 p-4">
            <div>
              <h2 className="font-bold">Excel Önizlemesi</h2>
              <p className="text-xs text-selcuk-metin-soluk">
                {(['Yeni', 'Degisti', 'Silinecek', 'Hatali'] as const).map((d) => `${onizleme.satirlar.filter((s) => s.durum === d).length} ${durumRozeti[d].ad.toLowerCase()}`).join(' · ')}
              </p>
            </div>
            <div className="flex gap-2">
              <button className="btn-ikincil px-3 py-1.5 text-sm" onClick={() => setOnizleme(null)}><X className="h-4 w-4" /> Vazgeç</button>
              <button className="btn-mavi px-3 py-1.5 text-sm" onClick={onizlemeyiUygula}><Check className="h-4 w-4" /> Tabloya Uygula</button>
            </div>
          </div>
          {onizleme.uyarilar.length > 0 && (
            <div className="px-4 pb-3"><Uyari tur="uyari"><ul className="list-disc pl-4">{onizleme.uyarilar.map((u) => <li key={u}>{u}</li>)}</ul></Uyari></div>
          )}
          <div className="max-h-72 overflow-auto border-t border-slate-100">
            <table className="w-full text-sm">
              <thead className="sticky top-0 bg-slate-50 text-left text-xs text-selcuk-metin-soluk">
                <tr><th className="px-4 py-2">Öğrenci No</th><th className="px-3 py-2">Ad Soyad</th><th className="px-3 py-2 text-center">Mevcut</th><th className="px-3 py-2 text-center">Dosyada</th><th className="px-3 py-2">Durum</th></tr>
              </thead>
              <tbody>
                {onizleme.satirlar.filter((s) => s.durum !== 'Ayni').map((s) => (
                  <tr key={s.ogrenciNo} className="border-t border-slate-100">
                    <td className="px-4 py-1.5 font-mono">{s.ogrenciNo}</td>
                    <td className="px-3 py-1.5">{s.adSoyad}</td>
                    <td className="px-3 py-1.5 text-center">{s.eski ?? '—'}</td>
                    <td className="px-3 py-1.5 text-center font-semibold">{s.yeni ?? '—'}</td>
                    <td className="px-3 py-1.5">
                      <span className={`rounded-full px-2 py-0.5 text-[11px] font-semibold ${durumRozeti[s.durum].stil}`}>{durumRozeti[s.durum].ad}</span>
                      {s.hata && <span className="ml-2 text-xs text-red-700">{s.hata}</span>}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <p className="p-3 text-xs text-selcuk-metin-soluk">"Tabloya Uygula" hatasız satırları aşağıdaki tabloya yerleştirir; kaydetmek için Kaydet'e basın.</p>
        </section>
      )}

      <section data-rehber="bilesen-tablo" className="kart mt-5 overflow-hidden">
        <div className="flex items-center gap-3 p-4">
          <label className="relative max-w-sm flex-1">
            <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
            <input className="w-full rounded-lg border border-slate-300 py-2 pl-9 pr-3 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20"
              placeholder="Numara veya ad ara" value={arama} onChange={(e) => setArama(e.target.value)} aria-label="Öğrenci ara" />
          </label>
          {l.ogrenciler.length === 0 && ekstra.length === 0 && (
            <span className="text-sm text-selcuk-metin-soluk">Dersin öğrenci listesi henüz yok; Excel ile yüklediğiniz öğrenciler listeye eklenir.</span>
          )}
        </div>
        <div className="max-h-[60vh] overflow-auto border-t border-slate-100">
          <table className="w-full text-sm">
            <thead className="sticky top-0 bg-slate-50 text-left text-xs text-selcuk-metin-soluk">
              <tr><th className="px-4 py-2">Öğrenci No</th><th className="px-3 py-2">Ad Soyad</th><th className="w-36 px-3 py-2 text-center">{l?.bonus ? `Ek puan (0-${enYuksek})` : 'Not (100)'}</th></tr>
            </thead>
            <tbody>
              {satirlar.map((o) => {
                const deger = taslak[o.ogrenciNo] ?? ''
                const mevcut = o.puan === null ? '' : String(o.puan)
                const degisti = deger !== mevcut
                return (
                  <tr key={`${o.ogrenciNo} ${o.adSoyad}`} className={`border-t border-slate-100 ${degisti ? 'bg-amber-50/70' : ''}`}>
                    <td className="px-4 py-1.5 font-mono">{o.ogrenciNo}</td>
                    <td className="px-3 py-1.5">{o.adSoyad}</td>
                    <td className="px-3 py-1.5 text-center">
                      {notGirebilir ? (
                        <input inputMode="decimal" value={deger} aria-label={`${o.ogrenciNo} notu`}
                          onChange={(e) => setTaslak((t) => ({ ...t, [o.ogrenciNo]: e.target.value.trim() }))}
                          className={`w-20 rounded-md border px-2 py-1 text-center text-sm focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20 ${gecersiz.includes(o.ogrenciNo) ? 'border-red-400' : 'border-slate-300'}`} />
                      ) : <span className="font-semibold">{deger || '—'}</span>}
                    </td>
                  </tr>
                )
              })}
            </tbody>
          </table>
        </div>
      </section>

      <section data-rehber="bilesen-gecmis" className="mt-5">
        <h2 className="mb-2 flex items-center gap-2 font-bold text-selcuk-lacivert"><History className="h-5 w-5" /> Not Değişikliği Geçmişi</h2>
        <NotGecmisiTablosu kayitlar={l.degisiklikler ?? []} />
      </section>

      <div className="mt-6 flex justify-center">
        <Link to={`/dersler/${dersId}`} className="btn-ikincil"><ArrowLeft className="h-4 w-4" /> Derse Geri Dön</Link>
      </div>
    </Sayfa>
  )
}
