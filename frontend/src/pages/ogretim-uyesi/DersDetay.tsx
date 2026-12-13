import { useEffect, useRef, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import {
  BarChart3, ChartColumn, ChevronDown, ClipboardCheck, GraduationCap, Loader2,
  BookMarked, Database, History, Lock, PencilLine, Play, Plus, RotateCcw, UserPlus,
} from 'lucide-react'
import Sayfa from '../../components/layout/Sayfa'
import Modal from '../../components/Modal'
import DegerlendirmePlaniKarti from '../../components/DegerlendirmePlaniKarti'
import SinavFormatSecimi from '../../components/SinavFormatSecimi'
import SurekliIyilestirme from '../../components/SurekliIyilestirme'
import DonemKarsilastirmasi from '../../components/DonemKarsilastirmasi'
import { Uyari } from '../../components/form'
import { api, hataMesaji } from '../../lib/api'
import { anaSayfaYolu, useAuth } from '../../auth/AuthContext'
import { donemAdi, ogretimTuruKisa } from '../../lib/bicim'
import {
  dersKokYolu,
  dersSorgulari, raporBirimeAcik, raporDurumuGorunumu, sinavFormatiAdi, sinavTuruAdi, sinavTuruYolu,
  type DersDetayi, type SinavOzeti, type SinavTuru,
} from '../../lib/dersler'

const kartGorunumu: Record<SinavTuru, { Ikon: typeof ClipboardCheck; zemin: string; renk: string }> = {
  Vize: { Ikon: ClipboardCheck, zemin: 'bg-blue-50', renk: 'text-selcuk-mavi' },
  Final: { Ikon: GraduationCap, zemin: 'bg-emerald-50', renk: 'text-emerald-700' },
  Butunleme: { Ikon: RotateCcw, zemin: 'bg-orange-50', renk: 'text-orange-600' },
  Bilesen: { Ikon: ClipboardCheck, zemin: 'bg-amber-50', renk: 'text-amber-700' },
}

const EKIP_SINIRI = 4

/** Bir dersin içi: vize, final, bütünleme ve dönem değerlendirme kartları. */
export default function DersDetay() {
  const { dersId } = useParams()
  const id = Number(dersId)
  const ders = useQuery({ ...dersSorgulari.detay(id), enabled: Number.isFinite(id) })
  const [formatSecimi, setFormatSecimi] = useState<SinavTuru | null>(null)
  const [yardimciPenceresi, setYardimciPenceresi] = useState(false)
  const [ekipAcik, setEkipAcik] = useState(false)
  const { kullanici } = useAuth()

  const breadcrumb = [
    { etiket: 'Sınav Değerlendirme Sistemi', yol: dersKokYolu(ders.data) },
    { etiket: ders.data?.ad ?? 'Ders' },
  ]

  if (ders.isLoading) {
    return (
      <Sayfa breadcrumb={breadcrumb}>
        <div className="flex justify-center p-10"><Loader2 className="h-6 w-6 animate-spin text-selcuk-mavi" /></div>
      </Sayfa>
    )
  }
  if (ders.isError || !ders.data) {
    return (
      <Sayfa breadcrumb={breadcrumb}>
        <Uyari tur="hata">{hataMesaji(ders.error, 'Ders bulunamadı.')}</Uyari>
        <Link to={kullanici ? anaSayfaYolu(kullanici) : '/'} className="btn-ikincil mt-4">Ana sayfaya dön</Link>
      </Sayfa>
    )
  }

  const d = ders.data
  // Kalabalık ekiplerde sorumlu, kullanıcının kendisi ve ilk yardımcılar gösterilir; kalanı "+N yardımcı" ile açılır
  const oncelik = (e: (typeof d.ekip)[number]) => (e.gorev === 'Sorumlu' ? 0 : e.id === kullanici?.id ? 1 : 2)
  const siraliEkip = [...d.ekip].sort((x, y) => oncelik(x) - oncelik(y))
  const gorunenEkip = ekipAcik || d.ekip.length <= EKIP_SINIRI ? d.ekip : siraliEkip.slice(0, EKIP_SINIRI - 1)
  const gizliEkip = d.ekip.length - gorunenEkip.length

  return (
    <Sayfa breadcrumb={breadcrumb}>
      <h1 className="text-2xl font-bold text-selcuk-lacivert">{d.ad}</h1>
      <p className="mt-1 text-sm text-selcuk-metin-soluk">
        <span className="font-mono">{d.kod}</span> · {d.akademikYil} {donemAdi(d.donem)} · {d.sinif}. sınıf ·{' '}
        {ogretimTuruKisa(d.ogretimTuru)}
      </p>
      {d.bolum && <p className="mt-0.5 text-xs text-selcuk-metin-soluk">{d.fakulte} · {d.bolum}</p>}

      {/* Ders ekibi: sorumlu öğretim elemanı ve yardımcılar */}
      <div data-rehber="ders-ekip" className="mt-3 flex flex-wrap items-center gap-2 text-sm">
        {gorunenEkip.map((e) => (
          <span key={e.id} className={`inline-flex items-center gap-1.5 rounded-full px-2.5 py-1 text-xs font-semibold ${
            e.gorev === 'Sorumlu' ? 'bg-selcuk-lacivert text-white' : 'bg-blue-50 text-blue-800'}`}>
            {e.tamAd}
            <span className="font-normal opacity-80">{e.gorev === 'Sorumlu' ? 'sorumlu' : 'yardımcı'}</span>
          </span>
        ))}
        {gizliEkip > 0 && (
          <button className="rounded-full bg-blue-50 px-2.5 py-1 text-xs font-semibold text-blue-800 hover:bg-blue-100" onClick={() => setEkipAcik(true)}
            title={d.ekip.filter((e) => !gorunenEkip.includes(e)).map((e) => e.tamAd).join(', ')}>
            +{gizliEkip} yardımcı
          </button>
        )}
        {ekipAcik && d.ekip.length > EKIP_SINIRI && (
          <button className="text-xs font-semibold text-selcuk-metin-soluk hover:underline" onClick={() => setEkipAcik(false)}>Daralt</button>
        )}
        <Link data-rehber="ders-bologna" to={`/dersler/${d.id}/bologna`}
          className="inline-flex items-center gap-1 rounded-full border border-selcuk-mavi/40 bg-white px-2.5 py-1 text-xs font-semibold text-selcuk-mavi hover:bg-selcuk-mavi/5">
          <BookMarked className="h-3.5 w-3.5" /> Bologna Bilgileri
        </Link>
        <Link data-rehber="ders-soru-bankasi" to={`/dersler/${d.id}/soru-bankasi`}
          className="inline-flex items-center gap-1 rounded-full border border-selcuk-mavi/40 bg-white px-2.5 py-1 text-xs font-semibold text-selcuk-mavi hover:bg-selcuk-mavi/5">
          <Database className="h-3.5 w-3.5" /> Soru Bankası
        </Link>
        <Link data-rehber="ders-islem-gecmisi" to={`/islem-gecmisi?dersId=${d.id}`}
          className="inline-flex items-center gap-1 rounded-full border border-selcuk-mavi/40 bg-white px-2.5 py-1 text-xs font-semibold text-selcuk-mavi hover:bg-selcuk-mavi/5">
          <History className="h-3.5 w-3.5" /> İşlem Geçmişi
        </Link>
        {d.gorevim === 'Sorumlu' && (
          <button data-rehber="ders-yardimcilar" className="inline-flex items-center gap-1 rounded-full border border-dashed border-selcuk-mavi px-2.5 py-1 text-xs font-semibold text-selcuk-mavi hover:bg-selcuk-mavi/5"
            onClick={() => setYardimciPenceresi(true)}>
            <UserPlus className="h-3.5 w-3.5" /> Yardımcıları düzenle
          </button>
        )}
      </div>
      {d.gorevim === 'Yardimci' && (
        <div className="mt-4">
          <Uyari tur="bilgi">
            Bu derste yardımcı öğretim elemanısınız: sınav girişi, notlar, değerlendirme planı ve raporlar dahil bütün sınav ve
            değerlendirme işlemlerini yapabilirsiniz. Dersi silmek ve yardımcıları belirlemek sorumlu öğretim elemanına aittir.
          </Uyari>
        </div>
      )}
      {d.donemDurumu === 'Arsiv' ? (
        <div className="mt-4">
          <Uyari tur="bilgi">
            Bu ders arşivlenmiş {d.akademikYil} {d.donem === 'Guz' ? 'Güz' : 'Bahar'} dönemine aittir ve salt okunurdur: analizler, raporlar ve
            karşılaştırmalar incelenebilir; sınav, not, eşleştirme veya önlem kayıtları değiştirilemez.
          </Uyari>
        </div>
      ) : d.donemDurumu === 'Kapali' && d.duzenleyebilir ? (
        <div className="mt-4">
          <Uyari tur="uyari">Bu dersin dönemi kapatıldı: düzeltmeler (gerekçeli not değişiklikleri) yapılabilir; dönem arşivlendiğinde ders salt okunur olur.</Uyari>
        </div>
      ) : null}
      {!d.duzenleyebilir && d.donemDurumu !== 'Arsiv' && (
        <div className="mt-4">
          <Uyari tur="bilgi">
            Bu dersi salt okunur görüntülüyorsunuz: öğretim elemanının bölüm başkanlığına gönderdiği sınav analizlerini ve dönem raporunu
            inceleyebilirsiniz; gönderilmemiş (taslak) raporlar görünmez.
            Sınav girişi ve not değişikliği dersin eğitmenine aittir.
          </Uyari>
        </div>
      )}

      <div className="mt-6 grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
        {(['Vize', 'Final', 'Butunleme'] as SinavTuru[]).map((t) => (
          <SinavKarti key={t} ders={d} tur={t} sinav={d.sinavlar.find((s) => s.tur === t)} yeniGiris={() => setFormatSecimi(t)} />
        ))}
        <DonemKarti ders={d} />
      </div>

      <DegerlendirmePlaniKarti dersId={d.id} sinavGirebilir={d.duzenleyebilir} />
      <DonemKarsilastirmasi dersId={d.id} />
      <SurekliIyilestirme dersId={d.id} akademikYil={d.akademikYil} donem={d.donem} duzenleyebilir={d.duzenleyebilir} />

      {formatSecimi && <SinavFormatSecimi dersId={d.id} yol={sinavTuruYolu(formatSecimi)} ad={sinavTuruAdi[formatSecimi]} kapat={() => setFormatSecimi(null)} />}
      {yardimciPenceresi && <YardimciSecimi ders={d} kapat={() => setYardimciPenceresi(false)} />}
    </Sayfa>
  )
}

function SinavKarti({ ders, tur, sinav, yeniGiris }: { ders: DersDetayi; tur: SinavTuru; sinav?: SinavOzeti; yeniGiris: () => void }) {
  const navigate = useNavigate()
  const [acik, setAcik] = useState(false)
  const kutu = useRef<HTMLDivElement>(null)
  const { Ikon, zemin, renk } = kartGorunumu[tur]
  const taban = `/dersler/${ders.id}/sinav/${sinavTuruYolu(tur)}`

  useEffect(() => {
    if (!acik) return
    const tikla = (e: MouseEvent) => !kutu.current?.contains(e.target as Node) && setAcik(false)
    const tus = (e: KeyboardEvent) => e.key === 'Escape' && setAcik(false)
    document.addEventListener('mousedown', tikla)
    document.addEventListener('keydown', tus)
    return () => {
      document.removeEventListener('mousedown', tikla)
      document.removeEventListener('keydown', tus)
    }
  }, [acik])

  const tamamlandi = sinav?.durum === 'Tamamlandi'
  const taslak = sinav?.durum === 'Taslak'

  // Ekipte olmayan (bölüm başkanı, dekanlık) analizi rapor bölüm başkanlığına gönderildikten sonra açabilir
  const raporAcik = !!ders.gorevim || raporBirimeAcik(sinav?.raporDurumu)
  const analiz = { ad: raporAcik || !tamamlandi ? 'Analiz' : 'Analiz (rapor henüz gönderilmedi)', Ikon: ChartColumn, aktif: tamamlandi && raporAcik, git: () => navigate(`${taban}/analiz`) }
  // Salt okunur görüntüleyen (bölüm başkanı, dekanlık) yalnızca analizi açabilir
  const menu = !ders.duzenleyebilir ? [analiz] : [
    { ad: 'Yeni Sınav Girişi', Ikon: Plus, aktif: !sinav, git: () => yeniGiris() },
    ...(taslak
      ? [{ ad: `Girişe Devam Et (${sinav.tamamlananAdim}/5)`, Ikon: Play, aktif: true, git: () => navigate(taban) }]
      : [{ ad: 'Sınavı Düzenle', Ikon: PencilLine, aktif: tamamlandi, git: () => navigate(`${taban}/duzenle`) }]),
    analiz,
  ]

  return (
    <div ref={kutu} className="relative">
      <button data-rehber={`sinav-karti-${tur}`}
        type="button"
        onClick={() => setAcik((a) => !a)}
        aria-haspopup="menu"
        aria-expanded={acik}
        className={`kart flex h-full w-full flex-col items-center px-5 pb-5 pt-7 text-center transition-shadow hover:shadow-md ${acik ? 'ring-2 ring-selcuk-mavi/40' : ''}`}
      >
        <span className={`flex h-14 w-14 items-center justify-center rounded-xl ${zemin} ${renk}`}>
          <Ikon className="h-7 w-7" />
        </span>
        <span className="mt-4 flex items-center gap-1 font-semibold">
          {sinavTuruAdi[tur]} <ChevronDown className={`h-4 w-4 transition-transform ${acik ? 'rotate-180' : ''}`} />
        </span>
        <span className="mt-2 text-xs">
          {tamamlandi ? (
            <span className="flex flex-col items-center gap-1">
              <span className="rounded-full bg-emerald-100 px-2 py-0.5 font-semibold text-emerald-800">
                Girildi · {sinavFormatiAdi[sinav.format]}
              </span>
              <span className={`rounded-full px-2 py-0.5 text-[11px] font-semibold ${raporDurumuGorunumu[sinav.raporDurumu].renk}`}>
                Rapor: {raporDurumuGorunumu[sinav.raporDurumu].kisa}
              </span>
            </span>
          ) : taslak ? (
            <span className="rounded-full bg-amber-100 px-2 py-0.5 font-semibold text-amber-800">
              Devam ediyor · {sinav.tamamlananAdim}/5 adım
            </span>
          ) : (
            <span className="text-selcuk-metin-soluk">Henüz girilmedi</span>
          )}
        </span>
      </button>

      {acik && (
        <div role="menu" className="absolute inset-x-0 z-20 mt-2 overflow-hidden rounded-xl border border-slate-200 bg-white py-1 shadow-lg">
          {menu.map((m) => (
            <button
              key={m.ad}
              role="menuitem"
              type="button"
              disabled={!m.aktif}
              onClick={() => {
                setAcik(false)
                m.git()
              }}
              className="flex w-full items-center gap-2 px-4 py-2.5 text-left text-sm hover:bg-selcuk-zemin disabled:cursor-not-allowed disabled:text-slate-400 disabled:hover:bg-transparent"
            >
              <m.Ikon className="h-4 w-4" /> {m.ad}
            </button>
          ))}
        </div>
      )}
    </div>
  )
}

function DonemKarti({ ders }: { ders: DersDetayi }) {
  const icerik = (
    <>
      <span className={`flex h-14 w-14 items-center justify-center rounded-xl ${ders.donemDegerlendirmeAcik ? 'bg-purple-50 text-purple-700' : 'bg-slate-100 text-slate-400'}`}>
        <BarChart3 className="h-7 w-7" />
      </span>
      <span className={`mt-4 font-semibold ${ders.donemDegerlendirmeAcik ? '' : 'text-slate-400'}`}>Dönem Değerlendirme</span>
      <span className="mt-2 flex items-center gap-1 text-xs text-selcuk-metin-soluk">
        {ders.donemDegerlendirmeAcik ? (
          <span className="flex flex-col items-center gap-1">
            Harf notları ve dönem raporu
            <span className={`rounded-full px-2 py-0.5 text-[11px] font-semibold ${raporDurumuGorunumu[ders.donemRaporDurumu].renk}`}>
              Rapor: {raporDurumuGorunumu[ders.donemRaporDurumu].kisa}
            </span>
          </span>
        ) : (
          <>
            <Lock className="h-3.5 w-3.5" /> Vize ve final (veya bütünleme) girilince açılır
          </>
        )}
      </span>
    </>
  )

  // Ekipte olmayan (bölüm başkanı, dekanlık) dönem raporunu gönderildikten sonra açabilir
  return ders.donemDegerlendirmeAcik && (!!ders.gorevim || raporBirimeAcik(ders.donemRaporDurumu)) ? (
    <Link data-rehber="donem-karti" to={`/dersler/${ders.id}/donem`} className="kart flex flex-col items-center px-5 pb-5 pt-7 text-center transition-shadow hover:shadow-md">
      {icerik}
    </Link>
  ) : (
    <div aria-disabled className="flex cursor-not-allowed flex-col items-center rounded-xl border border-slate-200 bg-slate-50 px-5 pb-5 pt-7 text-center">
      {icerik}
    </div>
  )
}

/** Sorumlu öğretim elemanı derse yardımcı ekler veya çıkarır (ör. araştırma görevlisi). */
function YardimciSecimi({ ders, kapat }: { ders: DersDetayi; kapat: () => void }) {
  const queryClient = useQueryClient()
  const adaylar = useQuery({
    queryKey: ['dersler', ders.id, 'yardimci-adaylari'],
    queryFn: async () => (await api.get<{ id: number; tamAd: string; bolum: string | null }[]>(`/dersler/${ders.id}/yardimci-adaylari`)).data,
  })
  const [secili, setSecili] = useState<number[]>(ders.ekip.filter((e) => e.gorev === 'Yardimci').map((e) => e.id))
  const [arama, setArama] = useState('')
  const kaydet = useMutation({
    meta: { bildirim: 'Yardımcılar kaydedildi' },
    mutationFn: async () => api.put(`/dersler/${ders.id}/yardimcilar`, { kullaniciIdleri: secili }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['dersler'] })
      kapat()
    },
  })
  const anahtar = arama.trim().toLocaleLowerCase('tr-TR')
  const liste = (adaylar.data ?? []).filter((a) => !anahtar || a.tamAd.toLocaleLowerCase('tr-TR').includes(anahtar))

  return (
    <Modal baslik="Yardımcı Öğretim Elemanları" aciklama={`${ders.kod} · ${ders.ad}`} kapat={kapat}>
      <div className="space-y-3">
        <p className="text-sm text-selcuk-metin-soluk">
          Yardımcılar sınav girişinin ve değerlendirmenin tüm adımlarını (not düzenleme, çıktı eşleştirme, değerlendirme metni, raporu
          gönderme) yapabilir; işlemleri kendi adlarıyla kaydedilir. Dersi ve sınavı silmek, değerlendirme planı ve yardımcıları belirlemek sizde kalır.
        </p>
        {kaydet.isError && <Uyari tur="hata">{hataMesaji(kaydet.error)}</Uyari>}
        <input
          className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20"
          placeholder="Ad ara" value={arama} onChange={(e) => setArama(e.target.value)} aria-label="Öğretim elemanı ara"
        />
        {adaylar.isLoading ? (
          <div className="flex justify-center p-6"><Loader2 className="h-5 w-5 animate-spin text-selcuk-mavi" /></div>
        ) : (
          <ul className="max-h-72 space-y-2 overflow-y-auto">
            {liste.map((a) => (
              <li key={a.id}>
                <label className="flex items-center gap-3 rounded-lg border border-slate-200 p-3 hover:bg-selcuk-zemin">
                  <input type="checkbox" className="h-4 w-4 accent-selcuk-mavi" checked={secili.includes(a.id)}
                    onChange={(e) => setSecili((s) => (e.target.checked ? [...s, a.id] : s.filter((x) => x !== a.id)))} />
                  <span>
                    <span className="block text-sm font-semibold">{a.tamAd}</span>
                    {a.bolum && <span className="block text-xs text-selcuk-metin-soluk">{a.bolum}</span>}
                  </span>
                </label>
              </li>
            ))}
            {liste.length === 0 && <li className="text-sm text-selcuk-metin-soluk">Eklenebilecek öğretim elemanı yok.</li>}
          </ul>
        )}
        <div className="flex justify-end gap-2 pt-1">
          <button className="btn-ikincil" onClick={kapat}>Vazgeç</button>
          <button className="btn-birincil" disabled={kaydet.isPending} onClick={() => kaydet.mutate()}>
            {kaydet.isPending && <Loader2 className="h-4 w-4 animate-spin" />} Kaydet ({secili.length} yardımcı)
          </button>
        </div>
      </div>
    </Modal>
  )
}
