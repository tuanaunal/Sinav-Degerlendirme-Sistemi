import { useEffect, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Bot, CheckCircle2, ChevronDown, KeyRound, Loader2, Play, Save, ShieldCheck, XCircle } from 'lucide-react'
import { Uyari } from '../../components/form'
import { api, hataMesaji } from '../../lib/api'
import { tarihSaat } from '../../lib/bicim'

type Saglayici = 'Deneme' | 'Gemini' | 'Claude'

interface SaglayiciDurumu {
  tur: Saglayici
  hazir: boolean
  anahtarAyari: string | null
  /** Anahtar nereden geliyor: bu ekrandan girilmiş (şifreli saklanır) veya sunucu ayarı */
  kaynak: 'Yok' | 'Ekran' | 'Sunucu'
  sonDort: string | null
  okunamiyor: boolean
}

interface YzAyarBilgisi {
  etkin: boolean
  saglayici: Saglayici
  geminiModeli: string
  claudeModeli: string
  etkinModel: string
  saglayicilar: SaglayiciDurumu[]
  guncellemeTarihi: string
}

interface YzDenemeSonucu {
  basarili: boolean
  gonderilenMetin: string
  maskelenenSayisi: number
  yanit: string | null
  model: string | null
  hata: string | null
}

interface YzCagri {
  id: number
  tarih: string
  kullaniciAdi: string
  amac: string
  saglayici: Saglayici
  istenenModel: string
  yanitModeli: string | null
  maskelenenSayisi: number
  girdiTokeni: number | null
  ciktiTokeni: number | null
  sureMs: number
  basarili: boolean
  hata: string | null
  gonderilenMetin: string
  yanitMetni: string | null
}

const saglayiciAciklamasi: Record<Saglayici, string> = {
  Deneme: 'Yerel deneme sağlayıcısı: ağa çıkmaz, anahtar gerektirmez; yapay zekâ değildir, kural tabanlı yerel sonuç üretir. Geliştirme ve test içindir.',
  Gemini: 'Google Gemini (Gemini Developer API). Ücretsiz katmanda her model için günlük istek sınırı vardır; sınır dolarsa başka bir model seçilebilir.',
  Claude: 'Anthropic Claude. Güvenlik sınıflandırıcısı reddederse yanıt sunucu tarafındaki yedek modelle üretilir.',
}

const kutu = 'w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20'

/**
 * Yapay zekâ ayarları. Yönerge: yapay zekâ yalnızca öneride bulunur; kullanılan model ve sürümü kaydedilir; gönderilen veriler
 * kimliksizleştirilir. API anahtarı buradan girilir, şifreli saklanır ve kaydedildikten sonra tamamı bir daha gösterilmez.
 */
export default function YapayZekaAyarlari() {
  const queryClient = useQueryClient()
  const ayar = useQuery({ queryKey: ['yz', 'ayarlar'], queryFn: async () => (await api.get<YzAyarBilgisi>('/yonetim/yapay-zeka/ayarlar')).data })
  const cagrilar = useQuery({ queryKey: ['yz', 'cagrilar'], queryFn: async () => (await api.get<{ toplam: number; kayitlar: YzCagri[] }>('/yonetim/yapay-zeka/cagrilar')).data })

  const [etkin, setEtkin] = useState(true)
  const [saglayici, setSaglayici] = useState<Saglayici>('Deneme')
  const [gemini, setGemini] = useState('')
  const [claude, setClaude] = useState('')
  const [denemeMetni, setDenemeMetni] = useState('')
  const [acik, setAcik] = useState<number | null>(null)

  useEffect(() => {
    if (!ayar.data) return
    setEtkin(ayar.data.etkin)
    setSaglayici(ayar.data.saglayici)
    setGemini(ayar.data.geminiModeli)
    setClaude(ayar.data.claudeModeli)
  }, [ayar.data])

  const kaydet = useMutation({
    meta: { bildirim: 'Yapay zekâ ayarları kaydedildi' },
    mutationFn: async () =>
      (await api.put<YzAyarBilgisi>('/yonetim/yapay-zeka/ayarlar', { etkin, saglayici, geminiModeli: gemini, claudeModeli: claude })).data,
    onSuccess: (d) => queryClient.setQueryData(['yz', 'ayarlar'], d),
  })

  const dene = useMutation({
    mutationFn: async () => (await api.post<YzDenemeSonucu>('/yonetim/yapay-zeka/dene', { metin: denemeMetni || null })).data,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['yz', 'cagrilar'] }),
  })

  if (ayar.isLoading) return <div className="kart flex justify-center p-10"><Loader2 className="h-6 w-6 animate-spin text-selcuk-mavi" /></div>
  if (ayar.isError || !ayar.data) return <Uyari tur="hata">{hataMesaji(ayar.error)}</Uyari>

  const durum = (t: Saglayici) => ayar.data.saglayicilar.find((s) => s.tur === t)!
  const secili = durum(saglayici)
  const degisti = etkin !== ayar.data.etkin || saglayici !== ayar.data.saglayici || gemini !== ayar.data.geminiModeli || claude !== ayar.data.claudeModeli

  return (
    <div className="space-y-5">
      <div>
        <h2 className="text-xl font-bold text-selcuk-lacivert">Yapay Zekâ</h2>
        <p className="max-w-3xl text-sm text-selcuk-metin-soluk">
          Yapay zekâ yalnızca öneride bulunur; notları kendiliğinden değiştirmez ve nihai karar öğretim elemanınındır. Gönderilen metinlerdeki
          öğrenci adı, numarası ve e-postası takma adlarla değiştirilir; her çağrı, kullanılan model ve sürümüyle kaydedilir.
        </p>
      </div>

      <section data-rehber="yonetim-yz-saglayici" className="kart p-5 sm:p-6">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <h3 className="flex items-center gap-2 font-bold"><Bot className="h-5 w-5 text-selcuk-mavi" /> Sağlayıcı</h3>
          <label className="flex items-center gap-2 text-sm font-semibold">
            <input type="checkbox" className="h-4 w-4 accent-selcuk-altin" checked={etkin} onChange={(e) => setEtkin(e.target.checked)} />
            Yapay zekâ özellikleri açık
          </label>
        </div>
        <div className="mt-4 grid grid-cols-1 gap-3 md:grid-cols-3">
          {(['Deneme', 'Gemini', 'Claude'] as const).map((t) => {
            const d = durum(t)
            return (
              <label key={t} className={`flex cursor-pointer flex-col gap-1 rounded-xl border-2 p-4 ${saglayici === t ? 'border-selcuk-altin bg-amber-50/50' : 'border-slate-200 hover:border-slate-300'}`}>
                <span className="flex items-center justify-between gap-2">
                  <span className="flex items-center gap-2 font-bold">
                    <input type="radio" name="saglayici" className="accent-selcuk-altin" checked={saglayici === t} onChange={() => setSaglayici(t)} /> {t}
                  </span>
                  {d.hazir
                    ? <span className="flex items-center gap-1 text-xs font-semibold text-emerald-700"><CheckCircle2 className="h-3.5 w-3.5" /> Hazır</span>
                    : <span className="flex items-center gap-1 text-xs font-semibold text-amber-700"><KeyRound className="h-3.5 w-3.5" /> Anahtar yok</span>}
                </span>
                <span className="text-xs text-selcuk-metin-soluk">{saglayiciAciklamasi[t]}</span>
              </label>
            )
          })}
        </div>

        <div className="mt-4 grid grid-cols-1 gap-4 md:grid-cols-2">
          <label className="text-xs font-semibold text-selcuk-metin-soluk">Gemini modeli
            <input className={`${kutu} mt-1`} value={gemini} onChange={(e) => setGemini(e.target.value)} list="gemini-modelleri" />
            <datalist id="gemini-modelleri">
              <option value="gemini-3.5-flash">Hızlı ve dengeli (önerilen)</option>
              <option value="gemini-3.5-flash-lite">En hızlı; ayrı günlük kota</option>
            </datalist>
          </label>
          <label className="text-xs font-semibold text-selcuk-metin-soluk">Claude modeli
            <input className={`${kutu} mt-1`} value={claude} onChange={(e) => setClaude(e.target.value)} />
          </label>
        </div>

        {!secili.hazir && secili.anahtarAyari && (
          <div className="mt-4">
            <Uyari tur="uyari">
              {saglayici} için API anahtarı girilmemiş. Önce aşağıdaki "API Anahtarları" bölümünden anahtarı kaydedin.
            </Uyari>
          </div>
        )}
        {kaydet.isError && <div className="mt-4"><Uyari tur="hata">{hataMesaji(kaydet.error)}</Uyari></div>}

        <div className="mt-5 flex flex-wrap items-center justify-between gap-3 border-t border-slate-100 pt-4">
          <span className="text-sm text-selcuk-metin-soluk">Şu an kullanılan: <b>{ayar.data.etkin ? `${ayar.data.saglayici} · ${ayar.data.etkinModel}` : 'Kapalı'}</b></span>
          <button className="btn-birincil" disabled={!degisti || kaydet.isPending} onClick={() => kaydet.mutate()}>
            {kaydet.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Save className="h-4 w-4" />} Kaydet
          </button>
        </div>
      </section>

      <section data-rehber="yonetim-yz-anahtar" className="kart p-5 sm:p-6">
        <h3 className="flex items-center gap-2 font-bold"><KeyRound className="h-5 w-5 text-selcuk-mavi" /> API Anahtarları</h3>
        <p className="mt-1 max-w-3xl text-sm text-selcuk-metin-soluk">
          Anahtar şifrelenerek saklanır. Kaydettikten sonra tamamı bir daha gösterilmez, yalnızca son dört karakteri görünür.
        </p>
        <div className="mt-4 grid grid-cols-1 gap-4 md:grid-cols-2">
          {(['Gemini', 'Claude'] as const).map((t) => <AnahtarKarti key={t} durum={durum(t)} kullanimda={ayar.data.etkin && ayar.data.saglayici === t} />)}
        </div>
      </section>

      <section data-rehber="yonetim-yz-test" className="kart p-5 sm:p-6">
        <h3 className="flex items-center gap-2 font-bold"><ShieldCheck className="h-5 w-5 text-selcuk-mavi" /> Bağlantı ve Kimliksizleştirme Testi</h3>
        <p className="mt-1 text-sm text-selcuk-metin-soluk">
          Kaydedilmiş ayarlarla örnek bir metin gönderilir. Metindeki öğrenci adı, numarası ve e-postanın sağlayıcıya maskelenerek gittiğini
          aşağıda görebilirsiniz. Boş bırakılırsa hazır örnek kullanılır.
        </p>
        <textarea rows={2} className={`${kutu} mt-3`} maxLength={2000} value={denemeMetni} onChange={(e) => setDenemeMetni(e.target.value)}
          placeholder="Öğrenci AYŞE DEMİR (233301001, ayse.demir@ogr.selcuk.edu.tr) 12. soruda B şıkkını işaretledi; doğru cevap D…" />
        <div className="mt-3 flex justify-end">
          <button className="btn-mavi" disabled={dene.isPending || degisti} onClick={() => dene.mutate()}>
            {dene.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Play className="h-4 w-4" />} Bağlantıyı Dene
          </button>
        </div>
        {degisti && <p className="mt-2 text-right text-xs text-selcuk-metin-soluk">Denemeden önce değişiklikleri kaydedin.</p>}
        {dene.isError && <div className="mt-3"><Uyari tur="hata">{hataMesaji(dene.error)}</Uyari></div>}
        {dene.data && (
          <div className="mt-4 grid grid-cols-1 gap-4 lg:grid-cols-2">
            <div>
              <div className="text-xs font-semibold text-selcuk-metin-soluk">Sağlayıcıya gönderilen ({dene.data.maskelenenSayisi} değer maskelendi)</div>
              <pre className="mt-1 max-h-56 overflow-auto whitespace-pre-wrap rounded-lg bg-slate-50 p-3 text-xs">{dene.data.gonderilenMetin}</pre>
            </div>
            <div>
              <div className="text-xs font-semibold text-selcuk-metin-soluk">
                {dene.data.basarili ? <>Yanıt · model: <b>{dene.data.model}</b> (kimlikler geri açıldı)</> : 'Hata'}
              </div>
              {dene.data.basarili
                ? <pre className="mt-1 max-h-56 overflow-auto whitespace-pre-wrap rounded-lg bg-emerald-50 p-3 text-xs">{dene.data.yanit}</pre>
                : <div className="mt-1"><Uyari tur="hata">{dene.data.hata}</Uyari></div>}
            </div>
          </div>
        )}
      </section>

      <section data-rehber="yonetim-yz-kayitlar" className="kart overflow-hidden">
        <h3 className="border-b border-slate-100 p-4 font-bold">Çağrı Kayıtları {cagrilar.data && <span className="text-sm font-normal text-selcuk-metin-soluk">({cagrilar.data.toplam})</span>}</h3>
        {cagrilar.data?.kayitlar.length === 0 && <p className="p-4 text-sm text-selcuk-metin-soluk">Henüz yapay zekâ çağrısı yapılmadı.</p>}
        <ul>
          {cagrilar.data?.kayitlar.map((c) => (
            <li key={c.id} className="border-b border-slate-100 last:border-b-0">
              <button className="flex w-full flex-wrap items-center gap-x-4 gap-y-1 px-4 py-3 text-left text-sm hover:bg-slate-50" onClick={() => setAcik(acik === c.id ? null : c.id)} aria-expanded={acik === c.id}>
                {c.basarili ? <CheckCircle2 className="h-4 w-4 text-emerald-600" /> : <XCircle className="h-4 w-4 text-red-600" />}
                <span className="text-xs">{tarihSaat(c.tarih)}</span>
                <span className="font-semibold">{c.amac}</span>
                <span className="text-xs text-selcuk-metin-soluk">{c.saglayici} · istenen {c.istenenModel}{c.yanitModeli && c.yanitModeli !== c.istenenModel ? ` · yanıtlayan ${c.yanitModeli}` : ''}</span>
                <span className="text-xs text-selcuk-metin-soluk">{c.maskelenenSayisi} maske · {c.sureMs} ms</span>
                <span className="ml-auto flex items-center gap-1 text-xs text-selcuk-metin-soluk">{c.kullaniciAdi}<ChevronDown className={`h-4 w-4 transition ${acik === c.id ? 'rotate-180' : ''}`} /></span>
              </button>
              {acik === c.id && (
                <div className="grid grid-cols-1 gap-3 bg-slate-50/60 px-4 pb-4 lg:grid-cols-2">
                  <div>
                    <div className="text-xs font-semibold text-selcuk-metin-soluk">Gönderilen (kimliksizleştirilmiş)</div>
                    <pre className="mt-1 max-h-56 overflow-auto whitespace-pre-wrap rounded-lg bg-white p-3 text-xs">{c.gonderilenMetin}</pre>
                  </div>
                  <div>
                    <div className="text-xs font-semibold text-selcuk-metin-soluk">
                      {c.basarili ? `Yanıt · model ${c.yanitModeli}${c.girdiTokeni != null ? ` · ${c.girdiTokeni} girdi / ${c.ciktiTokeni} çıktı tokeni` : ''}` : 'Hata'}
                    </div>
                    <pre className="mt-1 max-h-56 overflow-auto whitespace-pre-wrap rounded-lg bg-white p-3 text-xs">{c.basarili ? c.yanitMetni : c.hata}</pre>
                  </div>
                </div>
              )}
            </li>
          ))}
        </ul>
      </section>
    </div>
  )
}

const anahtarKaynagi: Record<Exclude<Saglayici, 'Deneme'>, string> = { Gemini: 'Google AI Studio', Claude: 'Claude Console' }

/** Bir sağlayıcının anahtarı: durum, yeni anahtar girişi ve silme. */
function AnahtarKarti({ durum, kullanimda }: { durum: SaglayiciDurumu; kullanimda: boolean }) {
  const queryClient = useQueryClient()
  const [anahtar, setAnahtar] = useState('')
  const [silOnay, setSilOnay] = useState(false)
  const t = durum.tur as Exclude<Saglayici, 'Deneme'>
  const yol = `/yonetim/yapay-zeka/anahtar/${t}`
  const islendi = (d: YzAyarBilgisi) => { queryClient.setQueryData(['yz', 'ayarlar'], d); setAnahtar(''); setSilOnay(false) }
  const kaydet = useMutation({
    meta: { bildirim: `${t} anahtarı kaydedildi` },
    mutationFn: async () => (await api.put<YzAyarBilgisi>(yol, { anahtar })).data,
    onSuccess: islendi,
  })
  const sil = useMutation({
    meta: { bildirim: `${t} anahtarı silindi` },
    mutationFn: async () => (await api.delete<YzAyarBilgisi>(yol)).data,
    onSuccess: islendi,
  })
  const hata = kaydet.error ?? sil.error
  return (
    <form className="rounded-xl border border-slate-200 p-4" autoComplete="off" onSubmit={(e) => { e.preventDefault(); kaydet.mutate() }}>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <b>{t}</b>
        {durum.hazir
          ? <span className="flex items-center gap-1 text-xs font-semibold text-emerald-700"><CheckCircle2 className="h-3.5 w-3.5" /> Tanımlı{durum.sonDort && <span className="font-mono">••••{durum.sonDort}</span>}</span>
          : <span className="text-xs font-semibold text-amber-700">Girilmemiş</span>}
      </div>
      <p className="mt-1 text-xs text-selcuk-metin-soluk">
        {durum.kaynak === 'Ekran' ? 'Bu ekrandan girilen anahtar kullanılıyor.'
          : durum.kaynak === 'Sunucu' ? 'Sunucu ayarındaki anahtar kullanılıyor. Buraya yeni anahtar girerseniz onun yerine geçer.'
          : `Anahtar ${anahtarKaynagi[t]} üzerinden alınır.`}
      </p>
      {durum.okunamiyor && <div className="mt-2"><Uyari tur="uyari">Daha önce girilen anahtar bu sunucuda okunamıyor. Lütfen yeniden girin.</Uyari></div>}
      <label className="mt-3 block text-xs font-semibold text-selcuk-metin-soluk">{durum.hazir ? 'Yeni anahtar' : 'API anahtarı'}
        <input type="password" autoComplete="new-password" spellCheck={false} maxLength={300} className={`${kutu} mt-1`} value={anahtar}
          onChange={(e) => setAnahtar(e.target.value)} placeholder="Anahtarı buraya yapıştırın" />
      </label>
      {hata && <div className="mt-3"><Uyari tur="hata">{hataMesaji(hata)}</Uyari></div>}
      {silOnay ? (
        <div className="mt-3 rounded-lg bg-red-50 p-3 text-sm">
          <p>Anahtar silinsin mi? Sunucu ayarında anahtar varsa o kullanılır{kullanimda && '; yoksa yapay zekâ özellikleri kapanır'}.</p>
          <div className="mt-2 flex gap-2">
            <button type="button" className="rounded-lg bg-red-600 px-3 py-1.5 text-sm font-semibold text-white hover:bg-red-700" disabled={sil.isPending} onClick={() => sil.mutate()}>Evet, Sil</button>
            <button type="button" className="btn-ikincil px-3 py-1.5 text-sm" onClick={() => setSilOnay(false)}>Vazgeç</button>
          </div>
        </div>
      ) : (
        <div className="mt-3 flex items-center justify-end gap-2">
          {(durum.kaynak === 'Ekran' || durum.okunamiyor) && <button type="button" className="px-3 py-1.5 text-sm font-semibold text-red-600 hover:underline" onClick={() => setSilOnay(true)}>Anahtarı Sil</button>}
          <button className="btn-mavi px-3 py-1.5 text-sm" disabled={!anahtar.trim() || kaydet.isPending}>
            {kaydet.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Save className="h-4 w-4" />} {durum.hazir ? 'Anahtarı Değiştir' : 'Anahtarı Kaydet'}
          </button>
        </div>
      )}
    </form>
  )
}
