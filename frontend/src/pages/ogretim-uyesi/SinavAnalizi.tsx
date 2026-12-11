import { Fragment, useMemo, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import {
  ArrowLeft, BarChart3, Bot, CheckCircle2, Download, FileText, ListChecks, Loader2, Printer, Save, Search, Sparkles, Target, TrendingUp, Users,
} from 'lucide-react'
import Sayfa from '../../components/layout/Sayfa'
import ProgramCiktisiBasarisi, { type ProgramCiktisiAnalizi } from '../../components/ProgramCiktisiBasarisi'
import IyilestirmeOnerileri from './IyilestirmeOnerileri'
import RaporGonderimKarti from '../../components/RaporGonderimKarti'
import RaporIndir from '../../components/RaporIndir'
import SinavSoruBankasi from '../../components/SinavSoruBankasi'
import YzUyarisi from '../../components/YzUyarisi'
import { Uyari } from '../../components/form'
import { CubukGrafik, OranCubugu, YuzdeHalkasi } from '../../components/grafikler'
import { api, dosyaIndir, hataMesaji } from '../../lib/api'
import { dersKokYolu, dersSorgulari, sinavFormatiAdi, sinavTuruAdi, yoldanSinavTuru, type SinavFormati, type SinavTuru } from '../../lib/dersler'
import { puanYaz, sinavSorgusu, yuzdeYaz } from '../../lib/sinav'

interface Ozet {
  toplam: number; giren: number; ortalama: number | null; medyan: number | null
  standartSapma: number | null; enYuksek: number | null; enDusuk: number | null
}
interface SoruAnalizi {
  soruNo: number; puan: number; dogruCevap: string | null; basariOrani: number; ortalamaPuan: number
  dogru: number; yanlis: number; bos: number; sikOranlari: Record<string, number>
  /** Karma sınavda klasik soru */
  klasik?: boolean
  /** İptal edilen soru: herkese tam puan verildi */
  iptal: boolean
  /** Güçlük indeksi p (0–1): ortalama puan / soru puanı */
  guclik: number | null
  /** Ayırt edicilik indeksi D (−1…1): üst ve alt %27 grupların farkı; öğrenci sayısı yetersizse null */
  ayirtEdicilik: number | null
  /** Açık uçlu / klasik soruda puan dağılımı */
  puanDagilimi: { etiket: string; sayi: number }[] | null
}
/** Durum: Olculmedi, YetersizVeri, Basarili, HedefAltinda. Detay: başarının soru dökümü (paylarla). */
interface CiktiAnalizi {
  siraNo: number; aciklama: string; sorular: number[]; basariOrani: number | null
  durum: 'Olculmedi' | 'YetersizVeri' | 'Basarili' | 'HedefAltinda'; toplamPuan: number; ogrenciSayisi: number
  detay: { soruNo: number; duzey: string; pay: number; soruPuani: number; agirlikliPuan: number; ortalamaPuan: number; basari: number | null }[] | null
}
interface MaddeAnaliziOzeti {
  yeterli: boolean; ogrenciSayisi: number; minimumOgrenci: number; grupBuyuklugu: number
  ortalamaGuclik: number | null; ortalamaAyirtEdicilik: number | null; guvenirlik: number | null; guvenirlikYorumu: string | null
}
interface Analiz {
  genel: {
    dersKodu: string; dersAdi: string; akademikYil: string; donem: string; tur: SinavTuru; format: SinavFormati
    /** Görünen ad (Vize, Final, Bütünleme veya bileşenin adı) */
    sinavAdi?: string
    soruSayisi: number; maksimumPuan: number; kitapcikSayisi: number; tarih: string | null
  }
  ozet: Ozet
  basariOrani: number | null
  gecmeSiniri: number
  puanDagilimi: { etiket: string; alt: number; ust: number; sayi: number }[]
  sorular: SoruAnalizi[]
  ciktilar: CiktiAnalizi[]
  esikler: { ciktiBasariEsigi: number; programCiktisiEsigi: number; minimumOgrenci: number } | null
  programCiktilari: ProgramCiktisiAnalizi[]
  maddeAnalizi: MaddeAnaliziOzeti | null
  /** Bölüm başkanı / dekanlık görünümü: öğrenci kimlikleri gizli */
  kimlikGizli: boolean
  /** İÖK: yüksek, orta (medyana en yakın) ve düşük başarıyı temsil eden örnek kâğıtlar */
  ornekKagitlar: { duzey: 'Yuksek' | 'Orta' | 'Dusuk'; sonucId: number; ogrenciNo: string; adSoyad: string; puan: number }[] | null
  harfDagilimi: { harf: string; durum: string; sayi: number }[]
  ogrenciler: { sonucId: number; ogrenciNo: string; adSoyad: string; sinavaGirdi: boolean }[]
}
interface OgrenciAnalizi {
  ogrenciNo: string; adSoyad: string; sinavaGirdi: boolean; kitapcik: string | null
  hamPuan: number; duzeltilmisPuan: number | null; harfNotu: string | null; eklemeler: number
  sorular: { soruNo: number; verilen: string | null; dogruCevap: string | null; dogruMu: boolean | null; puan: number; maksPuan: number }[]
  kimlikGizli: boolean
  /** Öğrencinin çıktı başarıları (ölçülen çıktılar) */
  ciktilar: { siraNo: number; aciklama: string; alinanPuan: number; toplamPuan: number; basari: number | null; basarili: boolean }[] | null
}

const HARF_RENGI: Record<string, string> = { 'Başarılı': '#059669', 'Şartlı Geçer': '#D97706', 'Başarısız': '#DC2626' }

/** Sınav Başarı Analiz Raporu: sınav girişi biter bitmez açılan, sınıfın genel durumunu özetleyen rapor. */
export default function SinavAnalizi() {
  const { dersId, tur } = useParams()
  const sinavTuru = yoldanSinavTuru(tur)
  const ders = useQuery(dersSorgulari.detay(Number(dersId)))
  const sinav = useQuery({ ...sinavSorgusu(Number(dersId), tur ?? 'vize'), enabled: !!sinavTuru })
  const analiz = useQuery({
    queryKey: ['analiz', sinav.data?.id],
    enabled: !!sinav.data,
    queryFn: async () => (await api.get<Analiz>(`/sinavlar/${sinav.data!.id}/analiz`)).data,
  })
  const [indirHata, setIndirHata] = useState<string | null>(null)
  const [seciliOgrenci, setSeciliOgrenci] = useState<number | null>(null)

  const breadcrumb = [
    { etiket: 'Sınav Değerlendirme Sistemi', yol: dersKokYolu(ders.data) },
    { etiket: ders.data?.ad ?? 'Ders', yol: `/dersler/${dersId}` },
    { etiket: `Analiz Raporu - ${sinavTuru && sinavTuru !== 'Bilesen' ? sinavTuruAdi[sinavTuru] : sinav.data?.ad ?? ''}` },
  ]

  if (sinav.isLoading || analiz.isLoading || ders.isLoading) {
    return <Sayfa breadcrumb={breadcrumb}><div className="flex justify-center p-10"><Loader2 className="h-6 w-6 animate-spin text-selcuk-mavi" /></div></Sayfa>
  }
  if (!sinav.data) {
    return (
      <Sayfa breadcrumb={breadcrumb}>
        <Uyari tur="uyari">Bu sınav için henüz giriş yapılmamış.</Uyari>
        <Link to={`/dersler/${dersId}`} className="btn-ikincil mt-4">Derse Geri Dön</Link>
      </Sayfa>
    )
  }
  if (analiz.isError || !analiz.data) {
    return (
      <Sayfa breadcrumb={breadcrumb}>
        <Uyari tur="hata">{hataMesaji(analiz.error ?? sinav.error)}</Uyari>
        <Link to={`/dersler/${dersId}`} className="btn-ikincil mt-4">Derse Geri Dön</Link>
      </Sayfa>
    )
  }

  const a = analiz.data
  const g = a.genel
  const acikUclu = g.format === 'AcikUclu'

  const puanDagilimi = (
  <section data-rehber="analiz-puan-dagilimi" className={`kart p-5 ${acikUclu ? '' : 'mt-5'}`}>
      <h2 className="font-bold">Puan Dağılımı Grafiği</h2>
      <p className="text-sm text-selcuk-metin-soluk">Öğrenci puan aralıklarına göre frekans dağılımı (100 üzerinden)</p>
      <div className="mt-4">
        <CubukGrafik baslik="Puan dağılımı" veri={a.puanDagilimi.map((d) => ({ etiket: d.etiket, deger: d.sayi, aciklama: `Öğrenci sayısı: ${d.sayi}` }))} />
      </div>
      <div className="mt-5 border-t border-slate-100 pt-4">
        <div className="text-xs font-semibold uppercase tracking-wide text-selcuk-metin-soluk">{acikUclu ? 'Sınav Detayları' : 'Sınav İstatistik Detayları'}</div>
        <div className="mt-2 grid grid-cols-2 gap-2 sm:grid-cols-4">
          {[['Min', a.ozet.enDusuk], ['Maks', a.ozet.enYuksek], ['Medyan', a.ozet.medyan], ['Std Sapma', a.ozet.standartSapma]].map(([k, v]) => (
            <div key={k as string} className="rounded-lg border border-slate-200 bg-selcuk-zemin/60 py-2 text-center">
              <div className="text-xs font-semibold text-selcuk-metin-soluk">{k}</div>
              <div className="font-bold">{sayi(v as number | null)}</div>
            </div>
          ))}
        </div>
      </div>
    </section>
  )

  return (
    <Sayfa breadcrumb={breadcrumb}>
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-selcuk-lacivert">{acikUclu ? 'Açık Uçlu Sınav Analizi' : 'Sınav Başarı Analiz Raporu'}</h1>
          <p className="mt-1 text-sm text-selcuk-metin-soluk">{g.dersKodu} — {g.dersAdi} / {g.tur !== 'Bilesen' ? sinavTuruAdi[g.tur] : g.sinavAdi}</p>
          {sinav.data.durum !== 'Tamamlandi' && (
            <p className="mt-1 text-xs text-amber-700">Sınav girişi henüz tamamlanmadı; öğrenme çıktısı analizi eksik olabilir.</p>
          )}
        </div>
        <div className="yazdirma-gizle flex flex-wrap gap-2">
          <button data-rehber="analiz-yazdir" className="btn-ikincil" onClick={() => window.print()}><Printer className="h-4 w-4" /> Yazdır</button>
          <RaporIndir rehber="analiz-sinav-raporu" yol={`/sinavlar/${sinav.data!.id}/analiz/rapor`} etiket="Sınav Raporu" dosyaAdi="Sinav_Raporu" onHata={setIndirHata} birincil
            title="Ortak üst bilgili sınav raporu (öğrenci kimlikleri gizli)" />
          <button data-rehber="analiz-resmi-form" className="btn-ikincil" title="Bölümün resmi Sınav Başarısı Analiz ve Değerlendirme Formu (öğrenci kimlikleri gizli)"
            onClick={() => dosyaIndir(`/sinavlar/${sinav.data!.id}/resmi-form`, 'Sinav_Basarisi_Analiz_Formu.xlsx').catch((e) => setIndirHata(hataMesaji(e)))}>
            <Download className="h-4 w-4" /> Resmi Form
          </button>
          {!a.kimlikGizli && (
            <button data-rehber="analiz-kimlikli-form" className="btn-ikincil" title="Örnek kâğıtları bulmak ve kendi arşiviniz için; indirme işlem kaydına yazılır"
              onClick={() => dosyaIndir(`/sinavlar/${sinav.data!.id}/resmi-form?kimlik=acik`, 'Sinav_Basarisi_Analiz_Formu_Kimlikli.xlsx').catch((e) => setIndirHata(hataMesaji(e)))}>
              <Download className="h-4 w-4" /> Kimlikli Form
            </button>
          )}
        </div>
      </div>
      {indirHata && <div className="mt-3"><Uyari tur="hata">{indirHata}</Uyari></div>}
      {a.kimlikGizli && <div className="mt-3"><Uyari tur="bilgi">Öğrenci kimlikleri gizlidir (numara kısmen, ad yerine takma ad). Kimlikli veriler yalnızca dersin öğretim elemanlarına açıktır.</Uyari></div>}
      {sinav.data.durum === 'Tamamlandi' && <RaporGonderimKarti tur="sinav" id={sinav.data.id} />}

      {/* İstatistik kartları */}
      <div data-rehber="analiz-kartlar" className={`mt-5 grid grid-cols-2 gap-3 ${acikUclu ? 'lg:grid-cols-4' : 'md:grid-cols-3 xl:grid-cols-6'}`}>
        <Kart etiket="Toplam Öğrenci" deger={`${a.ozet.toplam}`}
          alt={`${a.ozet.giren} giren · katılım %${a.ozet.toplam === 0 ? 0 : (Math.round((a.ozet.giren * 1000) / a.ozet.toplam) / 10).toLocaleString('tr-TR')}`}
          Ikon={Users} renk="bg-blue-50 text-selcuk-mavi" />
        <Kart etiket="Ortalama Puan" deger={sayi(a.ozet.ortalama)} Ikon={TrendingUp} renk="bg-indigo-50 text-indigo-600" />
        <Kart etiket="Başarı Oranı" deger={a.basariOrani === null ? '—' : yuzdeYaz(a.basariOrani)} alt={`${a.gecmeSiniri} ve üzeri`} Ikon={CheckCircle2} renk="bg-emerald-50 text-emerald-600" />
        {acikUclu ? (
          <Kart etiket="Soru Sayısı" deger={`${g.soruSayisi}`} alt={`${puanYaz(g.maksimumPuan)} puan üzerinden`} Ikon={ListChecks} renk="bg-amber-50 text-amber-600" />
        ) : (
          <>
            <Kart etiket="Medyan" deger={sayi(a.ozet.medyan)} Ikon={Target} renk="bg-amber-50 text-amber-600" />
            <Kart etiket="Standart Sapma" deger={sayi(a.ozet.standartSapma)} Ikon={FileText} renk="bg-purple-50 text-purple-600" />
            <Kart etiket="Min / Maks" deger={`${sayi(a.ozet.enDusuk)} / ${sayi(a.ozet.enYuksek)}`} Ikon={BarChart3} renk="bg-rose-50 text-rose-600" />
          </>
        )}
      </div>

      {acikUclu ? (
        <div className="mt-5 grid gap-5 lg:grid-cols-2">
          <OgrenciIncelemesi sinavId={sinav.data.id} ogrenciler={a.ogrenciler} acikUclu secili={seciliOgrenci} setSecili={setSeciliOgrenci} />
          {puanDagilimi}
        </div>
      ) : (
      <div className="mt-5 grid gap-5 lg:grid-cols-[minmax(260px,1fr)_2fr]">
        <section data-rehber="analiz-genel-bilgiler" className="kart">
          <h2 className="border-b border-slate-100 px-5 py-3.5 font-bold">Genel Bilgiler</h2>
          <dl className="divide-y divide-slate-100 px-5 py-2 text-sm">
            {[
              ['Ders Adı', g.dersAdi], ['Ders Kodu', g.dersKodu], ['Dönem', `${g.akademikYil} ${g.donem}`],
              ['Sınav Türü', g.tur !== 'Bilesen' ? sinavTuruAdi[g.tur] : g.sinavAdi ?? ''], ['Sınav Formatı', sinavFormatiAdi[g.format]],
              ['Soru Sayısı', String(g.soruSayisi)], ['Maks. Puan', puanYaz(g.maksimumPuan)],
              ...(acikUclu ? [] : [['Kitapçık Sayısı', String(g.kitapcikSayisi)]]),
              ...(g.tarih ? [['Sınav Tarihi', new Date(g.tarih).toLocaleDateString('tr-TR')]] : []),
            ].map(([k, v]) => (
              <div key={k} className="flex justify-between gap-4 py-2.5">
                <dt className="text-selcuk-metin-soluk">{k}</dt>
                <dd className="text-right font-semibold">{v}</dd>
              </div>
            ))}
          </dl>
        </section>
        <OgrenciIncelemesi sinavId={sinav.data.id} ogrenciler={a.ogrenciler} acikUclu={false} secili={seciliOgrenci} setSecili={setSeciliOgrenci} />
      </div>
      )}

      {!acikUclu && puanDagilimi}

      {!acikUclu && (
      <section data-rehber="analiz-soru-basarisi" className="kart mt-5 p-5">
        <h2 className="font-bold">Soru Bazlı Başarı Analizi</h2>
        <p className="text-sm text-selcuk-metin-soluk">
          {acikUclu ? 'Her sorudan alınan ortalama puanın soru puanına oranı' : 'Her sorunun genel doğruluk oranları (A kitapçığı sırasıyla)'}
        </p>
        <div className="mt-4 grid grid-cols-3 gap-3 sm:grid-cols-5 lg:grid-cols-8 xl:grid-cols-10">
          {a.sorular.map((s) => (
            <div key={s.soruNo} className="flex flex-col items-center rounded-xl border border-slate-200 bg-selcuk-zemin/50 px-2 py-3"
              title={acikUclu || s.klasik ? `Ortalama ${puanYaz(s.ortalamaPuan)} / ${puanYaz(s.puan)} puan` : `${s.dogru} doğru, ${s.yanlis} yanlış, ${s.bos} boş`}>
              {s.iptal ? (
                <span className="flex h-16 items-center text-xs font-bold text-red-700" title="İptal edildi, herkese tam puan verildi">İPTAL</span>
              ) : (
                <YuzdeHalkasi yuzde={s.basariOrani} />
              )}
              <span className="mt-1 text-sm font-semibold">Soru {s.soruNo}</span>
              {s.klasik && <span className="rounded bg-violet-100 px-1.5 text-[10px] font-bold text-violet-800">KLASİK</span>}
              {(acikUclu || s.klasik) && <span className="text-[11px] text-selcuk-metin-soluk">ort. {puanYaz(s.ortalamaPuan)}/{puanYaz(s.puan)}</span>}
            </div>
          ))}
        </div>
        <p className="mt-3 flex flex-wrap gap-4 text-xs text-selcuk-metin-soluk">
          <span><span className="mr-1 inline-block h-2 w-2 rounded-full bg-emerald-600" />%70 ve üzeri</span>
          <span><span className="mr-1 inline-block h-2 w-2 rounded-full bg-amber-600" />%40 – %70</span>
          <span><span className="mr-1 inline-block h-2 w-2 rounded-full bg-red-600" />%40'ın altı</span>
        </p>
      </section>
      )}

      {!acikUclu && (
        <section data-rehber="analiz-sik-dagilimi" className="kart mt-5 p-5">
          <h2 className="font-bold">Şık Bazlı Seçenek Dağılımı</h2>
          <p className="text-sm text-selcuk-metin-soluk">Her soru için öğrencilerin şık seçim oranları; yanlışlarda hangi seçeneğe yönelindiği</p>
          <div className="mt-4 grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
            {a.sorular.filter((s) => !s.klasik).map((s) => <SikKarti key={s.soruNo} soru={s} />)}
          </div>
        </section>
      )}

      {a.maddeAnalizi && <MaddeAnaliziBolumu sorular={a.sorular} ozet={a.maddeAnalizi} />}

      {a.ornekKagitlar && a.ornekKagitlar.length > 0 && (
        <section data-rehber="analiz-ornek-kagitlar" className="kart mt-5 p-5">
          <h2 className="font-bold">Örnek Kâğıtlar (İyi / Orta / Kötü)</h2>
          <p className="text-sm text-selcuk-metin-soluk">Ders dosyasında arşivlenecek, yüksek, orta (medyana en yakın) ve düşük başarıyı temsil eden kâğıtlar.</p>
          <div className="mt-3 grid gap-3 sm:grid-cols-3">
            {a.ornekKagitlar.map((o) => (
              <div key={o.duzey} className="rounded-xl border border-slate-200 p-4">
                <div className={`text-[11px] font-bold uppercase tracking-wide ${o.duzey === 'Yuksek' ? 'text-emerald-700' : o.duzey === 'Orta' ? 'text-amber-700' : 'text-red-700'}`}>
                  {o.duzey === 'Yuksek' ? 'Yüksek başarı' : o.duzey === 'Orta' ? 'Orta başarı' : 'Düşük başarı'}
                </div>
                <div className="mt-1 font-semibold">{o.adSoyad}</div>
                <div className="font-mono text-xs text-selcuk-metin-soluk">{o.ogrenciNo}</div>
                <div className="mt-2 flex items-center justify-between">
                  <span className="text-2xl font-bold text-selcuk-lacivert">{puanYaz(o.puan)}</span>
                  <button className="btn-ikincil px-2.5 py-1 text-xs"
                    onClick={() => { setSeciliOgrenci(o.sonucId); document.getElementById('ogrenci-incelemesi')?.scrollIntoView({ behavior: 'smooth' }) }}>İncele</button>
                </div>
              </div>
            ))}
          </div>
        </section>
      )}

      {acikUclu && (
        <section data-rehber="analiz-harf-notu" className="kart mt-5 p-5">
          <h2 className="font-bold">Harf Notu Dağılımı</h2>
          <p className="text-sm text-selcuk-metin-soluk">Bu sınavın puanına göre öğrencilerin harf notları (Selçuk Üniversitesi mutlak değerlendirme)</p>
          <div className="mt-4">
            <CubukGrafik baslik="Harf notu dağılımı" veri={a.harfDagilimi.map((h) => ({ etiket: h.harf, deger: h.sayi, renk: HARF_RENGI[h.durum], aciklama: `${h.sayi} öğrenci · ${h.durum}` }))} />
          </div>
        </section>
      )}

      <CiktiBolumu ciktilar={a.ciktilar} esikler={a.esikler} />

      {a.ciktilar.some((c) => c.durum !== 'Olculmedi') && <ProgramCiktisiBasarisi pcler={a.programCiktilari ?? []} dersId={Number(dersId)} />}

      <IyilestirmeOnerileri sinavId={sinav.data.id} dersId={sinav.data.dersId} egitmen={!a.kimlikGizli} />
      {!a.kimlikGizli && <SinavSoruBankasi sinavId={sinav.data.id} dersId={sinav.data.dersId} />}
      <DegerlendirmeBolumu sinavId={sinav.data.id} duzenleyebilir={ders.data?.gorevim === 'Sorumlu' || ders.data?.gorevim === 'Yardimci'} />

      <div className="yazdirma-gizle mt-6 flex justify-center">
        <Link to={`/dersler/${dersId}`} className="btn-ikincil"><ArrowLeft className="h-4 w-4" /> Derse Geri Dön</Link>
      </div>
    </Sayfa>
  )
}

interface Degerlendirme { kayitli: string | null; otomatik: string; yazan: string | null; tarih: string | null; yzModeli: string | null }
interface DegerlendirmeTaslagi { metin: string; model: string; cagriId: number; tutarli: boolean; tutarsizliklar: string[]; denetlenenSayi: number }

/** "Son kaydeden: Dr. ... · 07.12.2026 22:10" */
function yazanMetni(d?: Degerlendirme) {
  if (!d?.kayitli || !d.yazan) return null
  const t = d.tarih ? new Date(d.tarih).toLocaleString('tr-TR', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' }) : ''
  return `Son kaydeden: ${d.yazan}${t ? ` · ${t}` : ''}${d.yzModeli ? ` · yapay zekâ taslağından (${d.yzModeli})` : ''}`
}

/** "Sınavın Değerlendirmesi": resmi formun son bölümü. Boş bırakılırsa forma otomatik metin yazılır. */
function DegerlendirmeBolumu({ sinavId, duzenleyebilir }: { sinavId: number; duzenleyebilir: boolean }) {
  const istemci = useQueryClient()
  const anahtar = ['sinav', sinavId, 'degerlendirme']
  const veri = useQuery({ queryKey: anahtar, queryFn: async () => (await api.get<Degerlendirme>(`/sinavlar/${sinavId}/degerlendirme`)).data })
  const [taslak, setTaslak] = useState<string | null>(null)
  // Metin yapay zekâ taslağından geldiyse taslağın çağrı kaydı kaydedilirken gönderilir (model kayda geçer)
  const [yzTaslagi, setYzTaslagi] = useState<DegerlendirmeTaslagi | null>(null)
  const metin = taslak ?? veri.data?.kayitli ?? ''
  const kaydet = useMutation({
    meta: { bildirim: 'Değerlendirme kaydedildi' },
    mutationFn: () => api.put(`/sinavlar/${sinavId}/degerlendirme`, { metin, yzCagriId: yzTaslagi?.cagriId ?? null }),
    onSuccess: () => { setTaslak(null); setYzTaslagi(null); return istemci.invalidateQueries({ queryKey: anahtar }) },
  })
  const yzUret = useMutation({
    mutationFn: async () => (await api.post<DegerlendirmeTaslagi>(`/sinavlar/${sinavId}/degerlendirme/taslak`)).data,
    onSuccess: (t) => { setYzTaslagi(t); setTaslak(t.metin) },
  })
  const degisti = taslak !== null && taslak !== (veri.data?.kayitli ?? '')

  // Dersin ekibi (sorumlu ve yardımcı) yazar; bölüm başkanı ve dekanlık okur
  if (!duzenleyebilir) {
    return (
      <section data-rehber="analiz-degerlendirme" className="kart mt-5 p-5">
        <h2 className="font-bold">Sınavın Değerlendirmesi</h2>
        <p className="mt-0.5 text-xs text-selcuk-metin-soluk">
          {veri.data?.kayitli
            ? `Ders ekibinin yazdığı değerlendirme. ${yazanMetni(veri.data) ?? ''}`
            : 'Ders ekibi henüz yazmadı; istatistiklerden üretilen metin gösteriliyor.'}
        </p>
        {veri.isError && <div className="mt-3"><Uyari tur="hata">{hataMesaji(veri.error)}</Uyari></div>}
        <p className="mt-3 whitespace-pre-line text-sm leading-relaxed">{veri.data ? veri.data.kayitli ?? veri.data.otomatik : 'Yükleniyor…'}</p>
      </section>
    )
  }

  return (
    <section data-rehber="analiz-degerlendirme" className="kart mt-5 p-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h2 className="font-bold">Sınavın Değerlendirmesi</h2>
          <p className="mt-0.5 text-xs text-selcuk-metin-soluk">
            Sınav Başarısı Analiz ve Değerlendirme Formu'nun son bölümüne yazılır. Boş bırakılırsa istatistiklerden üretilen metin kullanılır.
            Dersin sorumlu ve yardımcı öğretim elemanları düzenleyebilir.
          </p>
          {yazanMetni(veri.data) && <p className="mt-0.5 text-xs font-semibold text-selcuk-metin-soluk">{yazanMetni(veri.data)}</p>}
        </div>
        <div className="yazdirma-gizle flex flex-wrap gap-2">
          <button data-rehber="analiz-yz-taslak" className="btn-ikincil" disabled={!veri.data || yzUret.isPending} onClick={() => yzUret.mutate()}
            title="Yapay zekâ sınav istatistiklerinden bir taslak yazar; sayılar analizle karşılaştırılır. Kaydetmeden önce düzenleyebilirsiniz.">
            {yzUret.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Bot className="h-4 w-4" />} Yapay zekâ ile taslak oluştur
          </button>
          <button data-rehber="analiz-otomatik-metin" className="btn-ikincil" disabled={!veri.data} onClick={() => { setYzTaslagi(null); setTaslak(veri.data!.otomatik) }}>
            <Sparkles className="h-4 w-4" /> Otomatik metni kullan
          </button>
          <button className="btn-mavi" disabled={!degisti || kaydet.isPending} onClick={() => kaydet.mutate()}>
            {kaydet.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Save className="h-4 w-4" />} Kaydet
          </button>
        </div>
      </div>
      {veri.isError && <div className="mt-3"><Uyari tur="hata">{hataMesaji(veri.error)}</Uyari></div>}
      {kaydet.isError && <div className="mt-3"><Uyari tur="hata">{hataMesaji(kaydet.error)}</Uyari></div>}
      {kaydet.isSuccess && !degisti && <div className="mt-3"><Uyari tur="basari">Değerlendirme kaydedildi.</Uyari></div>}
      {yzUret.isPending && <p className="mt-3 text-xs text-selcuk-metin-soluk">Yapay zekâ taslağı hazırlanıyor; sağlayıcı yoğunsa bu birkaç dakika sürebilir…</p>}
      {yzUret.isError && <div className="mt-3"><Uyari tur="hata">{hataMesaji(yzUret.error)}</Uyari></div>}
      {yzTaslagi && (
        <div className="mt-3 space-y-2">
          <YzUyarisi />
          {yzTaslagi.tutarli ? (
            <Uyari tur="basari">
              Taslak {yzTaslagi.model} modeliyle yazıldı. Metindeki {yzTaslagi.denetlenenSayi} sayı sınav analiziyle karşılaştırıldı, hepsi tutarlı.
              Okuyup gerekirse düzenleyin, sonra Kaydet'e basın.
            </Uyari>
          ) : (
            <Uyari tur="uyari">
              Taslak {yzTaslagi.model} modeliyle yazıldı; {yzTaslagi.denetlenenSayi} sayıdan {yzTaslagi.tutarsizliklar.length} tanesi analizle uyuşmuyor.
              Kaydetmeden önce düzeltin:
              <ul className="mt-1 list-disc pl-5">{yzTaslagi.tutarsizliklar.map((t) => <li key={t}>{t}</li>)}</ul>
            </Uyari>
          )}
        </div>
      )}
      <label htmlFor="degerlendirme" className="sr-only">Sınavın değerlendirmesi</label>
      <textarea id="degerlendirme" rows={8} maxLength={4000} value={metin} onChange={(e) => setTaslak(e.target.value)}
        placeholder={veri.data?.otomatik ?? 'Yükleniyor…'}
        className="mt-3 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm leading-relaxed focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20" />
      <p className="mt-1 text-right text-xs text-selcuk-metin-soluk">{metin.length} / 4000</p>
    </section>
  )
}

const sayi = (v: number | null) => (v === null ? '—' : puanYaz(v))

const CIKTI_DURUMU: Record<CiktiAnalizi['durum'], { ad: string; stil: string }> = {
  Basarili: { ad: 'Eşiğin üstünde', stil: 'bg-emerald-100 text-emerald-800' },
  HedefAltinda: { ad: 'Eşiğin altında', stil: 'bg-red-100 text-red-700' },
  YetersizVeri: { ad: 'Yetersiz veri', stil: 'bg-amber-100 text-amber-800' },
  Olculmedi: { ad: 'Ölçülmedi', stil: 'bg-slate-100 text-slate-600' },
}

/**
 * Öğrenme çıktısı analizi: ölçen soru sayısı, toplam puan, başarı, ilişkili öğrenci sayısı ve durum; satır açılınca başarının
 * hangi sorulardan nasıl hesaplandığı (pay, soru puanı, ortalama) görünür. Eşikler notlandırma kurallarındaki sürümden gelir.
 */
function CiktiBolumu({ ciktilar, esikler }: { ciktilar: CiktiAnalizi[]; esikler: Analiz['esikler'] }) {
  const [acik, setAcik] = useState<number | null>(null)
  return (
    <section data-rehber="analiz-ogrenme-ciktilari" className="kart mt-5 p-5">
      <h2 className="font-bold">Öğrenme Çıktıları ve Soru Eşleşmeleri</h2>
      {esikler && (
        <p className="text-xs text-selcuk-metin-soluk">
          Başarı eşiği %{esikler.ciktiBasariEsigi}; en az {esikler.minimumOgrenci} öğrenciyle ölçülmeyen çıktı "Yetersiz veri" sayılır (notlandırma kurallarında ayarlanır).
          Başarı = öğrencilerin ilgili sorulardan aldığı puanın çıktıya düşen payı / alınabilecek puan. Ayrıntı için satıra tıklayın.
        </p>
      )}
      {ciktilar.length === 0 ? (
        <p className="mt-2 text-sm text-selcuk-metin-soluk">Bu dersin öğrenme çıktısı tanımlanmadı.</p>
      ) : (
        <div className="mt-3 overflow-x-auto">
          <table className="w-full min-w-[720px] text-left text-sm">
            <thead className="text-xs text-selcuk-metin-soluk">
              <tr className="border-b border-slate-200">
                <th className="py-2 pr-3">#</th><th className="py-2 pr-3">Öğrenme Çıktısı</th>
                <th className="py-2 pr-3">İlişkili Sorular</th><th className="py-2 pr-3 text-right">Toplam Puan</th>
                <th className="py-2 pr-3 text-right">Öğrenci</th><th className="w-48 py-2">Başarı Oranı</th><th className="py-2">Durum</th>
              </tr>
            </thead>
            <tbody>
              {ciktilar.map((c) => (
                <Fragment key={c.siraNo}>
                  <tr className={`border-b border-slate-100 align-top last:border-0 ${c.detay?.length ? 'cursor-pointer hover:bg-slate-50' : ''}`}
                    onClick={() => c.detay?.length && setAcik(acik === c.siraNo ? null : c.siraNo)} aria-expanded={acik === c.siraNo}>
                    <td className="py-3 pr-3 font-semibold">{c.siraNo}</td>
                    <td className="py-3 pr-3">{c.aciklama}</td>
                    <td className="py-3 pr-3">
                      <div className="flex flex-wrap gap-1">
                        {c.sorular.length === 0 ? <span className="text-xs text-slate-400">—</span>
                          : c.sorular.map((n) => <span key={n} className="rounded bg-slate-100 px-1.5 py-0.5 text-xs font-semibold">S{n}</span>)}
                      </div>
                      <div className="mt-0.5 text-[11px] text-selcuk-metin-soluk">{c.sorular.length} soru</div>
                    </td>
                    <td className="py-3 pr-3 text-right">{c.toplamPuan ? puanYaz(c.toplamPuan) : '—'}</td>
                    <td className="py-3 pr-3 text-right">{c.ogrenciSayisi || '—'}</td>
                    <td className="py-3">{c.basariOrani === null ? '—' : <OranCubugu yuzde={c.basariOrani} />}</td>
                    <td className="py-3"><span className={`whitespace-nowrap rounded-full px-2 py-0.5 text-[11px] font-semibold ${CIKTI_DURUMU[c.durum].stil}`}>{CIKTI_DURUMU[c.durum].ad}</span></td>
                  </tr>
                  {acik === c.siraNo && c.detay && (
                    <tr className="border-b border-slate-100 bg-slate-50/70">
                      <td />
                      <td colSpan={6} className="py-2 pr-3">
                        <table className="w-full text-xs">
                          <thead className="text-selcuk-metin-soluk">
                            <tr><th className="py-1 text-left">Soru</th><th className="py-1 text-left">Düzey</th><th className="py-1 text-right">Pay</th>
                              <th className="py-1 text-right">Soru puanı</th><th className="py-1 text-right">Çıktıya düşen</th>
                              <th className="py-1 text-right">Ortalama alınan</th><th className="py-1 text-right">Başarı</th></tr>
                          </thead>
                          <tbody>
                            {c.detay.map((d) => (
                              <tr key={d.soruNo} className="border-t border-slate-200">
                                <td className="py-1 font-semibold">S{d.soruNo}</td>
                                <td className="py-1">{d.duzey === 'Birincil' ? 'Birincil' : 'İkincil'}</td>
                                <td className="py-1 text-right">{yuzdeYaz(d.pay)}</td>
                                <td className="py-1 text-right">{puanYaz(d.soruPuani)}</td>
                                <td className="py-1 text-right">{puanYaz(d.agirlikliPuan)}</td>
                                <td className="py-1 text-right">{puanYaz(d.ortalamaPuan)}</td>
                                <td className="py-1 text-right">{d.basari == null ? '—' : yuzdeYaz(d.basari)}</td>
                              </tr>
                            ))}
                            <tr className="border-t border-slate-300 font-semibold">
                              <td className="py-1" colSpan={4}>Toplam</td>
                              <td className="py-1 text-right">{puanYaz(c.toplamPuan)}</td>
                              <td className="py-1 text-right">{puanYaz(Math.round(c.detay.reduce((t, d) => t + d.ortalamaPuan, 0) * 100) / 100)}</td>
                              <td className="py-1 text-right">{c.basariOrani == null ? '—' : yuzdeYaz(c.basariOrani)}</td>
                            </tr>
                          </tbody>
                        </table>
                      </td>
                    </tr>
                  )}
                </Fragment>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  )
}

const sayi2 = (x: number) => x.toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })

/** Güçlük: 0,30 altı zor, 0,30–0,70 orta, üstü kolay. */
const guclikYorumu = (p: number) => (p < 0.3 ? 'Zor' : p <= 0.7 ? 'Orta' : 'Kolay')

/** Ayırt edicilik (Ebel): ≥0,40 çok iyi; 0,30–0,39 iyi; 0,20–0,29 düzeltilmeli; <0,20 zayıf; negatif sorunlu. */
function ayirtEdicilikDurumu(d: number): { ad: string; stil: string; aciklama: string } {
  if (d < 0) return { ad: 'Negatif', stil: 'bg-red-600 text-white', aciklama: 'Başarılı öğrenciler daha çok yanlış yapmış; cevap anahtarı veya soru ifadesi incelenmeli.' }
  if (d < 0.2) return { ad: 'Zayıf', stil: 'bg-red-100 text-red-800', aciklama: 'Başarılı ve başarısız öğrencileri ayırmıyor; soru çıkarılmalı veya yeniden yazılmalı.' }
  if (d < 0.3) return { ad: 'Düzeltilmeli', stil: 'bg-amber-100 text-amber-800', aciklama: 'Ayırt ediciliği sınırda; ifade veya çeldiriciler gözden geçirilmeli.' }
  if (d < 0.4) return { ad: 'İyi', stil: 'bg-emerald-100 text-emerald-800', aciklama: 'Başarılı ve başarısız öğrencileri iyi ayırıyor.' }
  return { ad: 'Çok iyi', stil: 'bg-emerald-600 text-white', aciklama: 'Başarılı ve başarısız öğrencileri çok iyi ayırıyor.' }
}

/** Açık uçlu puan dağılımı dilimleri: 0'dan tam puana tek renk tonunun açıktan koyuya geçişi. */
const DILIM_RENKLERI = ['#e2e8f0', '#dbeafe', '#93c5fd', '#3b82f6', '#1d4ed8', '#1e3a8a']

/**
 * Madde analizi: her sorunun güçlük ve ayırt edicilik indeksi, açık uçlu sorularda puan dağılımı ve sınavın güvenirliği.
 * Yönerge: "yeterli veri varsa madde güçlük ve ayırt edicilik".
 */
function MaddeAnaliziBolumu({ sorular, ozet }: { sorular: SoruAnalizi[]; ozet: MaddeAnaliziOzeti }) {
  const acikVar = sorular.some((q) => q.puanDagilimi)
  const sorunlu = sorular.filter((q) => !q.iptal && q.ayirtEdicilik != null && q.ayirtEdicilik < 0.2)
  return (
    <section data-rehber="analiz-madde" className="kart mt-5 p-5">
      <h2 className="font-bold">Madde Analizi</h2>
      <p className="text-sm text-selcuk-metin-soluk">
        Güçlük (p): sorudan alınan ortalama puanın soru puanına oranı. Ayırt edicilik (D): toplam puana göre üst ve alt %27'lik grupların
        bu sorudaki başarı farkı; soru başarılı ve başarısız öğrencileri ne kadar ayırıyor.
      </p>
      <div className="mt-4 grid grid-cols-2 gap-3 lg:grid-cols-4">
        <OzetKutusu etiket="Ortalama güçlük" deger={ozet.ortalamaGuclik == null ? '—' : sayi2(ozet.ortalamaGuclik)} alt={ozet.ortalamaGuclik == null ? '' : guclikYorumu(ozet.ortalamaGuclik)} />
        <OzetKutusu etiket="Ortalama ayırt edicilik" deger={ozet.ortalamaAyirtEdicilik == null ? '—' : sayi2(ozet.ortalamaAyirtEdicilik)} alt={ozet.ortalamaAyirtEdicilik == null ? 'yetersiz veri' : ayirtEdicilikDurumu(ozet.ortalamaAyirtEdicilik).ad} />
        <OzetKutusu etiket="Güvenirlik (Cronbach α)" deger={ozet.guvenirlik == null ? '—' : sayi2(ozet.guvenirlik)} alt={ozet.guvenirlikYorumu ?? 'yetersiz veri'} />
        <OzetKutusu etiket="Üst / alt grup" deger={ozet.yeterli ? `${ozet.grupBuyuklugu} + ${ozet.grupBuyuklugu}` : '—'} alt={`${ozet.ogrenciSayisi} öğrenci içinden`} />
      </div>
      {!ozet.yeterli && (
        <div className="mt-3"><Uyari tur="bilgi">Sınava {ozet.ogrenciSayisi} öğrenci girdiği için ayırt edicilik ve güvenirlik hesaplanmadı (en az {ozet.minimumOgrenci} öğrenci gerekir). Güçlük indeksleri gösteriliyor.</Uyari></div>
      )}
      {sorunlu.length > 0 && (
        <div className="mt-3"><Uyari tur="uyari">{sorunlu.map((q) => `S${q.soruNo}`).join(', ')}: ayırt edicilik 0,20'nin altında. Soru ifadesi, çeldiriciler ve cevap anahtarı gözden geçirilmeli.</Uyari></div>
      )}
      <div className="mt-4 max-h-[480px] overflow-auto rounded-xl border border-slate-200">
        <table className="w-full min-w-[640px] text-sm">
          <thead className="sticky top-0 bg-slate-50 text-left text-xs text-selcuk-metin-soluk">
            <tr>
              <th className="px-3 py-2">Soru</th>
              <th className="px-3 py-2 text-right">Güçlük (p)</th>
              <th className="px-3 py-2">Düzey</th>
              <th className="px-3 py-2 text-right">Ayırt edicilik (D)</th>
              <th className="px-3 py-2">Değerlendirme</th>
              {acikVar && <th className="px-3 py-2">Puan dağılımı</th>}
            </tr>
          </thead>
          <tbody>
            {sorular.map((q) => {
              const d = q.ayirtEdicilik == null ? null : ayirtEdicilikDurumu(q.ayirtEdicilik)
              return (
                <tr key={q.soruNo} className="border-t border-slate-100">
                  <td className="px-3 py-2 font-semibold">S{q.soruNo}{q.klasik && <span className="ml-1 text-[10px] font-bold text-violet-700">KLASİK</span>}</td>
                  {q.iptal ? (
                    <td className="px-3 py-2 text-xs text-selcuk-metin-soluk" colSpan={acikVar ? 5 : 4}>İptal edildi; madde analizine katılmadı</td>
                  ) : (
                    <>
                      <td className="px-3 py-2 text-right font-mono">{q.guclik == null ? '—' : sayi2(q.guclik)}</td>
                      <td className="px-3 py-2 text-xs">{q.guclik == null ? '—' : guclikYorumu(q.guclik)}</td>
                      <td className="px-3 py-2 text-right font-mono">{q.ayirtEdicilik == null ? '—' : sayi2(q.ayirtEdicilik)}</td>
                      <td className="px-3 py-2">{d ? <span title={d.aciklama} className={`rounded-full px-2 py-0.5 text-[11px] font-semibold ${d.stil}`}>{d.ad}</span> : <span className="text-xs text-selcuk-metin-soluk">yetersiz veri</span>}</td>
                      {acikVar && <td className="px-3 py-2">{q.puanDagilimi ? <DilimCubugu dilimler={q.puanDagilimi} /> : <span className="text-xs text-slate-400">—</span>}</td>}
                    </>
                  )}
                </tr>
              )
            })}
          </tbody>
        </table>
      </div>
      {acikVar && (
        <div className="mt-2 flex flex-wrap items-center gap-3 text-[11px] text-selcuk-metin-soluk">
          Puan dağılımı (tam puana oranla):
          {['0', '%1–25', '%26–50', '%51–75', '%76–99', 'Tam puan'].map((e, i) => (
            <span key={e} className="flex items-center gap-1"><span className="inline-block h-2.5 w-2.5 rounded-sm" style={{ background: DILIM_RENKLERI[i] }} />{e}</span>
          ))}
        </div>
      )}
    </section>
  )
}

function OzetKutusu({ etiket, deger, alt }: { etiket: string; deger: string; alt: string }) {
  return (
    <div className="rounded-xl border border-slate-200 p-3">
      <div className="text-[11px] font-bold uppercase tracking-wide text-selcuk-metin-soluk">{etiket}</div>
      <div className="mt-0.5 text-xl font-bold text-selcuk-lacivert">{deger}</div>
      <div className="text-xs text-selcuk-metin-soluk">{alt}</div>
    </div>
  )
}

/** Açık uçlu puan dağılımı: dilimler yan yana, genişlik öğrenci sayısıyla orantılı; üzerine gelince sayı görünür. */
function DilimCubugu({ dilimler }: { dilimler: { etiket: string; sayi: number }[] }) {
  const toplam = dilimler.reduce((t, x) => t + x.sayi, 0)
  if (toplam === 0) return <span className="text-xs text-slate-400">cevap yok</span>
  return (
    <div className="flex h-3.5 w-48 overflow-hidden rounded" role="img"
      aria-label={dilimler.map((x) => `${x.etiket}: ${x.sayi}`).join(', ')}>
      {dilimler.map((x, i) => x.sayi > 0 && (
        <div key={x.etiket} title={`${x.etiket}: ${x.sayi} öğrenci`} style={{ width: `${(x.sayi * 100) / toplam}%`, background: DILIM_RENKLERI[i] }}
          className="border-r-2 border-white last:border-r-0" />
      ))}
    </div>
  )
}

function Kart({ etiket, deger, alt, Ikon, renk }: { etiket: string; deger: string; alt?: string; Ikon: typeof Users; renk: string }) {
  return (
    <div className="kart flex items-start justify-between gap-2 p-4">
      <div className="min-w-0">
        <div className="text-[11px] font-bold uppercase leading-tight tracking-wide text-selcuk-metin-soluk">{etiket}</div>
        <div className="mt-1 truncate text-xl font-bold text-selcuk-lacivert">{deger}</div>
        {alt && <div className="text-[11px] text-selcuk-metin-soluk">{alt}</div>}
      </div>
      <span className={`flex h-9 w-9 shrink-0 items-center justify-center rounded-lg ${renk}`}><Ikon className="h-4 w-4" /></span>
    </div>
  )
}

function SikKarti({ soru }: { soru: SoruAnalizi }) {
  const siralı = Object.entries(soru.sikOranlari).filter(([, v]) => v > 0)
  return (
    <div className="rounded-xl border border-slate-200 p-3">
      <div className="flex items-center justify-between">
        <span className="font-semibold">
          Soru {soru.soruNo}
          {soru.iptal && <span className="ml-1.5 rounded-full bg-red-100 px-1.5 py-0.5 text-[10px] font-bold text-red-700">İPTAL</span>}
        </span>
        <span className="text-xs text-selcuk-metin-soluk">Doğru: <b>{soru.dogruCevap || '—'}</b></span>
      </div>
      <ul className="mt-2 space-y-1">
        {siralı.map(([sik, oran]) => {
          const dogru = soru.dogruCevap?.includes(sik)
          return (
            <li key={sik} className="flex items-center gap-2 text-xs">
              <span className={`w-16 shrink-0 font-semibold ${dogru ? 'text-emerald-700' : ''}`}>{sik}{dogru ? ' (Doğru)' : ''}</span>
              <span className="h-1.5 flex-1 overflow-hidden rounded-full bg-slate-100">
                <span className={`block h-full rounded-full ${dogru ? 'bg-emerald-500' : sik === 'Boş' ? 'bg-slate-400' : 'bg-selcuk-mavi/60'}`} style={{ width: `${oran}%` }} />
              </span>
              <span className="w-12 text-right">{yuzdeYaz(oran)}</span>
            </li>
          )
        })}
      </ul>
    </div>
  )
}

function OgrenciIncelemesi({ sinavId, ogrenciler, acikUclu, secili, setSecili }: {
  sinavId: number; ogrenciler: Analiz['ogrenciler']; acikUclu: boolean; secili: number | null; setSecili: (id: number) => void
}) {
  const [arama, setArama] = useState('')
  const [raporHata, setRaporHata] = useState<string | null>(null)
  const [acik, setAcik] = useState(false)
  const detay = useQuery({
    queryKey: ['analiz-ogrenci', sinavId, secili],
    enabled: secili !== null,
    queryFn: async () => (await api.get<OgrenciAnalizi>(`/sinavlar/${sinavId}/analiz/ogrenci/${secili}`)).data,
  })
  const liste = useMemo(() => {
    const a = arama.trim().toLocaleLowerCase('tr-TR')
    return ogrenciler.filter((o) => !a || `${o.ogrenciNo} ${o.adSoyad}`.toLocaleLowerCase('tr-TR').includes(a)).slice(0, 50)
  }, [arama, ogrenciler])
  const seciliOgr = ogrenciler.find((o) => o.sonucId === secili)

  return (
    <section data-rehber="analiz-ogrenci" className="kart" id="ogrenci-incelemesi">
      <h2 className="border-b border-slate-100 px-5 py-3.5 font-bold">Öğrenci Performans İncelemesi</h2>
      <div className="p-5">
        <div className="relative">
          <label className="flex items-center gap-3 text-sm font-semibold">
            <span className="shrink-0">Öğrenci Seçin:</span>
            <span className="relative flex-1">
              <Search className="absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
              <input className="w-full rounded-lg border border-slate-200 bg-selcuk-zemin py-2 pl-9 pr-3 text-sm font-normal focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20"
                placeholder="Öğrenci arayın veya seçin…" value={acik ? arama : seciliOgr ? `${seciliOgr.ogrenciNo} — ${seciliOgr.adSoyad}` : arama}
                onFocus={() => { setAcik(true); setArama('') }} onBlur={() => setTimeout(() => setAcik(false), 150)}
                onChange={(e) => setArama(e.target.value)} role="combobox" aria-expanded={acik} />
            </span>
          </label>
          {acik && (
            <ul className="absolute right-0 z-20 mt-1 max-h-64 w-full overflow-y-auto rounded-lg border border-slate-200 bg-white py-1 shadow-lg sm:w-[calc(100%-7rem)]" role="listbox">
              {liste.map((o) => (
                <li key={o.sonucId} role="option" aria-selected={o.sonucId === secili}>
                  <button type="button" onMouseDown={() => { setSecili(o.sonucId); setAcik(false) }}
                    className={`flex w-full items-center gap-2 px-3 py-1.5 text-left text-sm hover:bg-selcuk-zemin ${o.sinavaGirdi ? '' : 'text-slate-400'}`}>
                    <span className="font-mono text-xs">{o.ogrenciNo}</span> {o.adSoyad} {!o.sinavaGirdi && <span className="text-xs">(girmedi)</span>}
                  </button>
                </li>
              ))}
              {liste.length === 0 && <li className="px-3 py-2 text-sm text-selcuk-metin-soluk">Sonuç yok</li>}
            </ul>
          )}
        </div>

        {secili === null ? (
          <div className="mt-4 rounded-xl border border-dashed border-slate-300 px-4 py-10 text-center text-sm text-selcuk-metin-soluk">
            Detaylı soru cevaplarını incelemek için yukarıdan bir öğrenci seçiniz.
          </div>
        ) : detay.isLoading ? (
          <div className="flex justify-center p-8"><Loader2 className="h-5 w-5 animate-spin text-selcuk-mavi" /></div>
        ) : detay.data && (
          <div className="mt-4 rounded-xl border border-emerald-200 bg-emerald-50/50 p-4">
            <div className="flex flex-wrap items-start justify-between gap-2">
              <div>
                <div className="text-[11px] font-bold uppercase text-emerald-700">Seçili Öğrenci</div>
                <div className="font-bold">{detay.data.adSoyad}</div>
                <div className="text-xs text-selcuk-metin-soluk">Öğrenci No: {detay.data.ogrenciNo}{detay.data.kitapcik && !acikUclu && ` · ${detay.data.kitapcik} kitapçığı`}</div>
                {!detay.data.kimlikGizli && detay.data.sinavaGirdi && (
                  <div className="mt-1.5">
                    <RaporIndir yol={`/sinavlar/${sinavId}/analiz/ogrenci/${secili}/rapor`} etiket="Performans Raporu" dosyaAdi={`Performans_Raporu_${detay.data.ogrenciNo}`}
                      onHata={setRaporHata} baglanti title="Öğrenciye özel rapor (kimlikli); indirme işlem kaydına yazılır" />
                  </div>
                )}
                {raporHata && <div className="mt-1 text-xs text-red-600">{raporHata}</div>}
              </div>
              {detay.data.harfNotu && <span className="rounded-full bg-emerald-600 px-3 py-1 text-xs font-bold text-white">Harf Notu: {detay.data.harfNotu}</span>}
            </div>
            {!detay.data.sinavaGirdi ? (
              <p className="mt-3 text-sm text-selcuk-metin-soluk">Öğrenci sınava girmedi.</p>
            ) : (
              <>
                <div className="mt-3 grid grid-cols-3 gap-2 text-sm">
                  <div><div className="text-xs text-selcuk-metin-soluk">Ham Puan</div><b>{puanYaz(detay.data.hamPuan)}</b></div>
                  <div><div className="text-xs text-selcuk-metin-soluk">Eklemeler</div><b>{detay.data.eklemeler ? `+${puanYaz(detay.data.eklemeler)}` : '—'}</b></div>
                  <div><div className="text-xs text-selcuk-metin-soluk">Düzeltilmiş</div><b>{puanYaz(detay.data.duzeltilmisPuan ?? 0)}</b></div>
                </div>
                <div className="mt-3 grid grid-cols-5 gap-1.5 sm:grid-cols-8 xl:grid-cols-10">
                  {detay.data.sorular.map((s) => {
                    // Açık uçlu sınavda ve karma sınavın klasik sorularında (cevap anahtarı yok) puan gösterilir
                    const puanli = acikUclu || s.dogruCevap == null
                    const stil = s.dogruMu ? 'border-emerald-300 bg-emerald-100 text-emerald-800' : s.verilen || (puanli && s.puan > 0) ? 'border-red-200 bg-red-50 text-red-700' : 'border-slate-200 bg-white text-slate-400'
                    return (
                      <div key={s.soruNo} className={`rounded-md border px-1 py-1 text-center ${stil}`}
                        title={puanli ? `S${s.soruNo}: ${puanYaz(s.puan)} / ${puanYaz(s.maksPuan)}` : `S${s.soruNo}: verilen ${s.verilen ?? 'boş'}, doğru ${s.dogruCevap}`}>
                        <div className="text-[10px] opacity-70">S{s.soruNo}</div>
                        <div className="text-xs font-bold">{puanli ? puanYaz(s.puan) : (s.verilen ?? '–')}</div>
                      </div>
                    )
                  })}
                </div>
                {detay.data.ciktilar && detay.data.ciktilar.length > 0 && (
                  <div className="mt-4">
                    <div className="text-xs font-semibold text-selcuk-metin-soluk">Öğrenme çıktısı başarısı</div>
                    <div className="mt-1 space-y-1.5">
                      {detay.data.ciktilar.map((c) => (
                        <div key={c.siraNo} className="flex items-center gap-2 text-sm" title={c.aciklama}>
                          <span className="w-10 font-semibold">ÖÇ{c.siraNo}</span>
                          <div className="flex-1">{c.basari == null ? '—' : <OranCubugu yuzde={c.basari} />}</div>
                          <span className="w-24 text-right text-xs text-selcuk-metin-soluk">{puanYaz(c.alinanPuan)} / {puanYaz(c.toplamPuan)}</span>
                          <span className={`w-6 text-center text-xs font-bold ${c.basarili ? 'text-emerald-700' : 'text-red-600'}`} aria-label={c.basarili ? 'eşiğin üstünde' : 'eşiğin altında'}>{c.basarili ? '✓' : '✗'}</span>
                        </div>
                      ))}
                    </div>
                  </div>
                )}
              </>
            )}
          </div>
        )}
      </div>
    </section>
  )
}
