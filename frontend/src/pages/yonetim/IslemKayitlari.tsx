import { useState, type ReactNode } from 'react'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { ArrowRight, ChevronLeft, ChevronRight, Loader2, Lock, Search, XCircle } from 'lucide-react'
import RaporIndir from '../../components/RaporIndir'
import { Uyari } from '../../components/form'
import { useAuth } from '../../auth/AuthContext'
import { api, hataMesaji } from '../../lib/api'

type Kategori = 'Oturum' | 'Kullanici' | 'Kurum' | 'Ayar' | 'Ders' | 'Sinav' | 'Not' | 'Sistem'

interface IslemKaydi {
  id: number
  tarih: string
  kullaniciAdi: string
  kullaniciId: number | null
  kategori: Kategori
  islem: string
  hedef: string | null
  dersId: number | null
  sinavId: number | null
  ayrinti: string | null
  basarili: boolean
  ipAdresi: string | null
  /** Değişikliğin önceki ve yeni değeri (değişiklik kaydı değilse null) */
  onceki: string | null
  yeni: string | null
}

interface Sayfa {
  toplam: number
  sayfa: number
  sayfaBoyutu: number
  kayitlar: IslemKaydi[]
  /** Kullanıcının hangi kayıtları gördüğü (İşlem Geçmişi ekranı) */
  kapsam: string | null
}

interface Ozellikler {
  /** Kayıtların okunduğu uç (Sistem Yönetimi veya İşlem Geçmişi) */
  uc?: string
  baslik?: string
  aciklama?: ReactNode
  /** Yalnızca bu dersin kayıtları */
  dersId?: number
  /** Rehber hedeflerinin ön eki */
  rehber?: string
}

const kategoriler: { deger: Kategori; ad: string; renk: string }[] = [
  { deger: 'Oturum', ad: 'Oturum', renk: 'bg-slate-100 text-slate-700' },
  { deger: 'Kullanici', ad: 'Kullanıcı', renk: 'bg-purple-100 text-purple-800' },
  { deger: 'Kurum', ad: 'Kurum', renk: 'bg-indigo-100 text-indigo-800' },
  { deger: 'Ayar', ad: 'Ayar', renk: 'bg-amber-100 text-amber-800' },
  { deger: 'Ders', ad: 'Ders', renk: 'bg-sky-100 text-sky-800' },
  { deger: 'Sinav', ad: 'Sınav', renk: 'bg-emerald-100 text-emerald-800' },
  { deger: 'Not', ad: 'Not', renk: 'bg-rose-100 text-rose-800' },
  { deger: 'Sistem', ad: 'Sistem', renk: 'bg-zinc-200 text-zinc-800' },
]
const kategoriBilgisi = Object.fromEntries(kategoriler.map((k) => [k.deger, k])) as Record<Kategori, (typeof kategoriler)[number]>

const kutu =
  'rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20'

const tarihMetni = (s: string) =>
  new Date(s).toLocaleString('tr-TR', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit', second: '2-digit' })

/**
 * İşlem Kayıtları (audit log): kimin, ne zaman, neyi değiştirdiği. Kayıtlar yalnızca okunur; hiçbir ekrandan
 * düzenlenemez veya silinemez.
 */
export default function IslemKayitlari({
  uc = '/yonetim/islem-kayitlari',
  baslik = 'İşlem Kayıtları',
  aciklama,
  dersId,
  rehber = 'yonetim-islem',
}: Ozellikler = {}) {
  // Bilgi işlem ders, sınav ve not kayıtlarını görmez; bunlar fakültenin iç işleyişidir
  const { yoneticiMi } = useAuth()
  const gorunenKategoriler = yoneticiMi ? kategoriler.filter((k) => k.deger !== 'Ders' && k.deger !== 'Sinav' && k.deger !== 'Not') : kategoriler
  const metin = aciklama ?? (yoneticiMi
    ? 'Sistemde kimin, ne zaman, ne yaptığı: girişler ve başarısız giriş denemeleri, hesap işlemleri, kurum ve ayar değişiklikleri, yedekleme. Ders, sınav ve not kayıtlarını fakültenin dekanlığı görür.'
    : 'Fakültenizde kimin, ne zaman, neyi değiştirdiği: girişler, hesap işlemleri, bölüm ve kural değişiklikleri, sınav girişi, eşleştirme ve not düzeltmeleri.')
  const [filtre, setFiltre] = useState({ kategori: '', arama: '', baslangic: '', bitis: '', basarisiz: false, degisiklik: false })
  const [aramaKutusu, setAramaKutusu] = useState('')
  const [sayfa, setSayfa] = useState(1)
  const [acik, setAcik] = useState<number | null>(null)
  const [indirHata, setIndirHata] = useState<string | null>(null)

  const parametreler = () => {
    const p = new URLSearchParams()
    if (filtre.kategori) p.set('kategori', filtre.kategori)
    if (filtre.arama) p.set('arama', filtre.arama)
    if (filtre.baslangic) p.set('baslangic', filtre.baslangic)
    if (filtre.bitis) p.set('bitis', filtre.bitis)
    if (filtre.basarisiz) p.set('basarisiz', 'true')
    if (filtre.degisiklik) p.set('sadeceDegisiklik', 'true')
    if (dersId) p.set('dersId', String(dersId))
    return p
  }

  const veri = useQuery({
    queryKey: ['islem-kayitlari', uc, dersId, filtre, sayfa],
    queryFn: async () => {
      const p = parametreler()
      p.set('sayfa', String(sayfa))
      return (await api.get<Sayfa>(`${uc}?${p}`)).data
    },
    placeholderData: keepPreviousData,
  })

  const degistir = (yeni: Partial<typeof filtre>) => {
    setSayfa(1)
    setFiltre((f) => ({ ...f, ...yeni }))
  }
  const sayfaSayisi = veri.data ? Math.max(1, Math.ceil(veri.data.toplam / veri.data.sayfaBoyutu)) : 1

  return (
    <div className="space-y-5">
      <div className="kart p-5 sm:p-6">
        <div className="flex flex-wrap items-start justify-between gap-3">
          <div>
            <h2 className="text-lg font-bold text-selcuk-lacivert">{baslik}</h2>
            <p className="mt-1 max-w-3xl text-sm text-selcuk-metin-soluk">{metin}</p>
            {veri.data?.kapsam && (
              <p data-rehber={`${rehber}-kapsam`} className="mt-2 max-w-3xl rounded-lg bg-blue-50 px-3 py-2 text-xs text-blue-900">
                <b>Gördüğünüz kayıtlar:</b> {veri.data.kapsam}.
              </p>
            )}
            <p className="mt-2 inline-flex items-center gap-1.5 text-xs font-semibold text-selcuk-metin-soluk">
              <Lock className="h-3.5 w-3.5" /> Kayıtlar değiştirilemez ve silinemez; şifreler hiçbir kayda yazılmaz.
            </p>
          </div>
          <RaporIndir rehber={`${rehber}-excel`} yol={`${uc}/rapor?${parametreler()}`} etiket="Kayıtları İndir" dosyaAdi="Islem_Kayitlari" belgeAdi="İşlem Kayıtları" onHata={setIndirHata}
            title="Süzülen kayıtlar (PDF, Word, Excel). PDF ve Word en yeni 1.000 kaydı içerir." />
        </div>
        {indirHata && <div className="mt-3"><Uyari tur="hata">{indirHata}</Uyari></div>}

        <div data-rehber={`${rehber}-filtre`} className="mt-4 flex flex-wrap items-end gap-3">
          <form className="relative min-w-[220px] flex-1" onSubmit={(e) => { e.preventDefault(); degistir({ arama: aramaKutusu.trim() }) }}>
            <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
            <input className={`${kutu} w-full pl-9`} placeholder="Kullanıcı, işlem, ders veya ayrıntı ara (Enter)" value={aramaKutusu}
              onChange={(e) => setAramaKutusu(e.target.value)} onBlur={() => aramaKutusu.trim() !== filtre.arama && degistir({ arama: aramaKutusu.trim() })}
              aria-label="Kayıtlarda ara" />
          </form>
          <label className="text-xs font-semibold text-selcuk-metin-soluk">
            Kategori
            <select className={`${kutu} mt-1 block`} value={filtre.kategori} onChange={(e) => degistir({ kategori: e.target.value })}>
              <option value="">Tümü</option>
              {gorunenKategoriler.map((k) => <option key={k.deger} value={k.deger}>{k.ad}</option>)}
            </select>
          </label>
          <label className="text-xs font-semibold text-selcuk-metin-soluk">
            Başlangıç
            <input type="date" className={`${kutu} mt-1 block`} value={filtre.baslangic} onChange={(e) => degistir({ baslangic: e.target.value })} />
          </label>
          <label className="text-xs font-semibold text-selcuk-metin-soluk">
            Bitiş
            <input type="date" className={`${kutu} mt-1 block`} value={filtre.bitis} onChange={(e) => degistir({ bitis: e.target.value })} />
          </label>
          <label className="flex items-center gap-2 pb-2 text-sm">
            <input type="checkbox" className="h-4 w-4 accent-selcuk-mavi" checked={filtre.basarisiz} onChange={(e) => degistir({ basarisiz: e.target.checked })} />
            Yalnızca başarısız
          </label>
          <label className="flex items-center gap-2 pb-2 text-sm" title="Önceki ve yeni değeri kayıtlı olan işlemler (puan, anahtar, plan, ekip, rapor durumu…)">
            <input type="checkbox" className="h-4 w-4 accent-selcuk-mavi" checked={filtre.degisiklik} onChange={(e) => degistir({ degisiklik: e.target.checked })} />
            Yalnızca değişiklikler
          </label>
        </div>
      </div>

      <div className="kart overflow-hidden">
        {veri.isError && <div className="p-4"><Uyari tur="hata">{hataMesaji(veri.error)}</Uyari></div>}
        <div data-rehber={`${rehber}-tablo`} className="overflow-x-auto">
          <table className="w-full min-w-[860px] text-sm">
            <thead className="border-b border-slate-200 bg-slate-50 text-left text-xs font-semibold text-selcuk-metin-soluk">
              <tr>
                <th className="px-4 py-2.5">Tarih</th>
                <th className="px-3 py-2.5">Kullanıcı</th>
                <th className="px-3 py-2.5">Kategori</th>
                <th className="px-3 py-2.5">İşlem</th>
                <th className="px-3 py-2.5">Hedef</th>
                <th className="px-3 py-2.5">Ayrıntı</th>
              </tr>
            </thead>
            <tbody>
              {veri.isLoading && (
                <tr><td colSpan={6} className="py-10 text-center"><Loader2 className="mx-auto h-5 w-5 animate-spin text-selcuk-mavi" /></td></tr>
              )}
              {veri.data?.kayitlar.map((k) => (
                <tr key={k.id} className={`border-b border-slate-100 align-top last:border-0 ${k.basarili ? '' : 'bg-red-50/60'}`}>
                  <td className="whitespace-nowrap px-4 py-2.5 font-mono text-xs text-selcuk-metin-soluk">{tarihMetni(k.tarih)}</td>
                  <td className="px-3 py-2.5">
                    <div className="whitespace-nowrap font-medium">{k.kullaniciAdi}</div>
                    {k.ipAdresi && <div className="font-mono text-[11px] text-selcuk-metin-soluk">{k.ipAdresi}</div>}
                  </td>
                  <td className="px-3 py-2.5">
                    <span className={`whitespace-nowrap rounded-full px-2 py-0.5 text-[11px] font-semibold ${kategoriBilgisi[k.kategori]?.renk}`}>
                      {kategoriBilgisi[k.kategori]?.ad ?? k.kategori}
                    </span>
                  </td>
                  <td className="px-3 py-2.5">
                    <span className={`inline-flex items-center gap-1 font-medium ${k.basarili ? '' : 'text-red-700'}`}>
                      {!k.basarili && <XCircle className="h-3.5 w-3.5" />} {k.islem}
                    </span>
                  </td>
                  <td className="px-3 py-2.5 text-xs">{k.hedef ?? <span className="text-slate-400">—</span>}</td>
                  <td className="max-w-[380px] px-3 py-2.5 text-xs text-selcuk-metin-soluk">
                    {(k.onceki !== null || k.yeni !== null) && (
                      <div className={`mb-1 flex items-start gap-1.5 ${acik === k.id ? '' : 'line-clamp-3'}`} title="Önceki değer → yeni değer">
                        <span className="rounded bg-red-50 px-1.5 py-0.5 text-red-800 line-through decoration-red-300">{k.onceki ?? '—'}</span>
                        <ArrowRight className="mt-0.5 h-3.5 w-3.5 shrink-0 text-slate-400" />
                        <span className="rounded bg-emerald-50 px-1.5 py-0.5 font-medium text-emerald-800">{k.yeni ?? '—'}</span>
                      </div>
                    )}
                    {k.ayrinti ? (
                      <button className={`text-left ${acik === k.id ? '' : 'line-clamp-2'}`} onClick={() => setAcik((a) => (a === k.id ? null : k.id))}
                        title={acik === k.id ? 'Kısalt' : 'Tamamını göster'}>
                        {k.ayrinti}
                      </button>
                    ) : k.onceki === null && k.yeni === null && <span className="text-slate-400">—</span>}
                  </td>
                </tr>
              ))}
              {veri.data && veri.data.kayitlar.length === 0 && (
                <tr><td colSpan={6} className="py-10 text-center text-sm text-selcuk-metin-soluk">Filtreye uyan kayıt yok.</td></tr>
              )}
            </tbody>
          </table>
        </div>
        {veri.data && veri.data.toplam > 0 && (
          <div className="flex items-center justify-between gap-3 border-t border-slate-100 px-4 py-3 text-sm">
            <span className="text-selcuk-metin-soluk">
              {veri.data.toplam} kayıt · Sayfa {veri.data.sayfa} / {sayfaSayisi}
            </span>
            <div className="flex gap-2">
              <button className="btn-ikincil px-3 py-1.5" disabled={sayfa <= 1} onClick={() => setSayfa((s) => s - 1)}>
                <ChevronLeft className="h-4 w-4" /> Önceki
              </button>
              <button className="btn-ikincil px-3 py-1.5" disabled={sayfa >= sayfaSayisi} onClick={() => setSayfa((s) => s + 1)}>
                Sonraki <ChevronRight className="h-4 w-4" />
              </button>
            </div>
          </div>
        )}
      </div>
    </div>
  )
}
