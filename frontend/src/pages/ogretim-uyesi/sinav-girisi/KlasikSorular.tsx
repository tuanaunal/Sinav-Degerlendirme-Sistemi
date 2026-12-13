import { useEffect, useRef, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { CheckCircle2, ChevronRight, Download, FileUp, Loader2, PenLine, Save } from 'lucide-react'
import { Uyari } from '../../../components/form'
import NotDosyasiOnayPenceresi, { notDosyasiOnayi } from '../../../components/NotDosyasiOnayi'
import { api, dosyaIndir, hataMesaji } from '../../../lib/api'
import { puanYaz, sinavAnahtari, type SinavBilgisi } from '../../../lib/sinav'

interface KlasikAyarlari {
  testSoruSayisi: number
  testPuani: number
  klasikSoruSayisi: number
  sorular: { soruNo: number; puan: number }[]
  notlarYuklendi: boolean
}

interface KlasikNotSonucu {
  puanlanan: number
  notuOlmayan: number
  sinavaGirmeyenler: string[]
  listedeOlmayanlar: string[]
  uyarilar: string[]
}

const kutu =
  'w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20'

const ayarSorgusu = (sinavId: number) => ({
  queryKey: ['sinav', sinavId, 'klasik'] as const,
  queryFn: async () => (await api.get<KlasikAyarlari>(`/sinavlar/${sinavId}/klasik/ayarlar`)).data,
})

/**
 * Karma sınav, 2. adım: test sorularının cevap anahtarından sonra klasik soruların sayısı ve puanları. Klasik sorular test
 * sorularından sonra numaralanır (ör. 25 test + 2 klasik → S26, S27); sınavın toplam puanı test + klasik puanıdır.
 */
export function KlasikAyarKarti({ sinav, ileri }: { sinav: SinavBilgisi; ileri: () => void }) {
  const queryClient = useQueryClient()
  const anahtarKayitli = sinav.tamamlananAdim >= 2
  const ayar = useQuery({ ...ayarSorgusu(sinav.id), enabled: anahtarKayitli })
  const [puanlar, setPuanlar] = useState<string[] | null>(null)

  useEffect(() => {
    if (ayar.data && puanlar === null) setPuanlar(ayar.data.sorular.length > 0 ? ayar.data.sorular.map((s) => String(s.puan)) : ['10'])
  }, [ayar.data, puanlar])

  const kaydet = useMutation({
    meta: { bildirim: 'Klasik sorular kaydedildi' },
    mutationFn: async () => (await api.put<KlasikAyarlari>(`/sinavlar/${sinav.id}/klasik/ayarlar`, { puanlar: puanlar!.map((p) => Number(p.replace(',', '.'))) })).data,
    onSuccess: async (a) => {
      queryClient.setQueryData(ayarSorgusu(sinav.id).queryKey, a)
      await queryClient.invalidateQueries({ queryKey: sinavAnahtari(sinav.dersId, sinav.yol) })
      ileri()
    },
  })

  const sayi = puanlar?.length ?? 0
  const sayiAyarla = (n: number) => setPuanlar((l) => {
    const y = [...(l ?? [])]
    while (y.length < n) y.push(y[y.length - 1] ?? '10')
    return y.slice(0, n)
  })
  const toplam = (puanlar ?? []).reduce((t, p) => t + (Number(p.replace(',', '.')) || 0), 0)
  const gecersiz = (puanlar ?? []).some((p) => !(Number(p.replace(',', '.')) > 0))
  const t = ayar.data?.testSoruSayisi ?? 0

  return (
    <section data-rehber="sinav2-klasik" className="kart mt-5 p-5 sm:p-6">
      <h2 className="flex items-center gap-2 text-lg font-bold text-selcuk-lacivert"><PenLine className="h-5 w-5" /> Klasik Sorular</h2>
      <p className="mt-1 text-sm text-selcuk-metin-soluk">
        Karma sınavda test soruları optikten, klasik sorular not dosyasından puanlanır. Klasik sorular test sorularından sonra
        numaralanır; notlarını 4. adımda (Not Düzenleme) yükleyeceksiniz.
      </p>
      {!anahtarKayitli ? (
        <div className="mt-4"><Uyari tur="bilgi">Önce yukarıda test sorularının cevap anahtarını kaydedin.</Uyari></div>
      ) : !ayar.data || !puanlar ? (
        <div className="flex justify-center p-6"><Loader2 className="h-5 w-5 animate-spin text-selcuk-mavi" /></div>
      ) : (
        <div className="mt-4 space-y-4">
          {kaydet.isError && <Uyari tur="hata">{hataMesaji(kaydet.error)}</Uyari>}
          {ayar.data.notlarYuklendi && <Uyari tur="uyari">Klasik notlar yüklendi. Soru sayısını veya puanları değiştirirseniz notları yeniden yüklemeniz gerekir.</Uyari>}
          <div className="flex flex-wrap items-end gap-4">
            <label className="w-40 text-xs font-semibold text-selcuk-metin-soluk">
              Klasik soru sayısı
              <input type="number" min={1} max={20} className={`${kutu} mt-1`} value={sayi}
                onChange={(e) => sayiAyarla(Math.min(20, Math.max(1, Number(e.target.value) || 1)))} />
            </label>
            <div className="text-sm">
              Test: <b>{t} soru · {puanYaz(ayar.data.testPuani)} puan</b> &nbsp;+&nbsp; Klasik: <b>{sayi} soru · {puanYaz(toplam)} puan</b>
              &nbsp;=&nbsp; <b className="text-selcuk-lacivert">{puanYaz(ayar.data.testPuani + toplam)} puan</b>
            </div>
          </div>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-3 lg:grid-cols-5">
            {puanlar.map((p, i) => (
              <label key={i} className="text-xs font-semibold text-selcuk-metin-soluk">
                S{t + i + 1} puanı
                <input inputMode="decimal" className={`${kutu} mt-1`} value={p} aria-label={`S${t + i + 1} puanı`}
                  onChange={(e) => setPuanlar((l) => l!.map((x, j) => (j === i ? e.target.value.trim() : x)))} />
              </label>
            ))}
          </div>
          <div className="flex justify-end">
            <button className="btn-birincil" disabled={gecersiz || kaydet.isPending} onClick={() => kaydet.mutate()}>
              {kaydet.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Save className="h-4 w-4" />} Klasik Soruları Kaydet ve İleri <ChevronRight className="h-4 w-4" />
            </button>
          </div>
        </div>
      )}
    </section>
  )
}

/** Karma sınav, 4. adım: klasik soru notları (şablon indir, doldur, yükle). Yüklenmeden not düzenleme tamamlanamaz. */
export function KlasikNotKarti({ sinav }: { sinav: SinavBilgisi }) {
  const queryClient = useQueryClient()
  const ayar = useQuery(ayarSorgusu(sinav.id))
  const dosyaInput = useRef<HTMLInputElement>(null)
  const [hata, setHata] = useState<string | null>(null)

  const yukle = useMutation({
    meta: { bildirim: 'Klasik notlar yüklendi' },
    mutationFn: async ({ f, gerekce }: { f: File; gerekce?: string }) => {
      const form = new FormData()
      form.append('dosya', f)
      if (gerekce) form.append('gerekce', gerekce)
      return (await api.post<KlasikNotSonucu>(`/sinavlar/${sinav.id}/klasik/notlar`, form)).data
    },
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['sinav', sinav.id, 'klasik'] })
      await queryClient.invalidateQueries({ queryKey: ['notlar', sinav.id] })
      await queryClient.invalidateQueries({ queryKey: sinavAnahtari(sinav.dersId, sinav.yol) })
    },
  })

  const a = ayar.data
  const yuklendi = a?.notlarYuklendi
  return (
    <section data-rehber="sinav4-klasik-not" className={`kart mb-5 border-l-4 p-5 ${yuklendi ? 'border-l-emerald-500' : 'border-l-amber-400'}`}>
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 className="flex items-center gap-2 font-bold">
            {yuklendi ? <CheckCircle2 className="h-5 w-5 text-emerald-600" /> : <PenLine className="h-5 w-5 text-amber-600" />} Klasik Soru Notları
          </h2>
          <p className="mt-0.5 text-sm text-selcuk-metin-soluk">
            {a ? `Klasik sorular: ${a.sorular.map((s) => `S${s.soruNo} (${puanYaz(s.puan)}p)`).join(', ')}. ` : ''}
            {yuklendi ? 'Notlar yüklendi; puanlar test puanına eklendi. Düzeltmek için şablonu yeniden yükleyin.' : 'Şablonu indirip klasik soru puanlarını girin ve yükleyin. Yüklenmeden ileri geçilemez.'}
          </p>
        </div>
        <div className="flex gap-2">
          <button className="btn-ikincil px-3 py-1.5 text-sm" onClick={() => { setHata(null); dosyaIndir(`/sinavlar/${sinav.id}/klasik/sablon`, 'Klasik_Not_Sablonu.xlsx').catch((e) => setHata(hataMesaji(e))) }}>
            <Download className="h-4 w-4" /> Şablon
          </button>
          <input ref={dosyaInput} type="file" accept=".xlsx" hidden
            onChange={(e) => { if (e.target.files?.[0]) yukle.mutate({ f: e.target.files[0] }); e.target.value = '' }} />
          <button className="btn-birincil px-3 py-1.5 text-sm" disabled={yukle.isPending} onClick={() => dosyaInput.current?.click()}>
            {yukle.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <FileUp className="h-4 w-4" />} Notları Yükle
          </button>
        </div>
      </div>
      {hata && <div className="mt-3"><Uyari tur="hata">{hata}</Uyari></div>}
      {yukle.isError && !notDosyasiOnayi(yukle.error) && <div className="mt-3"><Uyari tur="hata">{hataMesaji(yukle.error)}</Uyari></div>}
      {notDosyasiOnayi(yukle.error) && yukle.variables && (
        <NotDosyasiOnayPenceresi onay={notDosyasiOnayi(yukle.error)!} gonder={(g) => yukle.mutate({ f: yukle.variables!.f, gerekce: g })}
          bekliyor={yukle.isPending} hata={null} kapat={() => yukle.reset()} />
      )}
      {yukle.data && (
        <div className="mt-3">
          <Uyari tur={yukle.data.notuOlmayan > 0 || yukle.data.sinavaGirmeyenler.length > 0 ? 'uyari' : 'basari'}>
            {yukle.data.puanlanan} öğrencinin klasik notu işlendi.
            {yukle.data.notuOlmayan > 0 && ` Sınava giren ${yukle.data.notuOlmayan} öğrencinin klasik notu yok; 0 sayıldı.`}
            {yukle.data.sinavaGirmeyenler.length > 0 && ` Optiğe göre sınava girmeyen ${yukle.data.sinavaGirmeyenler.length} öğrencinin notu işlenmedi (${yukle.data.sinavaGirmeyenler.slice(0, 5).join(', ')}).`}
            {yukle.data.listedeOlmayanlar.length > 0 && ` Sınıf listesinde olmayan ${yukle.data.listedeOlmayanlar.length} numara atlandı.`}
          </Uyari>
        </div>
      )}
    </section>
  )
}
