import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { CheckCircle2, ChevronDown, Clock, Loader2, RotateCcw, Send, ShieldCheck, Undo2 } from 'lucide-react'
import Modal from './Modal'
import { Uyari } from './form'
import GonderimOnayi from './GonderimOnayi'
import { api, hataMesaji } from '../lib/api'
import { raporDurumuGorunumu, type RaporDurumu } from '../lib/dersler'

interface RaporHareketi { durum: RaporDurumu; durumAdi: string; not: string | null; kullanici: string; tarih: string }
interface RaporGonderimBilgisi {
  durum: RaporDurumu
  durumAdi: string
  tarih: string | null
  hazir: boolean
  hazirDegilNedeni: string | null
  gonderebilir: boolean
  geriCekebilir: boolean
  kararVerebilir: boolean
  sonRevizyonNotu: string | null
  gecmis: RaporHareketi[]
}

type Islem = 'gonder' | 'geri-cek' | 'revizyon' | 'onayla'

const tarihYaz = (t: string) => new Date(t).toLocaleString('tr-TR', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' })

/**
 * Raporun bölüm başkanlığına gönderim kartı. Rapor oluşturulduğu anda bölüm başkanlığına açılmaz: dersin ekibi raporun
 * önizlemesini ve otomatik kontrolleri inceler, onayladığını işaretleyip gönderir; bölüm başkanı onaylar veya gerekçeyle revizyon ister. Gönderilmiş raporun içeriği kilitlidir.
 * tur: "sinav" (sınav analiz raporu) veya "donem" (dönem değerlendirme raporu).
 */
export default function RaporGonderimKarti({ tur, id, onDegisti }: { tur: 'sinav' | 'donem'; id: number; onDegisti?: () => void }) {
  const istemci = useQueryClient()
  const yol = tur === 'sinav' ? `/sinavlar/${id}/rapor-gonderimi` : `/dersler/${id}/donem-raporu-gonderimi`
  const anahtar = ['rapor-gonderimi', tur, id]
  const bilgi = useQuery({ queryKey: anahtar, queryFn: async () => (await api.get<RaporGonderimBilgisi>(yol)).data })
  const [pencere, setPencere] = useState<Islem | null>(null)
  const [not, setNot] = useState('')
  const [gecmisAcik, setGecmisAcik] = useState(false)

  const islem = useMutation({
    mutationFn: async (i: Islem) => (await api.post<RaporGonderimBilgisi>(`${yol}/${i}`, { not: not.trim() || null, incelendi: i === 'gonder' })).data,
    meta: { bildirim: 'Rapor durumu güncellendi' },
    onSuccess: (b) => {
      istemci.setQueryData(anahtar, b)
      setPencere(null)
      setNot('')
      // Ders kartları, panolar ve analiz durum bilgisini yeniler
      istemci.invalidateQueries({ queryKey: ['dersler'] })
      istemci.invalidateQueries({ queryKey: ['birim'] })
      onDegisti?.()
    },
  })

  if (bilgi.isLoading) return <div className="kart mt-5 flex justify-center p-4"><Loader2 className="h-5 w-5 animate-spin text-selcuk-mavi" /></div>
  if (bilgi.isError || !bilgi.data) return null
  const b = bilgi.data
  const g = raporDurumuGorunumu[b.durum]
  const ad = tur === 'sinav' ? 'Sınav analiz raporu' : 'Dönem değerlendirme raporu'
  const aciklama: Record<RaporDurumu, string> = {
    Taslak: `${ad} henüz taslak; bölüm başkanlığı ve dekanlık göremez. Son düzeltmelerinizi yapın, raporu inceleyip onaylayın ve gönderin.`,
    Gonderildi: `${ad} bölüm başkanlığına gönderildi ve onay bekliyor. Gönderilmiş raporun içeriği değiştirilemez; değişiklik için gönderimi geri çekin.`,
    RevizyonIstendi: `Bölüm başkanı düzeltme istedi. Gerekli değişiklikleri yapıp raporu yeniden gönderin.`,
    Onaylandi: `${ad} bölüm başkanlığınca onaylandı; resmî değerlendirme raporudur. Değişiklik için bölüm başkanının revizyon istemesi gerekir.`,
  }
  const pencereBilgisi: Record<Exclude<Islem, 'gonder'>, { baslik: string; aciklama: string; dugme: string; notEtiketi: string; zorunlu: boolean }> = {
    'geri-cek': { baslik: 'Gönderimi Geri Çek', aciklama: 'Rapor yeniden taslak olur ve bölüm başkanlığına kapanır; düzeltme yapabilirsiniz.', dugme: 'Geri Çek', notEtiketi: 'Neden (isteğe bağlı)', zorunlu: false },
    revizyon: { baslik: 'Revizyon İste', aciklama: 'Rapor öğretim elemanına geri döner; neyin düzeltilmesi gerektiğini yazın.', dugme: 'Revizyon İste', notEtiketi: 'Revizyon gerekçesi (en az 10 karakter)', zorunlu: true },
    onayla: { baslik: 'Raporu Onayla', aciklama: `${ad} resmî değerlendirme raporu olarak onaylanacak.`, dugme: 'Onayla', notEtiketi: 'Not (isteğe bağlı)', zorunlu: false },
  }

  return (
    <section data-rehber="rapor-gonderim" className="kart yazdirma-gizle mt-5 border-l-4 border-l-selcuk-altin p-5">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="min-w-0">
          <h2 className="flex flex-wrap items-center gap-2 font-bold">
            <Send className="h-5 w-5 text-selcuk-mavi" /> Bölüm Başkanlığına Gönderim
            <span className={`rounded-full px-2.5 py-0.5 text-xs font-semibold ${g.renk}`}>{g.ad}</span>
          </h2>
          <p className="mt-1 max-w-3xl text-sm text-selcuk-metin-soluk">{aciklama[b.durum]}</p>
          {b.tarih && b.durum !== 'Taslak' && <p className="mt-0.5 text-xs text-selcuk-metin-soluk">Son değişiklik: {tarihYaz(b.tarih)}</p>}
        </div>
        <div className="flex flex-wrap gap-2">
          {b.gonderebilir && (
            <button data-rehber="rapor-gonder" className="btn-birincil" onClick={() => setPencere('gonder')}>
              <Send className="h-4 w-4" /> {b.durum === 'RevizyonIstendi' ? 'İncele ve Yeniden Gönder' : 'İncele ve Gönder'}
            </button>
          )}
          {b.geriCekebilir && (
            <button className="btn-ikincil" onClick={() => setPencere('geri-cek')}><Undo2 className="h-4 w-4" /> Gönderimi Geri Çek</button>
          )}
          {b.kararVerebilir && b.durum === 'Gonderildi' && (
            <button data-rehber="rapor-onayla" className="btn bg-emerald-600 text-white hover:bg-emerald-700" onClick={() => setPencere('onayla')}>
              <ShieldCheck className="h-4 w-4" /> Onayla
            </button>
          )}
          {b.kararVerebilir && (
            <button data-rehber="rapor-revizyon" className="btn-ikincil text-amber-800" onClick={() => setPencere('revizyon')}>
              <RotateCcw className="h-4 w-4" /> Revizyon İste
            </button>
          )}
        </div>
      </div>

      {!b.hazir && b.hazirDegilNedeni && b.durum === 'Taslak' && (
        <div className="mt-3"><Uyari tur="bilgi">{b.hazirDegilNedeni}</Uyari></div>
      )}
      {b.sonRevizyonNotu && (
        <div className="mt-3"><Uyari tur="uyari"><b>Bölüm başkanının revizyon notu:</b> {b.sonRevizyonNotu}</Uyari></div>
      )}

      {b.gecmis.length > 0 && (
        <div className="mt-3">
          <button className="inline-flex items-center gap-1 text-xs font-semibold text-selcuk-mavi hover:underline" onClick={() => setGecmisAcik((a) => !a)}>
            <Clock className="h-3.5 w-3.5" /> Gönderim geçmişi ({b.gecmis.length})
            <ChevronDown className={`h-3.5 w-3.5 transition-transform ${gecmisAcik ? 'rotate-180' : ''}`} />
          </button>
          {gecmisAcik && (
            <ol className="mt-2 space-y-1.5 border-l-2 border-slate-200 pl-4">
              {b.gecmis.map((h, i) => (
                <li key={i} className="text-sm">
                  <span className={`mr-2 rounded-full px-2 py-0.5 text-[11px] font-semibold ${raporDurumuGorunumu[h.durum].renk}`}>{raporDurumuGorunumu[h.durum].kisa}</span>
                  <span className="font-semibold">{h.kullanici}</span>
                  <span className="ml-2 text-xs text-selcuk-metin-soluk">{tarihYaz(h.tarih)}</span>
                  {h.not && <div className="mt-0.5 text-xs text-selcuk-metin-soluk">“{h.not}”</div>}
                </li>
              ))}
            </ol>
          )}
        </div>
      )}

      {pencere === 'gonder' && (
        <GonderimOnayi tur={tur} id={id} yol={yol} raporAdi={ad} not={not} setNot={setNot} gonderiliyor={islem.isPending}
          hata={islem.isError ? hataMesaji(islem.error) : null} gonder={() => islem.mutate('gonder')} kapat={() => { setPencere(null); islem.reset() }} />
      )}

      {pencere && pencere !== 'gonder' && (
        <Modal baslik={pencereBilgisi[pencere].baslik} aciklama={pencereBilgisi[pencere].aciklama} kapat={() => { setPencere(null); islem.reset() }}>
          <label className="block text-sm font-semibold">
            {pencereBilgisi[pencere].notEtiketi}
            <textarea rows={3} value={not} onChange={(e) => setNot(e.target.value)} maxLength={1000}
              className="mt-1.5 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm font-normal focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20" />
          </label>
          {islem.isError && <div className="mt-3"><Uyari tur="hata">{hataMesaji(islem.error)}</Uyari></div>}
          <div className="mt-4 flex justify-end gap-2">
            <button className="btn-ikincil" onClick={() => { setPencere(null); islem.reset() }}>Vazgeç</button>
            <button className="btn-birincil" disabled={islem.isPending || (pencereBilgisi[pencere].zorunlu && not.trim().length < 10)}
              onClick={() => islem.mutate(pencere)}>
              {islem.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <CheckCircle2 className="h-4 w-4" />} {pencereBilgisi[pencere].dugme}
            </button>
          </div>
        </Modal>
      )}
    </section>
  )
}
