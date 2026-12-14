import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { CalendarClock, CheckCircle2, ChevronDown, GitBranch, Loader2, Plus, RotateCcw, Save, Trash2, X, XCircle } from 'lucide-react'
import Modal from '../../components/Modal'
import { Uyari } from '../../components/form'
import { GerekceAlani } from '../../components/NotGecmisi'
import { api, hataMesaji } from '../../lib/api'
import { tarihSaat } from '../../lib/bicim'
import { useAuth } from '../../auth/AuthContext'
import { tanimSorgulari } from '../../lib/tanimlar'
import { gerekceGecerli } from '../../lib/notGecmisi'

interface HarfAraligi {
  harf: string
  katsayi: number
  altSinir: number
  ustSinir: number
  durum: string
}

interface KuralSurumu {
  id: number
  surumNo: number
  yururlukTarihi: string
  yururlukDonemi: string
  /** Boşsa ortak sürüm */
  fakulteId: number | null
  fakulteAdi: string | null
  /** Doluysa o bölümün kendi sürümü */
  bolumId: number | null
  bolumAdi: string | null
  /** Gecmis: yerini yenisi aldı; Yururlukte: bugün geçerli; Gelecek: henüz yürürlükte değil */
  durum: 'Gecmis' | 'Yururlukte' | 'Gelecek'
  vizeAgirligi: number
  finalAgirligi: number
  finalAltSiniri: number
  harfler: HarfAraligi[]
  aciklama: string
  olusturanAdi: string
  olusturmaTarihi: string
  dersSayisi: number
  silinebilir: boolean
  /** Öğrenme çıktısı başarı eşiği (%) */
  ciktiBasariEsigi: number
  /** Program çıktısı eşiği (%) */
  programCiktisiEsigi: number
  /** Çıktı başarısının yorumlanması için en az öğrenci sayısı */
  ciktiMinimumOgrenci: number
}

const durumRozeti: Record<KuralSurumu['durum'], { ad: string; stil: string }> = {
  Yururlukte: { ad: 'Yürürlükte', stil: 'bg-emerald-100 text-emerald-800' },
  Gelecek: { ad: 'Henüz yürürlükte değil', stil: 'bg-blue-100 text-selcuk-mavi' },
  Gecmis: { ad: 'Geçmiş', stil: 'bg-slate-100 text-slate-600' },
}

/** Sunucudaki AkademikTakvim ile aynı kural: Eylül ve sonrası yeni akademik yıl; Eylül-Ocak güz, Şubat-Ağustos bahar. */
function donemBul(tarih: string): { ad: string; anahtar: number } | null {
  const [y, a] = tarih.split('-').map(Number)
  if (!y || !a) return null
  const baslangic = a >= 9 ? y : y - 1
  const guz = a >= 9 || a === 1
  return { ad: `${baslangic}-${baslangic + 1} ${guz ? 'Güz' : 'Bahar'}`, anahtar: baslangic * 10 + (guz ? 1 : 2) }
}

const bugunMetni = () => {
  const d = new Date()
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`
}

/** Selçuk Üniversitesi Ön Lisans ve Lisans Eğitim-Öğretim ve Sınav Yönetmeliği, Madde 13 */
const YONETMELIK_ALT_SINIRLARI: Record<string, number> = { AA: 88, BA: 80, BB: 73, CB: 66, CC: 60, DC: 55, DD: 50, FF: 0 }

const harfRengi = (durum: string) =>
  durum === 'Başarılı'
    ? 'bg-emerald-50 text-emerald-800 border-emerald-200'
    : durum === 'Şartlı Geçer'
      ? 'bg-amber-50 text-amber-800 border-amber-200'
      : 'bg-red-50 text-red-700 border-red-200'

const sayiKutusu =
  'w-20 rounded-lg border border-slate-300 bg-white px-2 py-2 text-center text-sm font-semibold focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20'

type Kapsam = 'bolum' | 'fakulte' | 'ortak'

const surumSorgusu = (kapsam: Kapsam, params: { bolumId?: number; fakulteId?: number }, enabled = true) => ({
  queryKey: ['ayarlar', 'notlandirma', 'surumler', kapsam, params] as const,
  queryFn: async () => (await api.get<KuralSurumu[]>('/ayarlar/notlandirma/surumler', { params })).data,
  enabled,
})

/**
 * Notlandırma kuralları sürümleri. Kurallar yerinde değiştirilmez: bölüm başkanı bölümü için yürürlük tarihi ve gerekçe belirterek yeni
 * sürüm oluşturur; her ders kendi döneminde yürürlükte olan sürümle değerlendirilir, geçmiş dönemler etkilenmez.
 */
export default function NotlandirmaYonetmeligi() {
  const queryClient = useQueryClient()
  const { kullanici } = useAuth()
  const bolumId = kullanici?.bolumId ?? 0
  const tanimlar = useQuery(tanimSorgulari.fakulteler)
  const fakulte = tanimlar.data?.find((f) => f.bolumler.some((b) => b.id === bolumId))
  // Bölüm başkanı kendi bölümünün kurallarını düzenler. Ortak kurallar ve kuralları dekanlığın belirlediği dönemden kalan fakülte
  // sürümleri yalnızca görülür; bölümün kendi sürümü yoksa dersler onlarla değerlendirilir.
  const [kapsam, setKapsam] = useState<Kapsam>('bolum')
  const saltOkunur = kapsam !== 'bolum'
  const bolumSurumleri = useQuery(surumSorgusu('bolum', { bolumId }, bolumId > 0))
  const fakulteSurumleri = useQuery(surumSorgusu('fakulte', { fakulteId: fakulte?.id }, !!fakulte))
  const ortakSurumler = useQuery(surumSorgusu('ortak', {}))
  const surumler = { bolum: bolumSurumleri, fakulte: fakulteSurumleri, ortak: ortakSurumler }[kapsam]
  const [taslak, setTaslak] = useState<KuralSurumu | null>(null)
  const [acik, setAcik] = useState<number | null>(null)
  const [silinecek, setSilinecek] = useState<KuralSurumu | null>(null)

  if (bolumId === 0) return <Uyari tur="uyari">Hesabınız bir bölüme bağlı değil; dekanlıkla görüşün.</Uyari>
  if (surumler.isPending || ortakSurumler.isPending || tanimlar.isPending || (!!fakulte && fakulteSurumleri.isPending)) return <div className="kart flex justify-center p-10"><Loader2 className="h-6 w-6 animate-spin text-selcuk-mavi" /></div>
  if (surumler.isError || !surumler.data) return <Uyari tur="hata">{hataMesaji(surumler.error)}</Uyari>

  const liste = surumler.data
  // Bölümün kendi sürümü yoksa yeni sürüm, derslere şu anda uygulanan üst kuraldan başlar
  const gecerli = (l?: KuralSurumu[]) => l?.find((s) => s.durum === 'Yururlukte')
  const ustKural = gecerli(fakulteSurumleri.data) ?? gecerli(ortakSurumler.data) ?? ortakSurumler.data?.[ortakSurumler.data.length - 1]
  const yururlukte = gecerli(liste) ?? ustKural ?? liste[0]
  const kapsamlar: { id: Kapsam; ad: string }[] = [
    { id: 'bolum', ad: kullanici?.birim ?? 'Bölümüm' },
    ...(fakulteSurumleri.data?.length ? [{ id: 'fakulte' as const, ad: fakulte!.ad }] : []),
    { id: 'ortak', ad: 'Ortak (bütün bölümler)' },
  ]
  const kapsamAdi = kapsamlar.find((k) => k.id === kapsam)!.ad

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h2 className="text-xl font-bold text-selcuk-lacivert">Notlandırma Kuralları</h2>
          <p className="max-w-3xl text-sm text-selcuk-metin-soluk">
            Bölümünüzün derslerinde uygulanan sınav ağırlıkları, final alt sınırı ve harf aralıkları. Değişiklik, yürürlük tarihi ve gerekçesiyle yeni
            sürüm olarak kaydedilir; her ders kendi döneminde yürürlükte olan sürümle değerlendirilir, geçmiş dönemlerin sonuçları değişmez.
          </p>
        </div>
        {!taslak && !saltOkunur && yururlukte && (
          <button data-rehber="yonetim-not-yeni" className="btn-birincil" onClick={() => setTaslak(yururlukte)}><Plus className="h-4 w-4" /> Yeni Sürüm Oluştur</button>
        )}
      </div>

      {/* Kapsam seçimi: bölümün kendi kuralları ve yalnızca görülen üst kurallar */}
        <div className="kart flex flex-wrap items-center gap-3 p-4">
          <span className="text-sm font-semibold">Kapsam:</span>
          <div className="flex flex-wrap gap-2">
            {kapsamlar.map((k) => (
              <button key={k.id} className={`rounded-full px-3 py-1 text-sm font-semibold ${kapsam === k.id ? 'bg-selcuk-lacivert text-white' : 'bg-slate-100 text-selcuk-metin hover:bg-slate-200'}`}
                onClick={() => { setTaslak(null); setAcik(null); setKapsam(k.id) }}>{k.ad}</button>
            ))}
          </div>
          <p className="w-full text-xs text-selcuk-metin-soluk">
            Bölümün kendi sürümü varsa dersler onunla, yoksa {fakulteSurumleri.data?.length ? 'fakülte sürümüyle' : 'ortak kurallarla'} değerlendirilir.
            {saltOkunur && ' Bu kurallar buradan değiştirilemez; değişiklik için bölümünüzü seçip yeni sürüm oluşturun.'}
          </p>
        </div>
      {kapsam === 'bolum' && liste.length === 0 && (
        <Uyari tur="bilgi">
          Bölümünüz için ayrı bir kural sürümü yok; dersleriniz {gecerli(fakulteSurumleri.data) ? 'fakülte sürümüyle' : 'ortak kurallarla'} değerlendiriliyor. Yeni sürüm oluşturursanız
          yürürlük döneminden itibaren yalnızca bölümünüzün dersleri o sürümle değerlendirilir.
        </Uyari>
      )}

      {taslak && (
        <SurumDuzenleyici temel={taslak} bolumId={bolumId} kapsamAdi={kapsamAdi}
          enYeniDonem={Math.max(0, ...liste.map((s) => donemBul(s.yururlukTarihi.slice(0, 10))?.anahtar ?? 0))}
          kapat={() => setTaslak(null)}
          kaydedildi={async (yeni) => { setTaslak(null); setAcik(yeni.id); await queryClient.invalidateQueries({ queryKey: ['ayarlar', 'notlandirma'] }) }} />
      )}

      <section data-rehber="yonetim-not-surumler" className="kart overflow-hidden">
        <h3 className="flex items-center gap-2 border-b border-slate-100 p-4 font-bold"><GitBranch className="h-5 w-5 text-selcuk-mavi" /> Sürümler · {kapsamAdi}</h3>
        {liste.length === 0 && <p className="p-4 text-sm text-selcuk-metin-soluk">Henüz bölüme özel sürüm yok. Uygulanan kuralları görmek için yukarıdan “{ustKural?.fakulteId ? fakulte?.ad : 'Ortak (bütün bölümler)'}” kapsamını seçin.</p>}
        <ul>
          {liste.map((s) => (
            <li key={s.id} className="border-b border-slate-100 last:border-b-0">
              <button className="flex w-full flex-wrap items-center gap-x-4 gap-y-1 p-4 text-left hover:bg-slate-50" onClick={() => setAcik(acik === s.id ? null : s.id)}
                aria-expanded={acik === s.id}>
                <span className="text-base font-bold text-selcuk-lacivert">Sürüm {s.surumNo}</span>
                <span className={`rounded-full px-2.5 py-0.5 text-xs font-semibold ${durumRozeti[s.durum].stil}`}>{durumRozeti[s.durum].ad}</span>
                <span className="flex items-center gap-1 text-sm"><CalendarClock className="h-4 w-4 text-selcuk-metin-soluk" />
                  {new Date(s.yururlukTarihi).toLocaleDateString('tr-TR')} · <b>{s.yururlukDonemi}</b> döneminden itibaren</span>
                <span className="text-sm text-selcuk-metin-soluk">Vize %{s.vizeAgirligi} · Final %{s.finalAgirligi} · Alt sınır {s.finalAltSiniri} · ÖÇ eşiği %{s.ciktiBasariEsigi}</span>
                <span className="ml-auto flex items-center gap-2 text-xs text-selcuk-metin-soluk">
                  {s.dersSayisi} ders <ChevronDown className={`h-4 w-4 transition ${acik === s.id ? 'rotate-180' : ''}`} />
                </span>
              </button>
              {acik === s.id && (
                <div className="grid grid-cols-1 gap-5 bg-slate-50/60 px-4 pb-4 pt-1 lg:grid-cols-2">
                  <HarfTablosu harfler={s.harfler} />
                  <div className="space-y-2 text-sm">
                    <div><span className="text-selcuk-metin-soluk">Gerekçe / dayanak:</span> {s.aciklama}</div>
                    <div><span className="text-selcuk-metin-soluk">Oluşturan:</span> {s.olusturanAdi} · {tarihSaat(s.olusturmaTarihi)}</div>
                    <div><span className="text-selcuk-metin-soluk">Çıktı eşikleri:</span> öğrenme çıktısı %{s.ciktiBasariEsigi}, program çıktısı %{s.programCiktisiEsigi}, en az {s.ciktiMinimumOgrenci} öğrenci</div>
                    <div><span className="text-selcuk-metin-soluk">Uygulandığı ders sayısı:</span> {s.dersSayisi}</div>
                    <div className="flex flex-wrap gap-2 pt-2">
                      {!saltOkunur && <button className="btn-ikincil px-3 py-1.5 text-sm" onClick={() => setTaslak(s)}><Plus className="h-4 w-4" /> Bu sürümden yeni sürüm</button>}
                      {s.silinebilir && !saltOkunur && (
                        <button className="btn px-3 py-1.5 text-sm text-red-700 ring-1 ring-red-200 hover:bg-red-50" onClick={() => setSilinecek(s)}>
                          <Trash2 className="h-4 w-4" /> Sil
                        </button>
                      )}
                    </div>
                    {!s.silinebilir && s.surumNo !== 1 && (
                      <p className="text-xs text-selcuk-metin-soluk">Yürürlüğe girmiş sürüm silinemez; değişiklik için yeni sürüm oluşturun.</p>
                    )}
                  </div>
                </div>
              )}
            </li>
          ))}
        </ul>
      </section>

      {silinecek && <SurumSilOnayi surum={silinecek} kapat={() => setSilinecek(null)} />}
    </div>
  )
}

function HarfTablosu({ harfler, altSiniriDegistir }: { harfler: HarfAraligi[]; altSiniriDegistir?: (i: number, deger: number) => void }) {
  return (
    <table className="w-full text-sm">
      <thead>
        <tr className="text-left text-xs text-selcuk-metin-soluk">
          <th className="pb-2 font-semibold">Harf</th>
          <th className="pb-2 font-semibold">Katsayı</th>
          <th className="pb-2 font-semibold">Puan aralığı</th>
          <th className="pb-2 font-semibold">Durum</th>
        </tr>
      </thead>
      <tbody>
        {harfler.map((h, i) => (
          <tr key={h.harf} className="border-t border-slate-100">
            <td className="py-2">
              <span className={`inline-block w-10 rounded-md border py-1 text-center text-xs font-bold ${harfRengi(h.durum)}`}>{h.harf}</span>
            </td>
            <td className="py-2 font-mono">{h.katsayi.toFixed(2)}</td>
            <td className="py-2">
              <div className="flex items-center gap-2">
                {!altSiniriDegistir || i === harfler.length - 1 ? (
                  <span className={`${altSiniriDegistir ? 'w-20 text-center' : ''} font-semibold`}>{h.altSinir}</span>
                ) : (
                  <input type="number" min={0} max={100} aria-label={`${h.harf} alt sınırı`} className={sayiKutusu}
                    value={h.altSinir} onChange={(e) => altSiniriDegistir(i, Number(e.target.value))} />
                )}
                <span className="text-selcuk-metin-soluk">–</span>
                <span className="w-8 font-semibold">{h.ustSinir}</span>
              </div>
            </td>
            <td className="py-2 text-xs text-selcuk-metin-soluk">{h.durum}</td>
          </tr>
        ))}
      </tbody>
    </table>
  )
}

/** Yeni sürüm: seçilen sürümün değerleriyle başlar; yürürlük tarihi ve gerekçe zorunludur. */
function SurumDuzenleyici({ temel, bolumId, kapsamAdi, enYeniDonem, kapat, kaydedildi }: {
  temel: KuralSurumu; bolumId: number; kapsamAdi: string; enYeniDonem: number; kapat: () => void; kaydedildi: (k: KuralSurumu) => void
}) {
  const [vize, setVize] = useState(temel.vizeAgirligi)
  const [final, setFinal] = useState(temel.finalAgirligi)
  const [altSinir, setAltSinir] = useState(temel.finalAltSiniri)
  const [harfler, setHarfler] = useState<HarfAraligi[]>(temel.harfler)
  const [ciktiEsigi, setCiktiEsigi] = useState(temel.ciktiBasariEsigi)
  const [pcEsigi, setPcEsigi] = useState(temel.programCiktisiEsigi)
  const [minOgrenci, setMinOgrenci] = useState(temel.ciktiMinimumOgrenci)
  const [tarih, setTarih] = useState(bugunMetni())
  const [gerekce, setGerekce] = useState('')

  const kaydet = useMutation({
    meta: { bildirim: 'Yeni kural sürümü oluşturuldu' },
    mutationFn: async () =>
      (await api.post<KuralSurumu>('/ayarlar/notlandirma/surumler', {
        yururlukTarihi: tarih, vizeAgirligi: vize, finalAgirligi: final, finalAltSiniri: altSinir, harfler, aciklama: gerekce,
        ciktiBasariEsigi: ciktiEsigi, programCiktisiEsigi: pcEsigi, ciktiMinimumOgrenci: minOgrenci, bolumId,
      })).data,
    onSuccess: kaydedildi,
  })

  /** Bir harfin alt sınırı değişince, bir alttaki harfin üst sınırı ona göre otomatik ayarlanır. */
  const altSiniriDegistir = (i: number, deger: number) =>
    setHarfler((h) => h.map((x, j) => (j === i ? { ...x, altSinir: deger } : j === i + 1 ? { ...x, ustSinir: deger - 1 } : x)))

  const yonetmelikVarsayilanlari = () => {
    setVize(40)
    setFinal(60)
    setAltSinir(30)
    setCiktiEsigi(50)
    setPcEsigi(50)
    setMinOgrenci(5)
    setHarfler((h) =>
      h.map((x, i) => ({
        ...x,
        altSinir: YONETMELIK_ALT_SINIRLARI[x.harf] ?? x.altSinir,
        ustSinir: i === 0 ? 100 : (YONETMELIK_ALT_SINIRLARI[h[i - 1].harf] ?? x.ustSinir + 1) - 1,
      })),
    )
  }

  const toplam = vize + final
  const toplamTamam = toplam === 100
  const donem = donemBul(tarih)
  const bugun = donemBul(bugunMetni())!
  const gecmis = !!donem && donem.anahtar < bugun.anahtar

  return (
    <section className="kart border-2 border-selcuk-altin/60 p-5 sm:p-6">
      <div className="flex items-start justify-between gap-3">
        <div>
          <h3 className="text-lg font-bold text-selcuk-lacivert">Yeni Sürüm · {kapsamAdi}</h3>
          <p className="text-sm text-selcuk-metin-soluk">Sürüm {temel.surumNo} değerleriyle başlar. Kaydedilen sürüm değiştirilemez.</p>
        </div>
        <button className="rounded-lg p-1.5 text-slate-500 hover:bg-slate-100" aria-label="Vazgeç" onClick={kapat}><X className="h-5 w-5" /></button>
      </div>

      <div className="mt-4 grid grid-cols-1 gap-4 md:grid-cols-[220px_1fr]">
        <label className="block text-sm font-semibold">
          Yürürlük tarihi <span className="text-red-600">*</span>
          <input type="date" value={tarih} onChange={(e) => setTarih(e.target.value)}
            className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm font-normal focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20" />
        </label>
        <div className="self-end">
          {donem && (gecmis ? (
            <Uyari tur="hata">{donem.ad} geçmiş bir dönem. Geçmiş dönemlerin sonuçları değişmesin diye kurallar geriye dönük değiştirilemez.</Uyari>
          ) : donem.anahtar === bugun.anahtar ? (
            <Uyari tur="uyari"><b>{donem.ad}</b> (bu dönem) ve sonrasındaki dersler bu sürümle değerlendirilir; bu dönemin notları yeni kurallarla yeniden hesaplanır. Önceki dönemler etkilenmez.</Uyari>
          ) : (
            <Uyari tur="bilgi"><b>{donem.ad}</b> döneminden itibaren uygulanır. O döneme kadar mevcut kurallar geçerlidir.
              {donem.anahtar < enYeniDonem && ' Daha ileri tarihli bir sürüm de var; o sürümün yürürlük döneminden sonra o sürüm geçerli olur.'}</Uyari>
          ))}
        </div>
      </div>

      <div className="mt-5 grid grid-cols-1 gap-5 xl:grid-cols-2">
        <div className="rounded-xl border border-slate-200 p-4">
          <h4 className="font-bold">Harf Notu Aralıkları</h4>
          <p className="mt-1 text-xs text-selcuk-metin-soluk">Mutlak Değerlendirme Sistemi · harfler, katsayılar ve durumlar yönetmelikle sabittir.</p>
          <div className="mt-3"><HarfTablosu harfler={harfler} altSiniriDegistir={altSiniriDegistir} /></div>
        </div>
        <div className="rounded-xl border border-slate-200 p-4">
          <h4 className="font-bold">Sınav Ağırlıkları</h4>
          <div className="mt-4 space-y-4">
            <AgirlikSatiri ad="Vize Ağırlığı" deger={vize} degistir={setVize} />
            <AgirlikSatiri ad="Final Ağırlığı" deger={final} degistir={setFinal} />
            <AgirlikSatiri ad="Bütünleme Ağırlığı" deger={final} pasif />
          </div>
          <div className={`mt-4 flex items-center gap-2 border-t border-slate-100 pt-3 text-sm font-semibold ${toplamTamam ? 'text-emerald-600' : 'text-red-600'}`}>
            {toplamTamam ? <CheckCircle2 className="h-4 w-4" /> : <XCircle className="h-4 w-4" />} Vize + Final Toplamı: %{toplam}
          </div>
          <p className="mt-1 text-xs text-selcuk-metin-soluk">Bütünleme, final sınavının yerini alır ve aynı ağırlığa sahiptir.</p>
          <div className="mt-4 flex items-center justify-between gap-4 border-t border-slate-100 pt-3">
            <div>
              <div className="text-sm font-semibold">Final / Bütünleme Alt Sınırı</div>
              <p className="text-xs text-selcuk-metin-soluk">Bu puanın altında kalan öğrenci ortalamasına bakılmaksızın FF alır.</p>
            </div>
            <input type="number" min={0} max={100} className={sayiKutusu} value={altSinir} aria-label="Final alt sınırı" onChange={(e) => setAltSinir(Number(e.target.value))} />
          </div>
        </div>
      </div>

      <div className="mt-5 rounded-xl border border-slate-200 p-4">
        <h4 className="font-bold">Çıktı Başarı Eşikleri</h4>
        <p className="mt-1 text-xs text-selcuk-metin-soluk">Öğrenme ve program çıktısı başarısının yorumlandığı eşikler. Eşiğin altındaki çıktılar analizde işaretlenir; en az öğrenci sayısına ulaşmayan çıktılar "Yetersiz veri" sayılır.</p>
        <div className="mt-3 grid grid-cols-1 gap-4 sm:grid-cols-3">
          <EsikAlani ad="Öğrenme çıktısı eşiği" birim="%" deger={ciktiEsigi} degistir={setCiktiEsigi} min={1} max={100} />
          <EsikAlani ad="Program çıktısı eşiği" birim="%" deger={pcEsigi} degistir={setPcEsigi} min={1} max={100} />
          <EsikAlani ad="Yeterli veri için en az öğrenci" birim="öğrenci" deger={minOgrenci} degistir={setMinOgrenci} min={1} max={200} />
        </div>
      </div>

      <div className="mt-5">
        <GerekceAlani etiket="Değişikliğin gerekçesi / dayanağı" deger={gerekce} degistir={setGerekce} ornek="Ör. Senato kararı 2027/12: final alt sınırı 35'e çıkarıldı" />
      </div>
      {kaydet.isError && <div className="mt-3"><Uyari tur="hata">{hataMesaji(kaydet.error)}</Uyari></div>}

      <div className="mt-5 flex flex-wrap justify-end gap-3">
        <button className="btn-ikincil" onClick={yonetmelikVarsayilanlari}><RotateCcw className="h-4 w-4" /> Yönetmelik Varsayılanları</button>
        <button className="btn-ikincil" onClick={kapat}>Vazgeç</button>
        <button className="btn-birincil px-6" disabled={!toplamTamam || !donem || gecmis || !gerekceGecerli(gerekce) || kaydet.isPending
          || !(ciktiEsigi >= 1 && ciktiEsigi <= 100) || !(pcEsigi >= 1 && pcEsigi <= 100) || !(minOgrenci >= 1 && minOgrenci <= 200)} onClick={() => kaydet.mutate()}>
          {kaydet.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Save className="h-4 w-4" />} Sürümü Kaydet
        </button>
      </div>
    </section>
  )
}

function EsikAlani({ ad, birim, deger, degistir, min, max }: { ad: string; birim: string; deger: number; degistir: (n: number) => void; min: number; max: number }) {
  return (
    <label className="text-sm font-semibold">
      {ad}
      <span className="mt-1 flex items-center gap-2">
        <input type="number" min={min} max={max} className={sayiKutusu} value={deger} aria-label={ad} onChange={(e) => degistir(Number(e.target.value))} />
        <span className="text-xs font-normal text-selcuk-metin-soluk">{birim}</span>
      </span>
    </label>
  )
}

function SurumSilOnayi({ surum, kapat }: { surum: KuralSurumu; kapat: () => void }) {
  const queryClient = useQueryClient()
  const sil = useMutation({
    meta: { bildirim: 'Sürüm silindi' },
    mutationFn: async () => api.delete(`/ayarlar/notlandirma/surumler/${surum.id}`),
    onSuccess: async () => { await queryClient.invalidateQueries({ queryKey: ['ayarlar', 'notlandirma'] }); kapat() },
  })
  return (
    <Modal baslik={`Sürüm ${surum.surumNo} silinsin mi?`} aciklama={`${surum.yururlukDonemi} döneminden itibaren uygulanacaktı.`} kapat={kapat}>
      <div className="space-y-4">
        <p className="text-sm">Bu sürüm henüz yürürlüğe girmediği için silinebilir. Silinince o dönemden itibaren bir önceki sürüm geçerli olur.</p>
        {sil.isError && <Uyari tur="hata">{hataMesaji(sil.error)}</Uyari>}
        <div className="flex justify-end gap-2">
          <button className="btn-ikincil" onClick={kapat}>Vazgeç</button>
          <button className="btn bg-red-600 text-white hover:bg-red-700" disabled={sil.isPending} onClick={() => sil.mutate()}>
            {sil.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Trash2 className="h-4 w-4" />} Sil
          </button>
        </div>
      </div>
    </Modal>
  )
}

function AgirlikSatiri({ ad, deger, degistir, pasif }: { ad: string; deger: number; degistir?: (n: number) => void; pasif?: boolean }) {
  return (
    <div className="flex items-center justify-between gap-4">
      <span className={`text-sm font-semibold ${pasif ? 'text-selcuk-metin-soluk' : ''}`}>{ad}</span>
      <div className="flex items-center gap-2">
        <input
          type="number"
          min={0}
          max={100}
          aria-label={ad}
          className={`${sayiKutusu} ${pasif ? 'bg-slate-50 text-slate-400' : ''}`}
          value={deger}
          disabled={pasif}
          onChange={(e) => degistir?.(Number(e.target.value))}
        />
        <span className="text-selcuk-metin-soluk">%</span>
      </div>
    </div>
  )
}
