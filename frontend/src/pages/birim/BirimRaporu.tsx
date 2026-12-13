import { useMemo, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { AlertTriangle, BookOpen, CalendarRange, CheckCircle2, ClipboardCheck, Loader2, Target, TrendingUp, Users } from 'lucide-react'
import Sayfa from '../../components/layout/Sayfa'
import DekanlikSekmeleri from '../../components/DekanlikSekmeleri'
import RaporIndir, { BolumBasligi } from '../../components/RaporIndir'
import { Uyari } from '../../components/form'
import { OranCubugu } from '../../components/grafikler'
import { api, hataMesaji } from '../../lib/api'
import { donemAdi, ogretimTuruKisa } from '../../lib/bicim'
import { puanYaz, yuzdeYaz } from '../../lib/sinav'

interface TamamlanmaKalemi { ad: string; tamam: boolean; ayrinti: string | null }

interface DersTamamlanma {
  dersId: number
  kod: string
  ad: string
  donem: string
  sinif: number
  ogretimTuru: string
  bolumId: number
  bolum: string
  egitmenler: string[]
  kalemler: TamamlanmaKalemi[]
  tamamlanmaYuzdesi: number
  tamamlandi: boolean
  ogrenciSayisi: number | null
  ortalama: number | null
  basariOrani: number | null
  olculenCikti: number
  hedefAltiCikti: number
}

interface BolumRaporOzeti {
  bolumId: number
  bolum: string
  baskan: string | null
  dersSayisi: number
  tamamlananDers: number
  tamamlanmaYuzdesi: number
  ogrenciSayisi: number
  ortalama: number | null
  basariOrani: number | null
  olculenCikti: number
  hedefAltiCikti: number
}

interface BirimProgramCiktisi {
  bolumId: number
  bolum: string
  siraNo: number
  aciklama: string
  dersSayisi: number
  ortalama: number | null
  esik: number
  hedefAltinda: boolean
  dersler: string[]
}

interface BirimRaporuYaniti {
  kapsam: string
  rol: 'BolumBaskani' | 'Dekanlik'
  fakulte: string
  bolumId: number | null
  akademikYil: string
  donem: string | null
  yillar: string[]
  tumBolumler: { id: number; ad: string }[]
  genel: BolumRaporOzeti
  bolumler: BolumRaporOzeti[]
  dersler: DersTamamlanma[]
  programCiktilari: BirimProgramCiktisi[]
}

const sayi = (v: number | null) => (v === null ? '—' : puanYaz(v))
const yuzde = (v: number | null) => (v === null ? '—' : yuzdeYaz(v))

/**
 * Bölüm / fakülte raporu: değerlendirmelerin tamamlanma takibi, ders sonuçları ve program çıktıları. Bölüm başkanı kendi
 * bölümünü, dekanlık fakültenin tamamını veya seçtiği bölümü görür. PDF, Word ve Excel olarak indirilir.
 */
export default function BirimRaporu() {
  const [yil, setYil] = useState<string | null>(null)
  const [donem, setDonem] = useState('')
  const [arama] = useSearchParams()
  const [bolumId, setBolumId] = useState(arama.get('bolum') ?? '')
  const [sadeceEksik, setSadeceEksik] = useState(false)
  const [indirHata, setIndirHata] = useState<string | null>(null)

  const parametreler = useMemo(() => {
    const p = new URLSearchParams()
    if (yil) p.set('akademikYil', yil)
    if (donem) p.set('donem', donem)
    if (bolumId) p.set('bolumId', bolumId)
    return p.toString()
  }, [yil, donem, bolumId])

  const veri = useQuery({
    queryKey: ['birim-raporu', parametreler],
    queryFn: async () => (await api.get<BirimRaporuYaniti>(`/birim/rapor${parametreler ? `?${parametreler}` : ''}`)).data,
  })
  const r = veri.data
  const dekanlik = r?.rol === 'Dekanlik'
  const fakulteGorunumu = dekanlik && !r?.bolumId
  const g = r?.genel
  const raporYolu = `/birim/rapor/indir${parametreler ? `?${parametreler}` : ''}`
  const kisimYolu = (kisim: string) => `${raporYolu}${parametreler ? '&' : '?'}kisim=${kisim}`
  const dersler = (r?.dersler ?? []).filter((d) => !sadeceEksik || !d.tamamlandi)

  return (
    <Sayfa breadcrumb={[{ etiket: 'Sınav Değerlendirme Sistemi' }, { etiket: dekanlik ? 'Bölümleri İzleme' : 'Bölüm Panosu', yol: dekanlik && bolumId ? `/birim?bolum=${bolumId}` : '/birim' }, { etiket: 'Rapor' }]}>
      <DekanlikSekmeleri />
      <div className="flex flex-col gap-4 lg:flex-row lg:items-end lg:justify-between">
        <div>
          <h1 className="text-2xl font-bold text-selcuk-lacivert">{fakulteGorunumu ? 'Fakülte Raporu' : 'Bölüm Raporu'}</h1>
          <p className="mt-1 text-sm text-selcuk-metin-soluk">
            {r?.kapsam ?? '…'} — değerlendirmelerin tamamlanma takibi, ders sonuçları ve program çıktıları. Öğrenci kimliği içermez.
          </p>
        </div>
        {r && (
          <div data-rehber="rapor-filtreler" className="flex flex-wrap items-end gap-2">
            <label className="text-xs font-semibold text-selcuk-metin-soluk">
              <span className="mb-1 flex items-center gap-1"><CalendarRange className="h-3.5 w-3.5" /> Akademik Yıl</span>
              <select className="block rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-semibold text-selcuk-metin focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20" value={r.akademikYil} onChange={(e) => setYil(e.target.value)}>
                {r.yillar.map((y) => <option key={y}>{y}</option>)}
              </select>
            </label>
            <label className="text-xs font-semibold text-selcuk-metin-soluk">
              <span className="mb-1 block">Dönem</span>
              <select className="block rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-semibold text-selcuk-metin focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20" value={donem} onChange={(e) => setDonem(e.target.value)}>
                <option value="">Güz ve Bahar</option>
                <option value="Guz">Güz</option>
                <option value="Bahar">Bahar</option>
              </select>
            </label>
            {dekanlik && (
              <label className="text-xs font-semibold text-selcuk-metin-soluk">
                <span className="mb-1 block">Bölüm</span>
                <select className="block rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-semibold text-selcuk-metin focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20" value={bolumId} onChange={(e) => setBolumId(e.target.value)}>
                  <option value="">Tüm bölümler</option>
                  {r.tumBolumler.map((b) => <option key={b.id} value={b.id}>{b.ad}</option>)}
                </select>
              </label>
            )}
            <RaporIndir rehber="rapor-indir" yol={raporYolu} etiket="Rapor İndir" birincil
              dosyaAdi={fakulteGorunumu ? 'Fakulte_Raporu' : 'Bolum_Raporu'} belgeAdi={fakulteGorunumu ? 'Fakülte Raporu' : 'Bölüm Raporu'} onHata={setIndirHata} title="Ekrandaki rapor (PDF, Word, Excel)" />
          </div>
        )}
      </div>
      {indirHata && <div className="mt-3"><Uyari tur="hata">{indirHata}</Uyari></div>}
      {veri.isLoading && <div className="flex justify-center p-10"><Loader2 className="h-6 w-6 animate-spin text-selcuk-mavi" /></div>}
      {veri.isError && <div className="mt-6"><Uyari tur="hata">{hataMesaji(veri.error)}</Uyari></div>}

      {r && g && (
        <>
          <div data-rehber="rapor-ozet" className="mt-6 grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <Kart etiket="Değerlendirmesi tamamlanan" deger={`${g.tamamlananDers} / ${g.dersSayisi} ders`} alt={`Tüm adımlarda %${g.tamamlanmaYuzdesi} tamamlanma`} Ikon={ClipboardCheck} />
            <Kart etiket="Öğrenci (dönem sonucu olan)" deger={String(g.ogrenciSayisi)} Ikon={Users} />
            <Kart etiket="Ağırlıklı ortalama / başarı" deger={`${sayi(g.ortalama)} / ${yuzde(g.basariOrani)}`} alt="Öğrenci sayısıyla ağırlıklı" Ikon={TrendingUp} />
            <Kart etiket="Hedefin altındaki ÖÇ" deger={`${g.hedefAltiCikti} / ${g.olculenCikti}`} alt="Ölçülen öğrenme çıktıları" Ikon={Target} />
          </div>

          {fakulteGorunumu && (
            <section data-rehber="rapor-bolumler" className="kart mt-6 overflow-x-auto">
              <BolumBasligi className="border-b border-slate-100 px-5 py-3" rapor={raporYolu} kisim="bolumlere-gore" ad={<h2 className="font-bold text-selcuk-lacivert">Bölümlere Göre</h2>} />
              <table className="w-full min-w-[760px] text-sm">
                <thead className="text-left text-xs font-semibold text-selcuk-metin-soluk">
                  <tr className="border-b border-slate-100">
                    <th className="px-5 py-2">Bölüm</th><th className="px-3 py-2">Ders</th><th className="w-48 px-3 py-2">Tamamlanma</th>
                    <th className="px-3 py-2">Öğrenci</th><th className="px-3 py-2">Ortalama</th><th className="px-3 py-2">Başarı</th><th className="px-3 py-2">Hedef altı ÖÇ</th>
                  </tr>
                </thead>
                <tbody>
                  {r.bolumler.map((b) => (
                    <tr key={b.bolumId} className="border-b border-slate-100 last:border-0">
                      <td className="px-5 py-2.5">
                        <button className="font-semibold text-selcuk-lacivert hover:underline" onClick={() => setBolumId(String(b.bolumId))}>{b.bolum}</button>
                        <div className="text-xs text-selcuk-metin-soluk">Bölüm başkanı: {b.baskan ?? 'atanmamış'}</div>
                      </td>
                      <td className="px-3 py-2.5">{b.tamamlananDers} / {b.dersSayisi}</td>
                      <td className="px-3 py-2.5"><OranCubugu yuzde={b.tamamlanmaYuzdesi} /></td>
                      <td className="px-3 py-2.5">{b.ogrenciSayisi}</td>
                      <td className="px-3 py-2.5">{sayi(b.ortalama)}</td>
                      <td className="px-3 py-2.5">{yuzde(b.basariOrani)}</td>
                      <td className="px-3 py-2.5">{b.hedefAltiCikti} / {b.olculenCikti}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </section>
          )}

          <section data-rehber="rapor-takip" className="kart mt-6 overflow-x-auto">
            <div className="flex flex-wrap items-center justify-between gap-2 border-b border-slate-100 px-5 py-3">
              <h2 className="font-bold text-selcuk-lacivert">Değerlendirmelerin Tamamlanma Takibi</h2>
              <span className="ml-auto flex items-center gap-4">
                <RaporIndir baglanti yol={kisimYolu('degerlendirmelerin-tamamlanma-takibi')} etiket="Takibi indir" dosyaAdi="Tamamlanma_Takibi" belgeAdi="Değerlendirmelerin Tamamlanma Takibi" onHata={setIndirHata} />
                <RaporIndir baglanti yol={kisimYolu('ders-sonuclari')} etiket="Sonuçları indir" dosyaAdi="Ders_Sonuclari" belgeAdi="Ders Sonuçları" onHata={setIndirHata} />
              </span>
              <label data-rehber="rapor-eksikler" className="flex items-center gap-2 text-xs font-semibold text-selcuk-metin-soluk">
                <input type="checkbox" checked={sadeceEksik} onChange={(e) => setSadeceEksik(e.target.checked)} /> Yalnızca eksik olanlar
              </label>
            </div>
            {dersler.length === 0 ? (
              <p className="px-5 py-4 text-sm text-selcuk-metin-soluk">{sadeceEksik && r.dersler.length > 0 ? 'Eksik değerlendirme yok.' : 'Bu dönemde ders yok.'}</p>
            ) : (
              <table className="w-full min-w-[900px] text-sm">
                <thead className="text-left text-xs font-semibold text-selcuk-metin-soluk">
                  <tr className="border-b border-slate-100">
                    <th className="px-5 py-2">Ders</th><th className="px-3 py-2">Öğretim elemanı</th><th className="w-40 px-3 py-2">Tamamlanma</th>
                    <th className="px-3 py-2">Adımlar</th><th className="w-44 whitespace-nowrap px-3 py-2">Ortalama / Başarı</th>
                  </tr>
                </thead>
                <tbody>
                  {dersler.map((d) => (
                    <tr key={d.dersId} className="border-b border-slate-100 align-top last:border-0">
                      <td className="px-5 py-3">
                        <Link to={`/dersler/${d.dersId}`} className="font-semibold text-selcuk-lacivert hover:underline">{d.ad}</Link>
                        <div className="text-xs text-selcuk-metin-soluk">
                          <span className="font-mono">{d.kod}</span> · {donemAdi(d.donem)} · {d.sinif}. sınıf · {ogretimTuruKisa(d.ogretimTuru)}
                          {fakulteGorunumu && <> · {d.bolum}</>}
                        </div>
                      </td>
                      <td className="px-3 py-3 text-xs">{d.egitmenler.join(', ') || <span className="font-semibold text-red-600">Atanmadı</span>}</td>
                      <td className="px-3 py-3">
                        {d.tamamlandi
                          ? <span className="inline-flex items-center gap-1 rounded-full bg-emerald-100 px-2 py-0.5 text-xs font-semibold text-emerald-800"><CheckCircle2 className="h-3.5 w-3.5" /> Tamamlandı</span>
                          : <OranCubugu yuzde={d.tamamlanmaYuzdesi} />}
                      </td>
                      <td className="px-3 py-3">
                        <div className="flex flex-wrap gap-1">
                          {d.kalemler.map((k) => (
                            <span key={k.ad} title={k.ayrinti ?? undefined}
                              className={`rounded-full px-2 py-0.5 text-[11px] font-semibold ${k.tamam ? 'bg-emerald-50 text-emerald-700' : 'bg-amber-100 text-amber-800'}`}>
                              {k.tamam ? '✓' : '!'} {k.ad}{!k.tamam && k.ayrinti ? ` (${k.ayrinti})` : ''}
                            </span>
                          ))}
                        </div>
                      </td>
                      <td className="px-3 py-3 text-xs">
                        {d.ogrenciSayisi === null ? <span className="text-slate-400">—</span> : (
                          <Link to={`/dersler/${d.dersId}/donem`} className="hover:underline">
                            <div className="whitespace-nowrap"><b>{sayi(d.ortalama)}</b> / {yuzde(d.basariOrani)}</div>
                            <div className="whitespace-nowrap text-selcuk-metin-soluk">{d.ogrenciSayisi} öğrenci</div>
                            <div className="whitespace-nowrap text-selcuk-metin-soluk">ÖÇ hedef altı {d.hedefAltiCikti}/{d.olculenCikti}</div>
                          </Link>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </section>

          <section data-rehber="rapor-program-ciktilari" className="kart mt-6 overflow-x-auto">
            <BolumBasligi className="border-b border-slate-100 px-5 py-3" rapor={raporYolu} kisim="program-ciktilari" ad={<h2 className="font-bold text-selcuk-lacivert">Program Çıktıları</h2>} />
            {r.programCiktilari.length === 0 ? (
              <p className="px-5 py-4 text-sm text-selcuk-metin-soluk">Dönem değerlendirmesi açık derslerde program çıktısı katkısı yok.</p>
            ) : (
              <table className="w-full min-w-[760px] text-sm">
                <thead className="text-left text-xs font-semibold text-selcuk-metin-soluk">
                  <tr className="border-b border-slate-100">
                    {fakulteGorunumu && <th className="px-5 py-2">Bölüm</th>}
                    <th className="px-5 py-2">PÇ</th><th className="px-3 py-2">Açıklama</th><th className="px-3 py-2">Katkı veren ders</th>
                    <th className="w-48 px-3 py-2">Ortalama başarı</th>
                  </tr>
                </thead>
                <tbody>
                  {r.programCiktilari.map((p) => (
                    <tr key={`${p.bolumId}-${p.siraNo}`} className="border-b border-slate-100 align-top last:border-0">
                      {fakulteGorunumu && <td className="px-5 py-2.5 text-xs">{p.bolum}</td>}
                      <td className="px-5 py-2.5 font-semibold">PÇ{p.siraNo}</td>
                      <td className="px-3 py-2.5 text-xs">{p.aciklama}</td>
                      <td className="px-3 py-2.5 text-xs" title={p.dersler.join('\n')}>{p.dersSayisi}</td>
                      <td className="px-3 py-2.5">
                        {p.ortalama === null ? <span className="text-xs text-slate-400">Ölçülmedi</span> : (
                          <div>
                            <OranCubugu yuzde={p.ortalama} />
                            {p.hedefAltinda && <div className="mt-0.5 flex items-center gap-1 text-[11px] font-semibold text-red-600"><AlertTriangle className="h-3 w-3" /> Eşik %{puanYaz(p.esik)} altında</div>}
                          </div>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </section>
        </>
      )}
    </Sayfa>
  )
}

function Kart({ etiket, deger, alt, Ikon }: { etiket: string; deger: string; alt?: string; Ikon: typeof BookOpen }) {
  return (
    <div className="kart flex items-center justify-between p-4">
      <div>
        <div className="text-xs font-semibold text-selcuk-metin-soluk">{etiket}</div>
        <div className="mt-1 text-xl font-bold text-selcuk-lacivert">{deger}</div>
        {alt && <div className="text-[11px] text-selcuk-metin-soluk">{alt}</div>}
      </div>
      <span className="flex h-10 w-10 items-center justify-center rounded-lg bg-selcuk-mavi-acik text-selcuk-mavi"><Ikon className="h-5 w-5" /></span>
    </div>
  )
}
