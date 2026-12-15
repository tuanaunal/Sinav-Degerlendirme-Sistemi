import { useEffect, useRef, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ArrowLeft, Download, FileUp, Loader2, Plus, Save, Trash2 } from 'lucide-react'
import RaporIndir from '../../components/RaporIndir'
import Sayfa from '../../components/layout/Sayfa'
import { Uyari } from '../../components/form'
import { api, dosyaIndir, hataMesaji } from '../../lib/api'
import { bolognaSorgusu, katkiDuzeyleri, type BolognaBilgisi, type BolognaCiktisi, type BolognaKaydi } from '../../lib/bologna'
import { dersKokYolu, dersSorgulari } from '../../lib/dersler'

const kutu =
  'w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20 disabled:bg-slate-50'

const sayiOku = (v: string) => (v === '' ? null : Number(v))

/** Kayıtlı bilgilerden düzenlenebilir taslak (değişiklik karşılaştırması da bununla yapılır). */
const kayittanTaslak = (b: BolognaBilgisi): BolognaKaydi => ({
  akts: b.akts, teorikSaat: b.teorikSaat, uygulamaSaat: b.uygulamaSaat, secmeli: b.secmeli, yariyil: b.yariyil, kredi: b.kredi,
  ogrenmeCiktilari: b.ogrenmeCiktilari.map((c) => ({ ...c, katkilar: { ...c.katkilar } })),
})

/**
 * Bologna ders bilgileri: AKTS, haftalık saatler, öğrenme çıktıları ve her çıktının bölüm program çıktılarına katkı
 * düzeyi (1-5). Elle veya Excel şablonuyla doldurulur; Excel önce önizlenir, Kaydet ile kaydedilir.
 */
export default function BolognaBilgileri() {
  const dersId = Number(useParams().dersId)
  const queryClient = useQueryClient()
  const ders = useQuery(dersSorgulari.detay(dersId))
  const veri = useQuery(bolognaSorgusu(dersId))
  const [taslak, setTaslak] = useState<BolognaKaydi | null>(null)
  const [excelUyarilari, setExcelUyarilari] = useState<string[] | null>(null)
  const [excelDegisiklikleri, setExcelDegisiklikleri] = useState<string[]>([])
  const [hata, setHata] = useState<string | null>(null)
  const dosyaInput = useRef<HTMLInputElement>(null)

  useEffect(() => {
    if (veri.data && taslak === null) setTaslak(kayittanTaslak(veri.data))
  }, [veri.data, taslak])

  const kaydet = useMutation({
    meta: { bildirim: 'Bologna bilgileri kaydedildi' },
    mutationFn: async () => (await api.put<BolognaBilgisi>(`/dersler/${dersId}/bologna`, taslak)).data,
    // Sunucunun döndürdüğü güncel bilgi doğrudan önbelleğe ve forma yazılır (eski önbellekle doldurulmasın)
    onSuccess: (guncel) => {
      setExcelUyarilari(null)
      queryClient.setQueryData(bolognaSorgusu(dersId).queryKey, guncel)
      setTaslak(kayittanTaslak(guncel))
    },
  })

  const excelYukle = useMutation({
    mutationFn: async (f: File) => {
      const form = new FormData()
      form.append('dosya', f)
      return (await api.post<{ kayit: BolognaKaydi; uyarilar: string[]; degisiklikler: string[] | null }>(`/dersler/${dersId}/bologna/excel`, form)).data
    },
    onSuccess: (o) => {
      kaydet.reset()
      setTaslak(o.kayit)
      setExcelUyarilari(o.uyarilar)
      setExcelDegisiklikleri(o.degisiklikler ?? [])
    },
  })

  const b = veri.data
  const duzenle = !!b?.duzenleyebilir
  const kokYol = dersKokYolu(ders.data)
  const breadcrumb = [
    { etiket: 'Sınav Değerlendirme Sistemi', yol: kokYol },
    { etiket: ders.data?.ad ?? 'Ders', yol: `/dersler/${dersId}` },
    { etiket: 'Bologna Bilgileri' },
  ]

  if (veri.isLoading || !taslak || !b) {
    return (
      <Sayfa breadcrumb={breadcrumb}>
        {veri.isError ? <Uyari tur="hata">{hataMesaji(veri.error)}</Uyari> :
          <div className="flex justify-center p-10"><Loader2 className="h-6 w-6 animate-spin text-selcuk-mavi" /></div>}
      </Sayfa>
    )
  }

  const degisti = JSON.stringify(taslak) !== JSON.stringify(kayittanTaslak(b))
  const guncelle = (d: Partial<BolognaKaydi>) => { kaydet.reset(); setTaslak((t) => ({ ...t!, ...d })) }
  const ciktiGuncelle = (i: number, d: Partial<BolognaCiktisi>) =>
    guncelle({ ogrenmeCiktilari: taslak.ogrenmeCiktilari.map((c, j) => (j === i ? { ...c, ...d } : c)) })
  const katkiAyarla = (i: number, pc: number, deger: number) => {
    const c = taslak.ogrenmeCiktilari[i]
    const katkilar = { ...c.katkilar }
    if (deger === 0) delete katkilar[pc]
    else katkilar[pc] = deger
    ciktiGuncelle(i, { katkilar })
  }
  const pcler = b.programCiktilari

  // Her program çıktısına derste verilen katkının özeti: katkı veren çıktı sayısı ve ortalama düzey
  const pcOzeti = pcler.map((p) => {
    const d = taslak.ogrenmeCiktilari.map((c) => c.katkilar[p.siraNo] ?? 0).filter((x) => x > 0)
    return d.length === 0 ? null : { ortalama: d.reduce((a, x) => a + x, 0) / d.length, sayi: d.length }
  })

  return (
    <Sayfa breadcrumb={breadcrumb}>
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h1 className="text-2xl font-bold text-selcuk-lacivert">Bologna Bilgileri</h1>
          <p className="mt-1 text-sm text-selcuk-metin-soluk">
            <span className="font-mono">{b.kod}</span> · {b.ad} · {b.bolum}
          </p>
        </div>
        <div className="flex flex-wrap gap-2">
          <RaporIndir rehber="bologna-form" yol={`/dersler/${dersId}/bologna/rapor`} etiket="Ders Bilgi Formu" dosyaAdi={`${b.kod}_Ders_Bilgi_Formu`} onHata={setHata}
            title="Ders bilgileri, öğrenme çıktıları ve katkı matrisi (PDF, Word, Excel)" />
          <button data-rehber="bologna-excel-indir" className="btn-ikincil" onClick={() => { setHata(null); dosyaIndir(`/dersler/${dersId}/bologna/excel`, `Bologna_${b.kod}.xlsx`).catch((e) => setHata(hataMesaji(e))) }}>
            <Download className="h-4 w-4" /> Excel Şablonu
          </button>
          {duzenle && (
            <>
              <input ref={dosyaInput} type="file" accept=".xlsx" hidden
                onChange={(e) => { if (e.target.files?.[0]) excelYukle.mutate(e.target.files[0]); e.target.value = '' }} />
              <button data-rehber="bologna-excel-yukle" className="btn-ikincil" disabled={excelYukle.isPending} onClick={() => dosyaInput.current?.click()}>
                {excelYukle.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <FileUp className="h-4 w-4" />} Excel'den Yükle
              </button>
              <button data-rehber="bologna-kaydet" className="btn-birincil" disabled={!degisti || kaydet.isPending} onClick={() => kaydet.mutate()}>
                {kaydet.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Save className="h-4 w-4" />} Kaydet
              </button>
            </>
          )}
        </div>
      </div>

      <div className="mt-4 space-y-3">
        {b?.kilit ? <Uyari tur="uyari">{b.kilit}</Uyari>
          : !duzenle && <Uyari tur="bilgi">Bologna bilgilerini salt okunur görüntülüyorsunuz; düzenleme dersin eğitmenlerine aittir.</Uyari>}
        {hata && <Uyari tur="hata">{hata}</Uyari>}
        {excelYukle.isError && <Uyari tur="hata">{hataMesaji(excelYukle.error)}</Uyari>}
        {kaydet.isError && <Uyari tur="hata">{hataMesaji(kaydet.error)}</Uyari>}
        {excelUyarilari && (
          <Uyari tur="uyari">
            <b>Excel'den okunan bilgiler aşağıya yerleştirildi, henüz kaydedilmedi.</b> Kontrol edip Kaydet'e basın.
            {excelUyarilari.length > 0 && <ul className="mt-1 list-disc pl-5">{excelUyarilari.map((u) => <li key={u}>{u}</li>)}</ul>}
          </Uyari>
        )}
        {excelUyarilari && (
          <div className="rounded-lg border border-slate-200 bg-white p-3 text-sm">
            <div className="font-semibold text-selcuk-lacivert">Kayıtlı bilgilere göre değişiklikler (eski → yeni)</div>
            {excelDegisiklikleri.length === 0
              ? <p className="mt-1 text-xs text-selcuk-metin-soluk">Dosyadaki bilgiler kayıtlı bilgilerle aynı.</p>
              : <ul className="mt-1 list-disc space-y-0.5 pl-5 text-xs">{excelDegisiklikleri.map((d) => <li key={d}>{d}</li>)}</ul>}
          </div>
        )}
        {pcler.length === 0 && (
          <Uyari tur="uyari">Bölümün program çıktıları henüz tanımlanmamış. Bölüm başkanı Bölüm Panosu'ndaki Program Çıktıları penceresinden tanımlar.</Uyari>
        )}
      </div>

      {/* Ders bilgileri */}
      <section data-rehber="bologna-ders-bilgileri" className="kart mt-5 p-5">
        <h2 className="font-bold">Ders Bilgileri</h2>
        <div className="mt-3 grid grid-cols-1 gap-3 sm:grid-cols-3 lg:grid-cols-6">
          <label className="text-xs font-semibold text-selcuk-metin-soluk">
            Yarıyıl
            <input type="number" min={1} max={12} className={`${kutu} mt-1`} disabled={!duzenle} value={taslak.yariyil ?? ''}
              onChange={(e) => guncelle({ yariyil: sayiOku(e.target.value) })} />
          </label>
          <label className="text-xs font-semibold text-selcuk-metin-soluk">
            Kredi (ulusal)
            <input type="number" min={0} max={30} step={0.5} className={`${kutu} mt-1`} disabled={!duzenle} value={taslak.kredi ?? ''}
              onChange={(e) => guncelle({ kredi: sayiOku(e.target.value) })} />
          </label>
          <label className="text-xs font-semibold text-selcuk-metin-soluk">
            AKTS
            <input type="number" min={0} max={60} step={0.5} className={`${kutu} mt-1`} disabled={!duzenle} value={taslak.akts ?? ''}
              onChange={(e) => guncelle({ akts: sayiOku(e.target.value) })} />
          </label>
          <label className="text-xs font-semibold text-selcuk-metin-soluk">
            Teorik (saat/hafta)
            <input type="number" min={0} max={40} className={`${kutu} mt-1`} disabled={!duzenle} value={taslak.teorikSaat ?? ''}
              onChange={(e) => guncelle({ teorikSaat: sayiOku(e.target.value) })} />
          </label>
          <label className="text-xs font-semibold text-selcuk-metin-soluk">
            Uygulama (saat/hafta)
            <input type="number" min={0} max={40} className={`${kutu} mt-1`} disabled={!duzenle} value={taslak.uygulamaSaat ?? ''}
              onChange={(e) => guncelle({ uygulamaSaat: sayiOku(e.target.value) })} />
          </label>
          <label className="text-xs font-semibold text-selcuk-metin-soluk">
            Türü
            <select className={`${kutu} mt-1`} disabled={!duzenle} value={taslak.secmeli ? 'Secmeli' : 'Zorunlu'}
              onChange={(e) => guncelle({ secmeli: e.target.value === 'Secmeli' })}>
              <option value="Zorunlu">Zorunlu</option>
              <option value="Secmeli">Seçmeli</option>
            </select>
          </label>
        </div>
      </section>

      {/* Katkı matrisi */}
      <section data-rehber="bologna-ciktilar" className="kart mt-5 overflow-hidden">
        <div className="flex flex-wrap items-center justify-between gap-3 p-5 pb-3">
          <div>
            <h2 className="font-bold">Öğrenme Çıktıları ve Program Çıktılarına Katkı</h2>
            <p className="mt-0.5 text-xs text-selcuk-metin-soluk">
              Her öğrenme çıktısının (ÖÇ) bölümün program çıktılarına (PÇ) katkı düzeyini seçin. Sütun başlığının üzerine gelince
              program çıktısının metni görünür.
            </p>
          </div>
          <div className="flex flex-wrap gap-1.5 text-[11px]">
            {katkiDuzeyleri.map((k) => (
              <span key={k.deger} className={`rounded px-1.5 py-0.5 font-semibold ring-1 ring-slate-200 ${k.renk}`}>{k.deger} {k.ad}</span>
            ))}
          </div>
        </div>
        <div className="overflow-x-auto">
          <table className="w-full min-w-[720px] text-sm">
            <thead className="border-y border-slate-200 bg-slate-50 text-xs font-semibold text-selcuk-metin-soluk">
              <tr>
                <th className="w-12 px-3 py-2 text-left">ÖÇ</th>
                <th className="min-w-[280px] px-3 py-2 text-left">Öğrenme Çıktısı</th>
                {pcler.map((p) => <th key={p.id} className="w-14 px-1 py-2 text-center" title={p.aciklama}>PÇ{p.siraNo}</th>)}
                {duzenle && <th className="w-10" />}
              </tr>
            </thead>
            <tbody>
              {taslak.ogrenmeCiktilari.map((c, i) => (
                <tr key={c.id ?? `yeni-${i}`} className="border-b border-slate-100 align-top">
                  <td className="px-3 py-2 font-semibold text-selcuk-lacivert">ÖÇ{i + 1}</td>
                  <td className="px-3 py-2">
                    {duzenle ? (
                      <textarea rows={2} className={`${kutu} resize-y`} value={c.aciklama} maxLength={500}
                        placeholder="ör. Temel veri yapılarını açıklar." onChange={(e) => ciktiGuncelle(i, { aciklama: e.target.value })} />
                    ) : <span>{c.aciklama}</span>}
                  </td>
                  {pcler.map((p) => {
                    const d = c.katkilar[p.siraNo] ?? 0
                    const stil = katkiDuzeyleri[d].renk
                    return (
                      <td key={p.id} className="px-1 py-2 text-center">
                        {duzenle ? (
                          <select aria-label={`ÖÇ${i + 1} – PÇ${p.siraNo} katkı düzeyi`} value={d}
                            onChange={(e) => katkiAyarla(i, p.siraNo, Number(e.target.value))}
                            className={`h-9 w-12 cursor-pointer appearance-none rounded-md border border-slate-200 text-center text-sm font-bold focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/30 ${stil}`}>
                            {katkiDuzeyleri.map((k) => <option key={k.deger} value={k.deger}>{k.deger === 0 ? '–' : k.deger}</option>)}
                          </select>
                        ) : (
                          <span className={`inline-flex h-8 w-10 items-center justify-center rounded-md text-sm font-bold ring-1 ring-slate-200 ${stil}`}>{d || '–'}</span>
                        )}
                      </td>
                    )
                  })}
                  {duzenle && (
                    <td className="px-1 py-2">
                      <button className="rounded-md p-1.5 text-red-600 hover:bg-red-50 disabled:cursor-not-allowed disabled:opacity-30"
                        disabled={!!c.sinavdaKullaniliyor || taslak.ogrenmeCiktilari.length === 1}
                        title={c.sinavdaKullaniliyor ? 'Bu çıktı sınav sorularıyla ilişkilendirilmiş; silinemez' : 'Çıktıyı sil'}
                        aria-label={`ÖÇ${i + 1} sil`}
                        onClick={() => guncelle({ ogrenmeCiktilari: taslak.ogrenmeCiktilari.filter((_, j) => j !== i) })}>
                        <Trash2 className="h-4 w-4" />
                      </button>
                    </td>
                  )}
                </tr>
              ))}
              {pcler.length > 0 && (
                <tr className="bg-slate-50 text-xs">
                  <td className="px-3 py-2" />
                  <td className="px-3 py-2 font-semibold text-selcuk-metin-soluk">Ortalama katkı (katkı veren çıktı sayısı)</td>
                  {pcOzeti.map((o, j) => (
                    <td key={pcler[j].id} className="px-1 py-2 text-center font-semibold">
                      {o ? <>{o.ortalama.toLocaleString('tr-TR', { maximumFractionDigits: 1 })}<div className="font-normal text-selcuk-metin-soluk">({o.sayi})</div></> : <span className="text-slate-300">–</span>}
                    </td>
                  ))}
                  {duzenle && <td />}
                </tr>
              )}
            </tbody>
          </table>
        </div>
        {duzenle && (
          <div className="p-4">
            <button data-rehber="bologna-oc-ekle" className="btn-ikincil px-3 py-1.5 text-sm" disabled={taslak.ogrenmeCiktilari.length >= 30}
              onClick={() => guncelle({ ogrenmeCiktilari: [...taslak.ogrenmeCiktilari, { id: null, aciklama: '', katkilar: {} }] })}>
              <Plus className="h-4 w-4" /> Öğrenme Çıktısı Ekle
            </button>
          </div>
        )}
      </section>

      {/* Program çıktıları */}
      {pcler.length > 0 && (
        <section data-rehber="bologna-program-ciktilari" className="kart mt-5 p-5">
          <h2 className="font-bold">{b.bolum} Program Çıktıları</h2>
          <ol className="mt-3 space-y-1.5 text-sm">
            {pcler.map((p) => (
              <li key={p.id} className="flex gap-2">
                <span className="w-12 shrink-0 font-semibold text-selcuk-lacivert">PÇ{p.siraNo}</span>
                <span>{p.aciklama}</span>
              </li>
            ))}
          </ol>
        </section>
      )}

      <div className="mt-6 flex justify-center">
        <Link to={`/dersler/${dersId}`} className="btn-ikincil"><ArrowLeft className="h-4 w-4" /> Derse Geri Dön</Link>
      </div>
    </Sayfa>
  )
}
