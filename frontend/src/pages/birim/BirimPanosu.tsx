import { useState } from 'react'
import { Link } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { BookOpen, Building2, Send, CalendarRange, CheckCircle2, ClipboardCheck, Clock, FileSpreadsheet, GraduationCap, ListChecks, Loader2, Users } from 'lucide-react'
import Sayfa from '../../components/layout/Sayfa'
import ProgramCiktilariPenceresi from '../../components/ProgramCiktilariPenceresi'
import EkipPenceresi from '../../components/EkipPenceresi'
import { Uyari } from '../../components/form'
import { useAuth } from '../../auth/AuthContext'
import { api, hataMesaji } from '../../lib/api'
import { donemAdi, ogretimTuruKisa } from '../../lib/bicim'
import { raporDurumuGorunumu, sinavTuruAdi, sinavTuruYolu, type RaporDurumu, type SinavTuru } from '../../lib/dersler'
import { puanYaz, yuzdeYaz } from '../../lib/sinav'

interface BirimSinavi {
  id: number
  tur: SinavTuru
  format: string
  durum: 'Taslak' | 'Tamamlandi'
  giren: number | null
  toplam: number | null
  ortalama: number | null
  basariOrani: number | null
  raporDurumu: RaporDurumu
  /** Sonuçlar bu kullanıcıya açık mı (rapor gönderilmiş veya kendisi dersin ekibinde) */
  raporAcik: boolean
}

interface BirimDersi {
  id: number
  kod: string
  ad: string
  donem: string
  sinif: number
  ogretimTuru: string
  egitmenler: string[]
  sinavlar: BirimSinavi[]
  donemDegerlendirmeAcik: boolean
  donemRaporDurumu: RaporDurumu
  donemRaporuAcik: boolean
}

interface BirimBolumu {
  id: number
  ad: string
  fakulte: string
  baskan: string | null
  dersler: BirimDersi[]
}

interface BirimOzeti {
  kapsam: string
  rol: 'BolumBaskani' | 'Dekanlik'
  akademikYil: string
  yillar: string[]
  dersSayisi: number
  tamamlananSinav: number
  devamEdenSinav: number
  bolumler: BirimBolumu[]
  onayBekleyenRapor: number
}

const turler: SinavTuru[] = ['Vize', 'Final', 'Butunleme']

/**
 * Birim panosu: bölüm başkanı bölümünün, dekanlık fakültesinin derslerini ve sınav sonuçlarını salt okunur görür.
 * Tamamlanan sınavın hücresine tıklanınca o sınavın analizi açılır.
 */
export default function BirimPanosu() {
  const { kullanici } = useAuth()
  const [yil, setYil] = useState<string | null>(null)
  const veri = useQuery({
    queryKey: ['birim', yil],
    queryFn: async () => (await api.get<BirimOzeti>('/birim', { params: yil ? { akademikYil: yil } : {} })).data,
  })
  const o = veri.data
  const dekanlik = o?.rol === 'Dekanlik'

  return (
    <Sayfa breadcrumb={[{ etiket: 'Sınav Değerlendirme Sistemi' }, { etiket: dekanlik ? 'Fakülte Panosu' : 'Bölüm Panosu' }]}>
      <div className="flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <h1 data-rehber="birim-baslik" className="text-2xl font-bold text-selcuk-lacivert">{o?.kapsam ?? (kullanici?.rol === 'Dekanlik' ? 'Fakülte Panosu' : 'Bölüm Panosu')}</h1>
          <p className="mt-1 text-sm text-selcuk-metin-soluk">
            {dekanlik ? 'Fakültedeki tüm bölümlerin' : 'Bölümdeki tüm derslerin'} sınav sonuçları (salt okunur). Not girişi ve
            değişikliği dersin eğitmenine aittir.
          </p>
        </div>
        {o && (
          <div className="flex flex-wrap items-center gap-3">
          {!dekanlik && (
            <Link data-rehber="birim-bologna" to="/birim/bologna" className="btn-ikincil py-2">
              <BookOpen className="h-4 w-4" /> Bologna'dan Dersleri Getir
            </Link>
          )}
          <Link data-rehber="birim-rapor" to="/birim/rapor" className="btn-birincil py-2">
            <ClipboardCheck className="h-4 w-4" /> {dekanlik ? 'Fakülte Raporu' : 'Bölüm Raporu'} ve Tamamlanma Takibi
          </Link>
          <label data-rehber="birim-yil" className="flex items-center gap-2 text-sm font-semibold">
            <CalendarRange className="h-4 w-4 text-selcuk-mavi" />
            Akademik Yıl
            <select
              className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm font-semibold focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20"
              value={o.akademikYil}
              onChange={(e) => setYil(e.target.value)}
            >
              {o.yillar.map((y) => <option key={y}>{y}</option>)}
            </select>
          </label>
          </div>
        )}
      </div>

      {veri.isLoading && <div className="flex justify-center p-10"><Loader2 className="h-6 w-6 animate-spin text-selcuk-mavi" /></div>}
      {veri.isError && <div className="mt-6"><Uyari tur="hata">{hataMesaji(veri.error)}</Uyari></div>}

      {o && (
        <>
          <div data-rehber="birim-ozet" className="mt-6 grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            {dekanlik && <Ozet etiket="Bölüm" deger={o.bolumler.length} Ikon={Building2} />}
            <Ozet etiket="Ders" deger={o.dersSayisi} Ikon={BookOpen} />
            <Ozet etiket="Tamamlanan sınav" deger={o.tamamlananSinav} Ikon={CheckCircle2} />
            <Ozet etiket="Girişi devam eden" deger={o.devamEdenSinav} Ikon={Clock} />
            {!dekanlik && <Ozet etiket="Onay bekleyen rapor" deger={o.onayBekleyenRapor} Ikon={Send} />}
          </div>

          <div className="mt-6 space-y-5">
            {o.bolumler.map((b) => <BolumKarti key={b.id} bolum={b} programDuzenle={!dekanlik} />)}
          </div>
        </>
      )}
    </Sayfa>
  )
}

function Ozet({ etiket, deger, Ikon }: { etiket: string; deger: number; Ikon: typeof BookOpen }) {
  return (
    <div className="kart flex items-center justify-between p-4">
      <div>
        <div className="text-xs font-semibold text-selcuk-metin-soluk">{etiket}</div>
        <div className="mt-1 text-2xl font-bold text-selcuk-lacivert">{deger}</div>
      </div>
      <span className="flex h-10 w-10 items-center justify-center rounded-lg bg-selcuk-mavi-acik text-selcuk-mavi"><Ikon className="h-5 w-5" /></span>
    </div>
  )
}

function BolumKarti({ bolum, programDuzenle }: { bolum: BirimBolumu; programDuzenle: boolean }) {
  const [program, setProgram] = useState(false)
  const [ekipDersi, setEkipDersi] = useState<number | null>(null)
  return (
    <section data-rehber="birim-bolum-tablosu" className="kart overflow-hidden">
      <div className="flex flex-wrap items-center gap-x-3 gap-y-1 border-b border-slate-100 bg-selcuk-zemin/60 px-5 py-3">
        <GraduationCap className="h-5 w-5 text-selcuk-lacivert" />
        <h2 className="font-bold text-selcuk-lacivert">{bolum.ad}</h2>
        {programDuzenle && (
          <button data-rehber="birim-program-ciktilari" className="inline-flex items-center gap-1 rounded-full border border-selcuk-mavi/40 bg-white px-2.5 py-0.5 text-xs font-semibold text-selcuk-mavi hover:bg-selcuk-mavi/5"
            onClick={() => setProgram(true)}>
            <ListChecks className="h-3.5 w-3.5" /> Program Çıktıları
          </button>
        )}
        <span className="ml-auto text-xs text-selcuk-metin-soluk">
          Bölüm başkanı: {bolum.baskan ?? <i>atanmamış</i>} · {bolum.dersler.length} ders
        </span>
      </div>
      {program && <ProgramCiktilariPenceresi bolumId={bolum.id} bolumAdi={bolum.ad} kapat={() => setProgram(false)} />}
      {ekipDersi !== null && <EkipPenceresi dersId={ekipDersi} kapat={() => setEkipDersi(null)} />}
      {bolum.dersler.length === 0 ? (
        <p className="px-5 py-4 text-sm text-selcuk-metin-soluk">Bu akademik yılda ders yok.</p>
      ) : (
        <div className="overflow-x-auto">
          <table className="w-full min-w-[900px] text-sm">
            <thead className="text-left text-xs font-semibold text-selcuk-metin-soluk">
              <tr className="border-b border-slate-100">
                <th className="w-[26%] px-5 py-2.5">Ders</th>
                <th className="w-[22%] px-3 py-2.5">Eğitmen</th>
                {turler.map((t) => <th key={t} className="whitespace-nowrap px-3 py-2.5">{sinavTuruAdi[t]}</th>)}
                <th className="px-3 py-2.5">Dönem</th>
              </tr>
            </thead>
            <tbody>
              {bolum.dersler.map((d) => (
                <tr key={d.id} className="border-b border-slate-100 align-top last:border-0">
                  <td className="px-5 py-3">
                    <Link to={`/dersler/${d.id}`} className="font-semibold text-selcuk-lacivert hover:underline">{d.ad}</Link>
                    <div className="text-xs text-selcuk-metin-soluk">
                      <span className="font-mono">{d.kod}</span> · {donemAdi(d.donem)} · {d.sinif}. sınıf · {ogretimTuruKisa(d.ogretimTuru)}
                    </div>
                  </td>
                  <td className="px-3 py-3 text-xs">
                    {d.egitmenler.join(', ') || <span className="font-semibold text-red-600">Atanmadı</span>}
                    <button data-rehber="birim-ekip" className="mt-1 flex items-center gap-1 text-[11px] font-semibold text-selcuk-mavi hover:underline" onClick={() => setEkipDersi(d.id)}>
                      <Users className="h-3 w-3" /> {programDuzenle ? 'Ekibi düzenle' : 'Ekibi gör'}
                    </button>
                  </td>
                  {turler.map((t) => <td key={t} className="px-3 py-3"><SinavHucresi ders={d} sinav={d.sinavlar.find((s) => s.tur === t)} /></td>)}
                  <td className="px-3 py-3">
                    {d.donemDegerlendirmeAcik && d.donemRaporuAcik ? (
                      <Link data-rehber="birim-donem-raporu" to={`/dersler/${d.id}/donem`} className="inline-flex flex-col gap-1 text-xs font-semibold text-selcuk-mavi hover:underline">
                        <span className="inline-flex items-center gap-1"><FileSpreadsheet className="h-3.5 w-3.5" /> Rapor</span>
                        <span className={`w-fit rounded-full px-2 py-0.5 text-[10px] font-semibold no-underline ${raporDurumuGorunumu[d.donemRaporDurumu].renk}`}>{raporDurumuGorunumu[d.donemRaporDurumu].kisa}</span>
                      </Link>
                    ) : d.donemDegerlendirmeAcik ? (
                      <span className={`rounded-full px-2 py-0.5 text-[10px] font-semibold ${raporDurumuGorunumu[d.donemRaporDurumu].renk}`}>{raporDurumuGorunumu[d.donemRaporDurumu].kisa}</span>
                    ) : (
                      <span className="text-xs text-slate-400">—</span>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  )
}

function SinavHucresi({ ders, sinav }: { ders: BirimDersi; sinav?: BirimSinavi }) {
  if (!sinav) return <span className="text-xs text-slate-400">Girilmedi</span>
  if (sinav.durum !== 'Tamamlandi')
    return <span className="rounded-full bg-amber-100 px-2 py-0.5 text-[11px] font-semibold text-amber-800">Devam ediyor</span>
  // Rapor bölüm başkanlığına gönderilmeden sonuçlar görünmez; yalnızca durum gösterilir
  if (!sinav.raporAcik)
    return <span className={`rounded-full px-2 py-0.5 text-[11px] font-semibold ${raporDurumuGorunumu[sinav.raporDurumu].renk}`}>{raporDurumuGorunumu[sinav.raporDurumu].ad}</span>
  return (
    <Link data-rehber="birim-sinav-hucresi" to={`/dersler/${ders.id}/sinav/${sinavTuruYolu(sinav.tur)}/analiz`} className="group block rounded-lg px-1 -mx-1 hover:bg-selcuk-zemin">
      <div className="whitespace-nowrap text-xs text-selcuk-metin-soluk">Ort. <b className="text-selcuk-metin">{sinav.ortalama === null ? '—' : puanYaz(sinav.ortalama)}</b></div>
      <div className="whitespace-nowrap text-xs text-selcuk-metin-soluk">
        Başarı <b className="text-selcuk-metin">{sinav.basariOrani === null ? '—' : yuzdeYaz(sinav.basariOrani)}</b>
      </div>
      {sinav.giren !== null && <div className="whitespace-nowrap text-[11px] text-selcuk-metin-soluk">{sinav.giren}/{sinav.toplam} öğrenci</div>}
      <div className="text-[11px] font-semibold text-selcuk-mavi opacity-0 group-hover:opacity-100">Analizi aç →</div>
    </Link>
  )
}
