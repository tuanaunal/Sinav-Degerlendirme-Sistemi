import { useState } from 'react'
import { Link } from 'react-router-dom'
import { useMutation, useQuery } from '@tanstack/react-query'
import { Download, EyeOff, Loader2, Search, ShieldCheck, UserX } from 'lucide-react'
import Modal from '../../components/Modal'
import { Uyari } from '../../components/form'
import { api, dosyaIndir, hataMesaji } from '../../lib/api'
import { bildir } from '../../lib/bildirim'

interface OgrenciKvkkBilgisi {
  id: number
  ogrenciNo: string
  adSoyad: string
  anonim: boolean
  sinavSayisi: number
  bilesenNotuSayisi: number
  notDegisikligiSayisi: number
  dersler: string[]
}

interface AnonimlestirmeOnizleme { yil: number; ogrenciSayisi: number; arsivDonemleri: string[] }

const alan = 'w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20'

/**
 * KVKK araçları: öğrencinin kişisel veri dökümü (bilgi talebi), tek öğrenci anonimleştirme (silme talebi) ve saklama süresi dolan
 * arşiv öğrencilerinin toplu anonimleştirilmesi. Anonimleştirme geri alınamaz; puanlar istatistikler için kalır.
 */
export default function KvkkAraclari() {
  const [arama, setArama] = useState('')
  const [no, setNo] = useState<string | null>(null)
  const [anonim, setAnonim] = useState(false)
  const [yil, setYil] = useState(4)
  const [toplu, setToplu] = useState(false)
  const ogrenci = useQuery({
    queryKey: ['kvkk', 'ogrenci', no],
    queryFn: async () => (await api.get<OgrenciKvkkBilgisi>(`/yonetim/kvkk/ogrenciler/${encodeURIComponent(no!)}`)).data,
    enabled: !!no,
    retry: false,
  })
  const onizleme = useQuery({
    queryKey: ['kvkk', 'onizleme', yil],
    queryFn: async () => (await api.get<AnonimlestirmeOnizleme>('/yonetim/kvkk/anonimlestirme-onizleme', { params: { yil } })).data,
  })
  const o = ogrenci.data

  return (
    <div className="space-y-6">
      <div>
        <h2 className="flex items-center gap-2 text-xl font-bold text-selcuk-lacivert"><ShieldCheck className="h-5 w-5" /> KVKK Araçları</h2>
        <p className="mt-1 max-w-3xl text-sm text-selcuk-metin-soluk">
          Fakültenizde kaydı olan öğrencilerin kişisel verilerine ilişkin talepler burada karşılanır. Tüm işlemler işlem kaydına yazılır (kayda öğrencinin maskeli numarası yazılır).
          İşlenen veriler ve amaçlar <Link to="/kvkk" className="font-semibold text-selcuk-mavi hover:underline">aydınlatma metninde</Link> yer alır.
        </p>
      </div>

      <section data-rehber="yonetim-kvkk-ogrenci" className="kart space-y-4 p-5 sm:p-6">
        <h3 className="font-bold">Öğrenci bilgi ve silme talebi</h3>
        <form className="flex max-w-md gap-2" onSubmit={(e) => { e.preventDefault(); if (arama.trim()) setNo(arama.trim()) }}>
          <input className={alan} placeholder="Öğrenci numarası" value={arama} onChange={(e) => setArama(e.target.value)} />
          <button className="btn-mavi" type="submit"><Search className="h-4 w-4" /> Bul</button>
        </form>
        {ogrenci.isLoading && no && <Loader2 className="h-5 w-5 animate-spin text-selcuk-mavi" />}
        {ogrenci.isError && <Uyari tur="hata">{hataMesaji(ogrenci.error)}</Uyari>}
        {o && (
          <div className="rounded-xl border border-slate-200 p-4">
            <div className="flex flex-wrap items-start justify-between gap-3">
              <div>
                <div className="font-semibold">{o.adSoyad} <span className="font-mono text-sm text-selcuk-metin-soluk">{o.ogrenciNo}</span></div>
                <div className="mt-1 text-xs text-selcuk-metin-soluk">
                  {o.sinavSayisi} sınav sonucu · {o.bilesenNotuSayisi} bileşen notu · {o.notDegisikligiSayisi} not değişikliği kaydı
                </div>
                {o.dersler.length > 0 && <div className="mt-1 text-xs text-selcuk-metin-soluk">Dersler: {o.dersler.join(', ')}</div>}
                {o.anonim && <span className="mt-2 inline-flex items-center gap-1 rounded-full bg-slate-100 px-2 py-0.5 text-xs font-semibold"><EyeOff className="h-3 w-3" /> Anonimleştirilmiş</span>}
              </div>
              <div className="flex flex-wrap gap-2">
                <button className="btn-ikincil" onClick={() => dosyaIndir(`/yonetim/kvkk/ogrenciler/${encodeURIComponent(o.ogrenciNo)}/dokum`, `Kisisel_Veri_Dokumu_${o.ogrenciNo}.xlsx`)}>
                  <Download className="h-4 w-4" /> Veri Dökümü (Excel)
                </button>
                {!o.anonim && <button className="btn bg-red-600 px-4 text-white hover:bg-red-700" onClick={() => setAnonim(true)}><UserX className="h-4 w-4" /> Anonimleştir</button>}
              </div>
            </div>
          </div>
        )}
      </section>

      <section data-rehber="yonetim-kvkk-saklama" className="kart space-y-3 p-5 sm:p-6">
        <h3 className="font-bold">Saklama süresi dolan öğrenciler</h3>
        <p className="text-sm text-selcuk-metin-soluk">
          Tüm kayıtları arşivlenmiş dönemlerde olan ve en son dönemi seçilen süreden eski öğrencilerin kimlikleri anonimleştirilir. Güncel bir
          dönemde kaydı olan öğrenci etkilenmez.
        </p>
        <label className="flex items-center gap-2 text-sm font-semibold">
          Saklama süresi
          <input type="number" min={1} max={50} className="w-20 rounded-lg border border-slate-300 px-2 py-1.5 text-sm" value={yil}
            onChange={(e) => setYil(Math.max(1, Math.min(50, Number(e.target.value) || 1)))} /> yıl
        </label>
        {onizleme.data && (
          <div className="text-sm">
            <b>{onizleme.data.ogrenciSayisi}</b> öğrenci anonimleştirilecek.
            <span className="text-xs text-selcuk-metin-soluk"> Arşiv dönemleri: {onizleme.data.arsivDonemleri.join(', ') || 'yok'}</span>
          </div>
        )}
        <button className="btn bg-red-600 px-4 text-white hover:bg-red-700" disabled={!onizleme.data?.ogrenciSayisi} onClick={() => setToplu(true)}>
          <UserX className="h-4 w-4" /> Toplu Anonimleştir
        </button>
      </section>

      {anonim && o && (
        <OnayPenceresi baslik="Öğrenci anonimleştirilsin mi?" aciklama={`${o.ogrenciNo} — ${o.adSoyad}`} teyitMetni={o.ogrenciNo}
          teyitEtiketi="Onaylamak için öğrenci numarasını yazın" yol={`/yonetim/kvkk/ogrenciler/${encodeURIComponent(o.ogrenciNo)}/anonimlestir`}
          kapat={() => setAnonim(false)} tamam={() => { setNo(null); setArama('') }} />
      )}
      {toplu && onizleme.data && (
        <OnayPenceresi baslik="Toplu anonimleştirme" aciklama={`${onizleme.data.ogrenciSayisi} öğrenci, saklama süresi ${yil} yıl`} teyitMetni="ANONİMLEŞTİR"
          teyitEtiketi="Onaylamak için ANONİMLEŞTİR yazın" yol="/yonetim/kvkk/toplu-anonimlestir" ek={{ yil }}
          kapat={() => setToplu(false)} tamam={() => onizleme.refetch()} />
      )}
    </div>
  )
}

function OnayPenceresi({ baslik, aciklama, teyitMetni, teyitEtiketi, yol, ek, kapat, tamam }: {
  baslik: string; aciklama: string; teyitMetni: string; teyitEtiketi: string; yol: string; ek?: object; kapat: () => void; tamam: () => void
}) {
  const [teyit, setTeyit] = useState('')
  const [gerekce, setGerekce] = useState('')
  const islem = useMutation({
    mutationFn: async () => (await api.post<{ mesaj: string }>(yol, { ...ek, teyit, gerekce })).data,
    onSuccess: (s) => { bildir(s.mesaj); tamam(); kapat() },
  })
  return (
    <Modal baslik={baslik} aciklama={aciklama} kapat={kapat}>
      <div className="space-y-3 text-sm">
        <Uyari tur="uyari">
          Öğrenci numarası ve adı; sonuç, optik kayıt ve not geçmişi dahil tüm kopyalarda geri getirilemez biçimde değiştirilir. Puanlar ders ve
          sınav istatistikleri bozulmasın diye kalır, ancak artık kişiyle ilişkilendirilemez. Bu işlem geri alınamaz.
        </Uyari>
        {islem.isError && <Uyari tur="hata">{hataMesaji(islem.error)}</Uyari>}
        <label className="block font-semibold">Gerekçe<textarea className={`${alan} mt-1`} rows={2} value={gerekce} onChange={(e) => setGerekce(e.target.value)}
          placeholder="ör. Öğrencinin silme talebi (dilekçe tarihi ve sayısı)" /></label>
        <label className="block font-semibold">{teyitEtiketi}<input className={`${alan} mt-1`} value={teyit} onChange={(e) => setTeyit(e.target.value)} /></label>
        <div className="flex justify-end gap-2 pt-1">
          <button className="btn-ikincil" onClick={kapat}>Vazgeç</button>
          <button className="btn bg-red-600 px-4 text-white hover:bg-red-700" disabled={islem.isPending || teyit.trim() !== teyitMetni || gerekce.trim().length < 10}
            onClick={() => islem.mutate()}>
            {islem.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <UserX className="h-4 w-4" />} Anonimleştir
          </button>
        </div>
      </div>
    </Modal>
  )
}
