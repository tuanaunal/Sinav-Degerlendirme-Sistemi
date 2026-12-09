import { useState } from 'react'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { Bug, ChevronLeft, ChevronRight, Loader2, Lock, Search } from 'lucide-react'
import Modal from '../../components/Modal'
import { Uyari } from '../../components/form'
import { api, hataMesaji } from '../../lib/api'

interface HataKaydi {
  id: number
  kod: string
  tarih: string
  yontem: string
  yol: string
  durumKodu: number
  kullaniciId: number | null
  kullaniciAdi: string
  hataTuru: string
  mesaj: string
  izKimligi: string | null
}

interface Sayfa {
  toplam: number
  sayfa: number
  sayfaBoyutu: number
  kayitlar: HataKaydi[]
}

const kutu =
  'rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20'

const tarihMetni = (s: string) =>
  new Date(s).toLocaleString('tr-TR', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit', second: '2-digit' })

/**
 * Hata Kayıtları: sistemde beklenmeyen bir hata oluştuğunda yazılan kayıtlar. Kullanıcıya hata kodu (ör. H12) gösterilir; kullanıcı
 * bu kodu iletirse kayıt kodla aranır. Yönetici tüm kayıtları, dekanlık kendi fakültesindeki hesapların hatalarını görür.
 */
export default function HataKayitlari() {
  const [filtre, setFiltre] = useState({ arama: '', baslangic: '', bitis: '' })
  const [aramaKutusu, setAramaKutusu] = useState('')
  const [sayfa, setSayfa] = useState(1)
  const [secilen, setSecilen] = useState<HataKaydi | null>(null)

  const veri = useQuery({
    queryKey: ['yonetim', 'hata-kayitlari', filtre, sayfa],
    queryFn: async () => {
      const p = new URLSearchParams()
      if (filtre.arama) p.set('arama', filtre.arama)
      if (filtre.baslangic) p.set('baslangic', filtre.baslangic)
      if (filtre.bitis) p.set('bitis', filtre.bitis)
      p.set('sayfa', String(sayfa))
      return (await api.get<Sayfa>(`/yonetim/hata-kayitlari?${p}`)).data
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
        <h2 className="text-lg font-bold text-selcuk-lacivert">Hata Kayıtları</h2>
        <p className="mt-1 max-w-3xl text-sm text-selcuk-metin-soluk">
          Bir işlem sırasında beklenmeyen bir hata oluştuğunda kullanıcıya <b>hata kodu</b> (ör. H12) gösterilir ve hata buraya yazılır.
          Kullanıcı kodu iletirse arama kutusuna yazarak kaydı bulabilirsiniz. Kayıtta hatanın zamanı, kimin hangi işlemi yaparken
          karşılaştığı ve teknik ayrıntısı bulunur.
        </p>
        <p className="mt-2 inline-flex items-center gap-1.5 text-xs font-semibold text-selcuk-metin-soluk">
          <Lock className="h-3.5 w-3.5" /> Kayıtlar yalnızca okunur; şifre, token ve gönderilen form içeriği kaydedilmez.
        </p>

        <div className="mt-4 flex flex-wrap items-end gap-3">
          <form className="relative min-w-[220px] flex-1" onSubmit={(e) => { e.preventDefault(); degistir({ arama: aramaKutusu.trim() }) }}>
            <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
            <input className={`${kutu} w-full pl-9`} placeholder="Hata kodu (H12), mesaj, adres veya kullanıcı ara (Enter)" value={aramaKutusu}
              onChange={(e) => setAramaKutusu(e.target.value)} onBlur={() => aramaKutusu.trim() !== filtre.arama && degistir({ arama: aramaKutusu.trim() })}
              aria-label="Hata kayıtlarında ara" />
          </form>
          <label className="text-xs font-semibold text-selcuk-metin-soluk">
            Başlangıç
            <input type="date" className={`${kutu} mt-1 block`} value={filtre.baslangic} onChange={(e) => degistir({ baslangic: e.target.value })} />
          </label>
          <label className="text-xs font-semibold text-selcuk-metin-soluk">
            Bitiş
            <input type="date" className={`${kutu} mt-1 block`} value={filtre.bitis} onChange={(e) => degistir({ bitis: e.target.value })} />
          </label>
        </div>
      </div>

      <div className="kart overflow-hidden">
        {veri.isError && <div className="p-4"><Uyari tur="hata">{hataMesaji(veri.error)}</Uyari></div>}
        <div data-rehber="yonetim-hata-tablo" className="overflow-x-auto">
          <table className="w-full min-w-[760px] text-sm">
            <thead className="border-b border-slate-200 bg-slate-50 text-left text-xs font-semibold text-selcuk-metin-soluk">
              <tr>
                <th className="px-4 py-2.5">Kod</th>
                <th className="px-3 py-2.5">Tarih</th>
                <th className="px-3 py-2.5">Kullanıcı</th>
                <th className="px-3 py-2.5">İşlem</th>
                <th className="px-3 py-2.5">Hata</th>
              </tr>
            </thead>
            <tbody>
              {veri.isLoading && (
                <tr><td colSpan={5} className="py-10 text-center"><Loader2 className="mx-auto h-5 w-5 animate-spin text-selcuk-mavi" /></td></tr>
              )}
              {veri.data?.kayitlar.map((k) => (
                <tr key={k.id} className="cursor-pointer border-b border-slate-100 align-top last:border-0 hover:bg-slate-50" onClick={() => setSecilen(k)}>
                  <td className="px-4 py-2.5">
                    <span className="rounded-full bg-red-100 px-2 py-0.5 font-mono text-[11px] font-bold text-red-800">{k.kod}</span>
                  </td>
                  <td className="whitespace-nowrap px-3 py-2.5 font-mono text-xs text-selcuk-metin-soluk">{tarihMetni(k.tarih)}</td>
                  <td className="whitespace-nowrap px-3 py-2.5 font-medium">{k.kullaniciAdi}</td>
                  <td className="px-3 py-2.5 font-mono text-xs">{k.yontem} {k.yol}</td>
                  <td className="max-w-[340px] px-3 py-2.5 text-xs">
                    <div className="font-semibold text-red-700">{k.hataTuru}</div>
                    <div className="line-clamp-2 text-selcuk-metin-soluk">{k.mesaj}</div>
                  </td>
                </tr>
              ))}
              {veri.data && veri.data.kayitlar.length === 0 && (
                <tr><td colSpan={5} className="py-10 text-center text-sm text-selcuk-metin-soluk">
                  {filtre.arama || filtre.baslangic || filtre.bitis ? 'Filtreye uyan hata kaydı yok.' : 'Henüz hata kaydı yok.'}
                </td></tr>
              )}
            </tbody>
          </table>
        </div>
        {veri.data && veri.data.toplam > 0 && (
          <div className="flex items-center justify-between gap-3 border-t border-slate-100 px-4 py-3 text-sm">
            <span className="text-selcuk-metin-soluk">{veri.data.toplam} kayıt · Sayfa {veri.data.sayfa} / {sayfaSayisi}</span>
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

      {secilen && <HataAyrintisi kayit={secilen} kapat={() => setSecilen(null)} />}
    </div>
  )
}

function HataAyrintisi({ kayit, kapat }: { kayit: HataKaydi; kapat: () => void }) {
  const ayrinti = useQuery({
    queryKey: ['yonetim', 'hata-kayitlari', 'ayrinti', kayit.id],
    queryFn: async () => (await api.get<{ kayit: HataKaydi; ayrinti: string | null }>(`/yonetim/hata-kayitlari/${kayit.id}`)).data,
  })
  const satirlar: [string, string][] = [
    ['Zaman', tarihMetni(kayit.tarih)],
    ['Kullanıcı', kayit.kullaniciAdi],
    ['İşlem', `${kayit.yontem} ${kayit.yol}`],
    ['Durum kodu', String(kayit.durumKodu)],
    ['Hata türü', kayit.hataTuru],
    ['İz kimliği', kayit.izKimligi ?? '—'],
  ]
  return (
    <Modal baslik={`Hata ${kayit.kod}`} aciklama={kayit.mesaj} kapat={kapat}>
      <dl className="grid grid-cols-[120px_1fr] gap-x-3 gap-y-1.5 text-sm">
        {satirlar.map(([ad, deger]) => (
          <div key={ad} className="contents">
            <dt className="text-selcuk-metin-soluk">{ad}</dt>
            <dd className="break-all font-medium">{deger}</dd>
          </div>
        ))}
      </dl>
      <h3 className="mt-4 flex items-center gap-1.5 text-sm font-bold"><Bug className="h-4 w-4 text-red-600" /> Teknik ayrıntı</h3>
      {ayrinti.isLoading ? (
        <div className="flex justify-center p-6"><Loader2 className="h-5 w-5 animate-spin text-selcuk-mavi" /></div>
      ) : ayrinti.isError ? (
        <Uyari tur="hata">{hataMesaji(ayrinti.error)}</Uyari>
      ) : (
        <pre className="mt-2 max-h-72 overflow-auto whitespace-pre-wrap break-all rounded-lg bg-slate-900 p-3 font-mono text-[11px] leading-relaxed text-slate-100">
          {ayrinti.data?.ayrinti ?? 'Ayrıntı yok.'}
        </pre>
      )}
      <div className="mt-4 flex justify-end">
        <button className="btn-ikincil" onClick={kapat}>Kapat</button>
      </div>
    </Modal>
  )
}
