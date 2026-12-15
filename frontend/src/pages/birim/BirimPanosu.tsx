import { useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { BookOpen, Send, CalendarRange, CheckCircle2, ClipboardCheck, Clock, Eye, FileSpreadsheet, GraduationCap, ListChecks, Loader2, Users } from 'lucide-react'
import Sayfa from '../../components/layout/Sayfa'
import RaporIndir from '../../components/RaporIndir'
import ProgramCiktilariPenceresi from '../../components/ProgramCiktilariPenceresi'
import BolumHocalariPenceresi from '../../components/BolumHocalariPenceresi'
import DekanlikSekmeleri from '../../components/DekanlikSekmeleri'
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
  bolumler: BirimBolumu[]
}

const turler: SinavTuru[] = ['Vize', 'Final', 'Butunleme']

const gorunumler = ['dersler', 'tamamlanan', 'devam', 'onay'] as const
type Gorunum = (typeof gorunumler)[number]

/**
 * Birim panosu: bölüm başkanı bölümünün derslerini ve sınav sonuçlarını görür. Dekanlıkta "Bölümleri İzleme"dir: fakültenin tamamı
 * veya seçilen bölüm, o bölümün başkanının gördüğü içerikle ve salt okunur açılır.
 * Tamamlanan sınavın hücresine tıklanınca o sınavın analizi açılır.
 */
export default function BirimPanosu() {
  const { kullanici } = useAuth()
  const [yil, setYil] = useState<string | null>(null)
  const [indirHata, setIndirHata] = useState<string | null>(null)
  const [arama, setArama] = useSearchParams()
  const veri = useQuery({
    queryKey: ['birim', yil],
    queryFn: async () => (await api.get<BirimOzeti>('/birim', { params: yil ? { akademikYil: yil } : {} })).data,
  })
  const o = veri.data
  const dekanlik = kullanici?.rol === 'Dekanlik'
  // Dekanlık tek bir bölümü seçebilir (?bolum=); sayılar ve tablo seçime göre hesaplanır
  const secili = dekanlik ? o?.bolumler.find((b) => String(b.id) === arama.get('bolum')) : undefined
  const bolumler = secili ? [secili] : o?.bolumler ?? []
  const dersler = bolumler.flatMap((b) => b.dersler)
  const sinavlar = dersler.flatMap((d) => d.sinavlar)
  const onayBekleyen = sinavlar.filter((s) => s.raporDurumu === 'Gonderildi').length + dersler.filter((d) => d.donemRaporDurumu === 'Gonderildi').length
  // Sol menüden seçilen görünüm (?gorunum=); seçim adres çubuğunda durur, geri tuşu önceki görünüme döner
  const gorunum: Gorunum = (gorunumler as readonly string[]).includes(arama.get('gorunum') ?? '') ? arama.get('gorunum') as Gorunum : 'dersler'
  const gorunumSec = (g: Gorunum) => {
    const yeni = new URLSearchParams(arama)
    if (g === 'dersler') yeni.delete('gorunum'); else yeni.set('gorunum', g)
    setArama(yeni)
  }
  const menu: { id: Gorunum; ad: string; sayi: number; Ikon: typeof BookOpen }[] = [
    { id: 'dersler', ad: 'Dersler', sayi: dersler.length, Ikon: BookOpen },
    { id: 'tamamlanan', ad: 'Tamamlanan sınavlar', sayi: sinavlar.filter((s) => s.durum === 'Tamamlandi').length, Ikon: CheckCircle2 },
    { id: 'devam', ad: 'Girişi devam eden', sayi: sinavlar.filter((s) => s.durum !== 'Tamamlandi').length, Ikon: Clock },
    { id: 'onay', ad: dekanlik ? 'Başkan onayı bekleyen' : 'Onay bekleyen raporlar', sayi: onayBekleyen, Ikon: Send },
  ]

  return (
    <Sayfa breadcrumb={[{ etiket: 'Sınav Değerlendirme Sistemi' }, { etiket: dekanlik ? 'Bölümleri İzleme' : 'Bölüm Panosu' }]}>
      <DekanlikSekmeleri />
      <div className="flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <h1 data-rehber="birim-baslik" className="text-2xl font-bold text-selcuk-lacivert">{secili ? `${secili.ad} Bölümü` : o?.kapsam ?? (dekanlik ? 'Bölümleri İzleme' : 'Bölüm Panosu')}</h1>
          <p className="mt-1 text-sm text-selcuk-metin-soluk">
            {dekanlik
              ? <><b className="mr-1.5 inline-flex items-center gap-1 rounded-full bg-slate-200 px-2 py-0.5 text-xs text-slate-700"><Eye className="h-3 w-3" /> Salt okunur</b>
                  Bölüm başkanının gördüğü ders, sonuç ve raporlar. Onay ve düzenleme bölüm başkanına, not girişi dersin öğretim elemanına aittir.</>
              : 'Bölümdeki tüm derslerin sınav sonuçları (salt okunur). Not girişi ve değişikliği dersin eğitmenine aittir.'}
          </p>
        </div>
        {o && (
          <div className="flex flex-wrap items-center gap-3">
          {!dekanlik && (
            <Link data-rehber="birim-bologna" to="/birim/bologna" className="btn-ikincil py-2">
              <BookOpen className="h-4 w-4" /> Bologna'dan Dersleri Getir
            </Link>
          )}
          <RaporIndir rehber="birim-pano-indir" yol={`/birim/pano/rapor?akademikYil=${encodeURIComponent(o.akademikYil)}${secili ? `&bolumId=${secili.id}` : ''}`} etiket="Ders Listesi"
            dosyaAdi="Ders_ve_Sinav_Durumu" onHata={setIndirHata} title="Ekrandaki ders, öğretim elemanı ve sınav sonuçları tablosu (PDF, Word, Excel)" />
          <Link data-rehber="birim-rapor" to={secili ? `/birim/rapor?bolum=${secili.id}` : '/birim/rapor'} className="btn-birincil py-2">
            <ClipboardCheck className="h-4 w-4" /> {dekanlik && !secili ? 'Fakülte Raporu' : 'Bölüm Raporu'} ve Tamamlanma Takibi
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

      {indirHata && <div className="mt-3"><Uyari tur="hata">{indirHata}</Uyari></div>}
      {veri.isLoading && <div className="flex justify-center p-10"><Loader2 className="h-6 w-6 animate-spin text-selcuk-mavi" /></div>}
      {veri.isError && <div className="mt-6"><Uyari tur="hata">{hataMesaji(veri.error)}</Uyari></div>}

      {o && (
        <>
          {dekanlik && o.bolumler.length > 0 && (
            <div data-rehber="birim-bolum-secimi" className="mt-5 flex flex-wrap gap-2" role="group" aria-label="Bölüm seçimi">
              {[{ id: 0, ad: 'Tüm bölümler' }, ...o.bolumler].map((b) => {
                const etkin = b.id === (secili?.id ?? 0)
                return (
                  <button key={b.id} aria-pressed={etkin} onClick={() => { const y = new URLSearchParams(arama); if (b.id) y.set('bolum', String(b.id)); else y.delete('bolum'); setArama(y, { replace: true }) }}
                    className={`rounded-full px-3.5 py-1.5 text-sm font-semibold ${etkin ? 'bg-selcuk-lacivert text-white' : 'border border-slate-300 bg-white hover:bg-slate-50'}`}>{b.ad}</button>
                )
              })}
            </div>
          )}
          <div className="mt-6 grid grid-cols-1 gap-6 xl:grid-cols-[250px_1fr]">
            <nav data-rehber="birim-ozet" aria-label="Pano menüsü" className="kart h-fit min-w-0 p-3">
              <ul className="flex flex-wrap gap-1 xl:flex-col xl:flex-nowrap">
                {menu.map(({ id, ad, sayi, Ikon }) => (
                  <li key={id} className="shrink-0">
                    <button aria-pressed={gorunum === id} onClick={() => gorunumSec(id)}
                      className={`flex w-full items-center gap-3 rounded-lg px-3 py-2.5 text-left text-sm font-semibold transition-colors ${
                        gorunum === id ? 'bg-selcuk-altin text-selcuk-lacivert' : 'text-selcuk-metin hover:bg-selcuk-zemin'}`}>
                      <Ikon className="h-4 w-4" />
                      <span className="whitespace-nowrap">{ad}</span>
                      <span className={`ml-auto rounded-full px-2 py-0.5 text-xs font-bold ${
                        id === 'onay' && sayi > 0 ? 'bg-red-600 text-white' : gorunum === id ? 'bg-white/70' : 'bg-slate-100 text-selcuk-metin'}`}>{sayi}</span>
                    </button>
                  </li>
                ))}
              </ul>
            </nav>

            <div className="min-w-0 space-y-5">
              {gorunum === 'dersler' && bolumler.map((b) => <BolumKarti key={b.id} bolum={b} akademikYil={o.akademikYil} duzenleyebilir={!dekanlik} />)}
              {gorunum === 'tamamlanan' && <SinavListesi bolumler={bolumler} tamamlanan dekanlik={dekanlik} />}
              {gorunum === 'devam' && <SinavListesi bolumler={bolumler} tamamlanan={false} dekanlik={dekanlik} />}
              {gorunum === 'onay' && <OnayBekleyenler bolumler={bolumler} dekanlik={dekanlik} />}
            </div>
          </div>
        </>
      )}
    </Sayfa>
  )
}

/**
 * Öğretim elemanlarının bölüm başkanlığına gönderdiği ve onay bekleyen bütün raporlar tek listede. Her satır raporun sayfasını açar;
 * onay ve revizyon isteme düğmeleri o sayfanın üstündeki "Bölüm Başkanlığına Gönderim" kartındadır.
 */
function OnayBekleyenler({ bolumler, dekanlik }: { bolumler: BirimBolumu[]; dekanlik: boolean }) {
  const satirlar = bolumler.flatMap((b) => b.dersler.flatMap((d) => [
    ...d.sinavlar.filter((s) => s.raporDurumu === 'Gonderildi').map((s) => ({
      anahtar: `s${s.id}`, bolum: b.ad, ders: d, rapor: `${sinavTuruAdi[s.tur]} sınav analizi`,
      yol: `/dersler/${d.id}/sinav/${sinavTuruYolu(s.tur)}/analiz`,
    })),
    ...(d.donemRaporDurumu === 'Gonderildi' ? [{ anahtar: `d${d.id}`, bolum: b.ad, ders: d, rapor: 'Dönem değerlendirme raporu', yol: `/dersler/${d.id}/donem` }] : []),
  ]))
  return (
    <section data-rehber="birim-onay-bekleyenler" className="kart overflow-hidden">
      <h2 className="flex items-center gap-2 border-b border-slate-100 bg-selcuk-zemin/60 px-5 py-3 font-bold text-selcuk-lacivert">
        <Send className="h-5 w-5" /> {dekanlik ? 'Bölüm başkanı onayı bekleyen raporlar' : 'Onayınızı bekleyen raporlar'}
        <span className="rounded-full bg-blue-100 px-2 py-0.5 text-xs text-blue-800">{satirlar.length}</span>
      </h2>
      {satirlar.length === 0 ? (
        <p className="px-5 py-4 text-sm text-selcuk-metin-soluk">
          Bu akademik yılda onay bekleyen rapor yok. Öğretim elemanı bir sınavın analizini veya dersin dönem raporunu gönderdiğinde burada listelenir.
        </p>
      ) : (
        <>
          <p className="px-5 pt-3 text-xs text-selcuk-metin-soluk">
            {dekanlik
              ? 'Öğretim elemanlarının gönderdiği, bölüm başkanının henüz onaylamadığı raporlar.'
              : 'Satıra basınca rapor açılır. Açılan sayfanın üstündeki "Bölüm Başkanlığına Gönderim" kartından "Onayla" veya gerekçe yazarak "Revizyon İste" seçilir.'}
          </p>
          <ul className="divide-y divide-slate-100">
            {satirlar.map((r) => (
              <li key={r.anahtar}>
                <Link to={r.yol} className="flex flex-wrap items-center gap-x-4 gap-y-1 px-5 py-3 hover:bg-slate-50">
                  <span className="min-w-[14rem] font-semibold text-selcuk-lacivert">{r.ders.ad} <span className="font-mono text-xs font-normal text-selcuk-metin-soluk">{r.ders.kod}</span></span>
                  <span className="text-sm">{r.rapor}</span>
                  <span className="text-xs text-selcuk-metin-soluk">{r.ders.egitmenler.join(', ') || 'Öğretim elemanı atanmadı'}{dekanlik && bolumler.length > 1 ? ` · ${r.bolum}` : ''}</span>
                  <span className="ml-auto text-xs font-semibold text-selcuk-mavi">{dekanlik ? 'Görüntüle →' : 'İncele ve onayla →'}</span>
                </Link>
              </li>
            ))}
          </ul>
        </>
      )}
    </section>
  )
}

/** Tamamlanan veya girişi süren sınavlar, ders ve sınav türüyle tek listede. Sonucu açık olan sınav analizine bağlanır. */
function SinavListesi({ bolumler, tamamlanan, dekanlik }: { bolumler: BirimBolumu[]; tamamlanan: boolean; dekanlik: boolean }) {
  const satirlar = bolumler.flatMap((b) => b.dersler.flatMap((d) => d.sinavlar
    .filter((s) => (s.durum === 'Tamamlandi') === tamamlanan)
    .sort((x, y) => turler.indexOf(x.tur) - turler.indexOf(y.tur))
    .map((s) => ({ bolum: b.ad, ders: d, sinav: s }))))
  return (
    <section className="kart overflow-hidden">
      <h2 className="flex items-center gap-2 border-b border-slate-100 bg-selcuk-zemin/60 px-5 py-3 font-bold text-selcuk-lacivert">
        {tamamlanan ? <CheckCircle2 className="h-5 w-5" /> : <Clock className="h-5 w-5" />}
        {tamamlanan ? 'Tamamlanan sınavlar' : 'Girişi devam eden sınavlar'}
        <span className="rounded-full bg-slate-100 px-2 py-0.5 text-xs text-selcuk-metin">{satirlar.length}</span>
      </h2>
      <p className="px-5 pt-3 text-xs text-selcuk-metin-soluk">
        {tamamlanan
          ? 'Öğretim elemanının girişini bitirdiği sınavlar. Sonuçlar, rapor bölüm başkanlığına gönderildikten sonra görünür; satıra basınca analiz açılır.'
          : 'Öğretim elemanının sisteme girmeye başladığı ama henüz tamamlamadığı sınavlar. Sonuçlar giriş tamamlanıp rapor gönderilince görünür.'}
      </p>
      {satirlar.length === 0 ? (
        <p className="px-5 py-4 text-sm text-selcuk-metin-soluk">{tamamlanan ? 'Bu akademik yılda tamamlanan sınav yok.' : 'Şu anda girişi devam eden sınav yok.'}</p>
      ) : (
        <div className="overflow-x-auto">
          <table className="mt-2 w-full min-w-[760px] text-sm">
            <thead className="text-left text-xs font-semibold text-selcuk-metin-soluk">
              <tr className="border-b border-slate-100">
                <th className="px-5 py-2.5">Ders</th>
                <th className="px-3 py-2.5">Sınav</th>
                <th className="px-3 py-2.5">Öğretim elemanı</th>
                {tamamlanan && <><th className="px-3 py-2.5">Ortalama</th><th className="px-3 py-2.5">Başarı</th><th className="px-3 py-2.5">Rapor</th></>}
              </tr>
            </thead>
            <tbody>
              {satirlar.map(({ bolum, ders, sinav }) => {
                const yol = `/dersler/${ders.id}/sinav/${sinavTuruYolu(sinav.tur)}/analiz`
                return (
                  <tr key={sinav.id} className="border-b border-slate-100 last:border-0 hover:bg-slate-50">
                    <td className="px-5 py-3">
                      <Link to={`/dersler/${ders.id}`} className="font-semibold text-selcuk-lacivert hover:underline">{ders.ad}</Link>
                      <div className="text-xs text-selcuk-metin-soluk"><span className="font-mono">{ders.kod}</span>{dekanlik && bolumler.length > 1 ? ` · ${bolum}` : ''}</div>
                    </td>
                    <td className="whitespace-nowrap px-3 py-3">
                      {tamamlanan && sinav.raporAcik
                        ? <Link to={yol} className="font-semibold text-selcuk-mavi hover:underline">{sinavTuruAdi[sinav.tur]} →</Link>
                        : sinavTuruAdi[sinav.tur]}
                    </td>
                    <td className="px-3 py-3 text-xs">{ders.egitmenler.join(', ') || <span className="font-semibold text-red-600">Atanmadı</span>}</td>
                    {tamamlanan && (
                      <>
                        <td className="px-3 py-3">{sinav.raporAcik && sinav.ortalama !== null ? puanYaz(sinav.ortalama) : '—'}</td>
                        <td className="px-3 py-3">{sinav.raporAcik && sinav.basariOrani !== null ? yuzdeYaz(sinav.basariOrani) : '—'}</td>
                        <td className="px-3 py-3"><span className={`rounded-full px-2 py-0.5 text-[11px] font-semibold ${raporDurumuGorunumu[sinav.raporDurumu].renk}`}>{raporDurumuGorunumu[sinav.raporDurumu].kisa}</span></td>
                      </>
                    )}
                  </tr>
                )
              })}
            </tbody>
          </table>
        </div>
      )}
    </section>
  )
}

const hapDugme =
  'inline-flex items-center gap-1 rounded-full border border-selcuk-mavi/40 bg-white px-2.5 py-0.5 text-xs font-semibold text-selcuk-mavi hover:bg-selcuk-mavi/5'

function BolumKarti({ bolum, akademikYil, duzenleyebilir }: { bolum: BirimBolumu; akademikYil: string; duzenleyebilir: boolean }) {
  const [program, setProgram] = useState(false)
  const [hocalar, setHocalar] = useState(false)
  const [ekipDersi, setEkipDersi] = useState<number | null>(null)
  return (
    <section data-rehber="birim-bolum-tablosu" className="kart overflow-hidden">
      <div className="flex flex-wrap items-center gap-x-3 gap-y-1 border-b border-slate-100 bg-selcuk-zemin/60 px-5 py-3">
        <GraduationCap className="h-5 w-5 text-selcuk-lacivert" />
        <h2 className="font-bold text-selcuk-lacivert">{bolum.ad}</h2>
        <button data-rehber="birim-program-ciktilari" className={hapDugme} onClick={() => setProgram(true)}>
          <ListChecks className="h-3.5 w-3.5" /> Program Çıktıları
        </button>
        <button data-rehber="birim-hocalar" className={hapDugme} onClick={() => setHocalar(true)}>
          <Users className="h-3.5 w-3.5" /> Öğretim Elemanları
        </button>
        <span className="ml-auto text-xs text-selcuk-metin-soluk">
          Bölüm başkanı: {bolum.baskan ?? <i>atanmamış</i>} · {bolum.dersler.length} ders
        </span>
      </div>
      {program && <ProgramCiktilariPenceresi bolumId={bolum.id} bolumAdi={bolum.ad} saltOkunur={!duzenleyebilir} kapat={() => setProgram(false)} />}
      {hocalar && <BolumHocalariPenceresi bolumId={bolum.id} bolumAdi={bolum.ad} akademikYil={akademikYil} kapat={() => setHocalar(false)} />}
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
                      <Users className="h-3 w-3" /> {duzenleyebilir ? 'Ekibi düzenle' : 'Ekibi gör'}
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
