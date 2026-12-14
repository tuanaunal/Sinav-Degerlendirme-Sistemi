import { useRef, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { CheckCircle2, DatabaseBackup, Download, Eye, FileSpreadsheet, FileText, FileType2, Loader2, RotateCcw, ShieldCheck, Trash2, Upload, XCircle } from 'lucide-react'
import Modal from '../../components/Modal'
import { OnizlemePenceresi } from '../../components/BelgeOnizleme'
import { Uyari } from '../../components/form'
import { api, dosyaIndir, hataMesaji } from '../../lib/api'
import { bildir } from '../../lib/bildirim'

interface YedekDosyasi { ad: string; tur: 'Elle' | 'Otomatik' | 'GeriYuklemeOncesi' | 'Yuklenen'; boyut: number; tarih: string }

interface YedeklemeDurumu {
  kullanilabilir: boolean
  kullanilamamaNedeni: string | null
  otomatikAcik: boolean
  otomatikSaat: number
  saklanacakOtomatik: number
  guncelSurum: string
  yedekler: YedekDosyasi[]
}

interface DogrulamaYaniti { basarili: boolean; sonSurum: string | null; surumUyumlu: boolean; icerik: { ad: string; aciklama: string; sayi: number }[]; uyari: string | null; hata: string | null }

const turAdi: Record<YedekDosyasi['tur'], string> = { Elle: 'Elle', Otomatik: 'Otomatik', GeriYuklemeOncesi: 'Geri yükleme öncesi', Yuklenen: 'Yüklenen' }
const turRengi: Record<YedekDosyasi['tur'], string> = {
  Elle: 'bg-blue-50 text-blue-800', Otomatik: 'bg-slate-100 text-slate-700', GeriYuklemeOncesi: 'bg-amber-100 text-amber-800', Yuklenen: 'bg-purple-50 text-purple-800',
}
const boyut = (b: number) => (b > 1 << 20 ? `${(b / (1 << 20)).toLocaleString('tr-TR', { maximumFractionDigits: 1 })} MB` : `${Math.ceil(b / 1024)} KB`)
const TEYIT = 'GERİ YÜKLE'

/**
 * Yedekleme ve veri kurtarma: yedek alma, indirme, dışarıdan yükleme, doğrulama (geçici veritabanında, canlı veriye dokunmadan)
 * ve onaylı geri yükleme (önce güvenlik yedeği alınır).
 */
export default function Yedekleme() {
  const queryClient = useQueryClient()
  const dosyaGirdisi = useRef<HTMLInputElement>(null)
  const [dogrulama, setDogrulama] = useState<{ ad: string; sonuc: DogrulamaYaniti } | null>(null)
  const [indirilecek, setIndirilecek] = useState<YedekDosyasi | null>(null)
  const [geriYukle, setGeriYukle] = useState<YedekDosyasi | null>(null)
  const durum = useQuery({ queryKey: ['yedekler'], queryFn: async () => (await api.get<YedeklemeDurumu>('/yonetim/yedekler')).data })
  const tazele = () => queryClient.invalidateQueries({ queryKey: ['yedekler'] })

  const al = useMutation({
    mutationFn: async () => (await api.post<YedekDosyasi>('/yonetim/yedekler')).data,
    onSuccess: (y) => { bildir(`Yedek alındı: ${y.ad}`); tazele() },
  })
  const yukle = useMutation({
    mutationFn: async (f: File) => {
      const form = new FormData()
      form.append('dosya', f)
      return (await api.post<YedekDosyasi>('/yonetim/yedekler/yukle', form)).data
    },
    onSuccess: () => { bildir('Yedek dosyası yüklendi.'); tazele() },
  })
  const dogrula = useMutation({
    mutationFn: async (ad: string) => ({ ad, sonuc: (await api.post<DogrulamaYaniti>(`/yonetim/yedekler/${ad}/dogrula`)).data }),
    onSuccess: setDogrulama,
  })
  const sil = useMutation({
    mutationFn: async (ad: string) => { await api.delete(`/yonetim/yedekler/${ad}`) },
    onSuccess: () => { bildir('Yedek silindi.'); tazele() },
  })
  const hata = al.error ?? yukle.error ?? dogrula.error ?? sil.error

  if (durum.isLoading) return <div className="kart flex justify-center p-10"><Loader2 className="h-6 w-6 animate-spin text-selcuk-mavi" /></div>
  if (durum.isError) return <Uyari tur="hata">{hataMesaji(durum.error)}</Uyari>
  const d = durum.data!

  return (
    <div className="space-y-6">
      <div>
        <h2 className="text-xl font-bold text-selcuk-lacivert">Yedekleme ve Veri Kurtarma</h2>
        <p className="mt-1 max-w-3xl text-sm text-selcuk-metin-soluk">
          Yedek, sistemdeki bütün bilgilerin (hesaplar, dersler, sınavlar, notlar) o andaki kopyasıdır. "Doğrula" yedeğin sağlam olduğunu ve içinde ne
          olduğunu gösterir; mevcut verilere dokunmaz. "Geri Yükle" sistemi yedeğin alındığı ana döndürür; öncesinde otomatik güvenlik yedeği alınır.
        </p>
      </div>
      {!d.kullanilabilir && <Uyari tur="uyari">{d.kullanilamamaNedeni}</Uyari>}
      {hata && <Uyari tur="hata">{hataMesaji(hata)}</Uyari>}

      <section data-rehber="yonetim-yedek-islemler" className="kart flex flex-wrap items-center gap-3 p-5">
        <button className="btn-birincil" disabled={!d.kullanilabilir || al.isPending} onClick={() => al.mutate()}>
          {al.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <DatabaseBackup className="h-4 w-4" />} Şimdi Yedek Al
        </button>
        <button className="btn-ikincil" disabled={!d.kullanilabilir || yukle.isPending} onClick={() => dosyaGirdisi.current?.click()}>
          {yukle.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Upload className="h-4 w-4" />} Yedek Dosyası Yükle
        </button>
        <input ref={dosyaGirdisi} type="file" accept=".dump" className="hidden"
          onChange={(e) => { const f = e.target.files?.[0]; if (f) yukle.mutate(f); e.target.value = '' }} />
        <div className="ml-auto text-xs text-selcuk-metin-soluk">
          {d.otomatikAcik ? <>Otomatik yedek: her gün {String(d.otomatikSaat).padStart(2, '0')}:00 sonrası, son {d.saklanacakOtomatik} tanesi saklanır.</> : 'Otomatik yedek kapalı.'}
          <div>Veritabanı sürümü: <span className="font-mono">{d.guncelSurum || '—'}</span></div>
        </div>
      </section>

      <section data-rehber="yonetim-yedek-tablo" className="kart overflow-x-auto">
        {d.yedekler.length === 0 ? (
          <p className="p-5 text-sm text-selcuk-metin-soluk">Henüz yedek yok.</p>
        ) : (
          <table className="w-full min-w-[720px] text-sm">
            <thead className="text-left text-xs font-semibold text-selcuk-metin-soluk">
              <tr className="border-b border-slate-100"><th className="px-5 py-2">Yedek</th><th className="px-3 py-2">Tür</th><th className="px-3 py-2">Tarih</th><th className="px-3 py-2">Boyut</th><th className="px-3 py-2" /></tr>
            </thead>
            <tbody>
              {d.yedekler.map((y) => (
                <tr key={y.ad} className="border-b border-slate-100 last:border-0">
                  <td className="px-5 py-2.5 font-mono text-xs">{y.ad}</td>
                  <td className="px-3 py-2.5"><span className={`rounded-full px-2 py-0.5 text-[11px] font-semibold ${turRengi[y.tur]}`}>{turAdi[y.tur]}</span></td>
                  <td className="px-3 py-2.5 text-xs">{new Date(y.tarih).toLocaleString('tr-TR')}</td>
                  <td className="px-3 py-2.5 text-xs">{boyut(y.boyut)}</td>
                  <td className="px-3 py-2.5">
                    <div className="flex justify-end gap-1">
                      <button className="inline-flex items-center gap-1 rounded-lg px-2 py-1 text-xs font-semibold text-selcuk-mavi hover:bg-selcuk-mavi/10"
                        title="Yedek dosyasını veya içerik raporunu indir (PDF, Word, Excel)" onClick={() => setIndirilecek(y)}><Download className="h-3.5 w-3.5" /> İndir</button>
                      <button className="inline-flex items-center gap-1 rounded-lg px-2 py-1 text-xs font-semibold text-selcuk-mavi hover:bg-selcuk-mavi/10 disabled:opacity-40"
                        disabled={!d.kullanilabilir || dogrula.isPending} onClick={() => dogrula.mutate(y.ad)}>
                        {dogrula.isPending && dogrula.variables === y.ad ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <ShieldCheck className="h-3.5 w-3.5" />} Doğrula
                      </button>
                      <button className="inline-flex items-center gap-1 rounded-lg px-2 py-1 text-xs font-semibold text-amber-700 hover:bg-amber-50 disabled:opacity-40"
                        disabled={!d.kullanilabilir} onClick={() => setGeriYukle(y)}><RotateCcw className="h-3.5 w-3.5" /> Geri Yükle</button>
                      <button className="rounded-lg px-2 py-1 text-xs text-red-600 hover:bg-red-50" title="Yedeği sil" disabled={sil.isPending}
                        onClick={() => { if (window.confirm(`${y.ad} silinsin mi?`)) sil.mutate(y.ad) }}><Trash2 className="h-4 w-4" /></button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </section>

      {dogrulama && (
        <Modal baslik="Yedek doğrulaması" aciklama={dogrulama.ad} kapat={() => setDogrulama(null)}>
          <div className="space-y-3 text-sm">
            {dogrulama.sonuc.basarili ? (
              <Uyari tur="basari">Yedek sağlam ve geri yüklenebilir. Mevcut verilere dokunulmadı.</Uyari>
            ) : (
              <Uyari tur="hata">Yedek açılamadı: {dogrulama.sonuc.hata}</Uyari>
            )}
            {dogrulama.sonuc.basarili && (
              <>
                {dogrulama.sonuc.uyari && <Uyari tur="uyari">{dogrulama.sonuc.uyari}</Uyari>}
                <div className="flex flex-wrap items-center gap-x-2 gap-y-1">
                  {dogrulama.sonuc.surumUyumlu ? <CheckCircle2 className="h-4 w-4 shrink-0 text-emerald-600" /> : <XCircle className="h-4 w-4 shrink-0 text-amber-600" />}
                  Yedekteki sürüm: <span className="font-mono text-xs">{dogrulama.sonuc.sonSurum}</span>
                  {!dogrulama.sonuc.surumUyumlu && <span className="text-xs text-amber-700">(güncel sürümden farklı; geri yüklemeden sonra uygulama açılışta güncelleme yapar)</span>}
                </div>
                <table className="w-full text-xs">
                  <tbody>
                    {dogrulama.sonuc.icerik.map((i) => (
                      <tr key={i.ad} title={i.aciklama} className="border-t border-slate-100"><td className="py-1">{i.ad}</td><td className="py-1 text-right font-semibold">{i.sayi.toLocaleString('tr-TR')}</td></tr>
                    ))}
                  </tbody>
                </table>
              </>
            )}
          </div>
        </Modal>
      )}
      {indirilecek && <IndirmePenceresi yedek={indirilecek} raporAcik={d.kullanilabilir} kapat={() => setIndirilecek(null)} />}
      {geriYukle && <GeriYuklemePenceresi yedek={geriYukle} kapat={() => setGeriYukle(null)} tamam={tazele} />}
    </div>
  )
}

const RAPOR_BICIMLERI = [
  { bicim: 'pdf', ad: 'PDF', Ikon: FileType2 },
  { bicim: 'docx', ad: 'Word', Ikon: FileText },
  { bicim: 'xlsx', ad: 'Excel', Ikon: FileSpreadsheet },
] as const

/** İndirme seçenekleri: geri yüklemede kullanılan yedek dosyası ve okunabilir içerik raporu (PDF, Word, Excel). */
function IndirmePenceresi({ yedek, raporAcik, kapat }: { yedek: YedekDosyasi; raporAcik: boolean; kapat: () => void }) {
  const [onizleme, setOnizleme] = useState(false)
  const kok = `/yonetim/yedekler/${yedek.ad}`
  const indir = useMutation({
    mutationFn: (bicim: string) => (bicim === 'dump' ? dosyaIndir(`${kok}/indir`, yedek.ad) : dosyaIndir(`${kok}/rapor?bicim=${bicim}`, `Yedek_Icerik_Raporu.${bicim}`)),
  })
  const simge = (bicim: string, Ikon: typeof Download) =>
    indir.isPending && indir.variables === bicim ? <Loader2 className="h-4 w-4 animate-spin" /> : <Ikon className="h-4 w-4" />
  const bicimDugmeleri = RAPOR_BICIMLERI.map(({ bicim, ad, Ikon }) => (
    <button key={bicim} type="button" className="btn-ikincil" disabled={!raporAcik || indir.isPending} onClick={() => indir.mutate(bicim)}>{simge(bicim, Ikon)} {ad}</button>
  ))
  if (onizleme) return (
    <OnizlemePenceresi yol={`${kok}/rapor?bicim=pdf&onizleme=true`} ad="Yedek İçerik Raporu" kapat={() => setOnizleme(false)}
      aciklama="Belge, indirildiğinde aşağıdaki gibi görünür.">
      <div className="mt-4 flex flex-wrap justify-end gap-2">
        <button type="button" className="btn-ikincil" onClick={() => setOnizleme(false)}>Geri</button>{bicimDugmeleri}
      </div>
    </OnizlemePenceresi>
  )
  return (
    <Modal baslik="Yedeği indir" aciklama={`${new Date(yedek.tarih).toLocaleString('tr-TR')} tarihli yedek`} kapat={kapat}>
      <div className="space-y-4 text-sm">
        {indir.isError && <Uyari tur="hata">{hataMesaji(indir.error)}</Uyari>}
        <div className="rounded-xl border border-slate-200 p-4">
          <h3 className="font-bold text-selcuk-lacivert">İçerik raporu (okumak için)</h3>
          <p className="mt-1 text-xs text-selcuk-metin-soluk">Yedeğin tarihini ve içinde kaç ders, sınav ve sonuç olduğunu yazar. Öğrenci adı ve not içermez. Hazırlanması birkaç saniye sürer.</p>
          <div className="mt-3 flex flex-wrap gap-2">
            <button type="button" className="btn-ikincil" disabled={!raporAcik || indir.isPending} onClick={() => setOnizleme(true)}><Eye className="h-4 w-4" /> Önizle</button>
            {bicimDugmeleri}
          </div>
        </div>
        <div className="rounded-xl border border-slate-200 p-4">
          <h3 className="font-bold text-selcuk-lacivert">Yedek dosyası (geri yüklemek için)</h3>
          <p className="mt-1 text-xs text-selcuk-metin-soluk">Sistem yalnızca bu dosyadan geri yüklenir. Word veya Excel ile açılmaz. Bütün bilgileri içerir; güvenli bir yerde saklayın, paylaşmayın.</p>
          <button type="button" className="btn-birincil mt-3" disabled={indir.isPending} onClick={() => indir.mutate('dump')}>{simge('dump', Download)} Yedek Dosyasını İndir ({boyut(yedek.boyut)})</button>
        </div>
      </div>
    </Modal>
  )
}

function GeriYuklemePenceresi({ yedek, kapat, tamam }: { yedek: YedekDosyasi; kapat: () => void; tamam: () => void }) {
  const [teyit, setTeyit] = useState('')
  const [gerekce, setGerekce] = useState('')
  const geri = useMutation({
    mutationFn: async () => (await api.post<{ mesaj: string }>(`/yonetim/yedekler/${yedek.ad}/geri-yukle`, { teyit, gerekce })).data,
    onSuccess: (s) => { bildir(s.mesaj); tamam(); kapat() },
  })
  const alan = 'mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20'
  return (
    <Modal baslik="Veritabanı geri yüklensin mi?" aciklama={`${yedek.ad} — ${new Date(yedek.tarih).toLocaleString('tr-TR')}`} kapat={kapat}>
      <div className="space-y-3 text-sm">
        <Uyari tur="uyari">
          Veritabanı bu yedeğin anına döner; yedekten sonra yapılan <b>tüm değişiklikler</b> kaybolur. İşlemden önce mevcut hâlin güvenlik yedeği
          otomatik alınır, gerekirse ona geri dönebilirsiniz. Geri yükleme tek işlemde yapılır; hata olursa veritabanı değişmez.
        </Uyari>
        {geri.isError && <Uyari tur="hata">{hataMesaji(geri.error)}</Uyari>}
        <label className="block font-semibold">Gerekçe<textarea className={alan} rows={2} value={gerekce} onChange={(e) => setGerekce(e.target.value)}
          placeholder="ör. Hatalı toplu not yüklemesinden sonra kurtarma" /></label>
        <label className="block font-semibold">Onaylamak için <span className="font-mono">{TEYIT}</span> yazın
          <input className={alan} value={teyit} onChange={(e) => setTeyit(e.target.value)} /></label>
        <div className="flex justify-end gap-2 pt-1">
          <button className="btn-ikincil" onClick={kapat}>Vazgeç</button>
          <button className="btn bg-amber-600 px-4 text-white hover:bg-amber-700" disabled={geri.isPending || teyit.trim() !== TEYIT || gerekce.trim().length < 10}
            onClick={() => geri.mutate()}>
            {geri.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <RotateCcw className="h-4 w-4" />} Geri Yükle
          </button>
        </div>
      </div>
    </Modal>
  )
}
