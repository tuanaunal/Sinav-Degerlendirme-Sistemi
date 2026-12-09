import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Loader2, RotateCcw, Trash2 } from 'lucide-react'
import Sayfa from '../components/layout/Sayfa'
import Modal from '../components/Modal'
import { Uyari } from '../components/form'
import { api, hataMesaji } from '../lib/api'
import { bildir } from '../lib/bildirim'

interface CopOgesi {
  tur: 'Ders' | 'Sinav'
  id: number
  dersId: number
  dersKodu: string
  dersAdi: string
  donem: string
  sinav: string | null
  silinmeTarihi: string
  silenAdi: string | null
  kalanGun: number
  engel: string | null
}

/**
 * Çöp kutusu: silinen ders ve sınavlar saklama süresi boyunca burada kalır ve geri alınabilir. Öğretim elemanı sorumlusu olduğu
 * derslerin, sistem yöneticisi tüm kayıtların çöp kutusunu görür. yonetim: yönetim paneli içinde (çerçevesiz) gösterilir.
 */
export default function CopKutusu({ yonetim = false }: { yonetim?: boolean }) {
  const icerik = <CopKutusuIcerigi />
  return yonetim ? icerik : (
    <Sayfa breadcrumb={[{ etiket: 'Sınav Değerlendirme Sistemi', yol: '/panom' }, { etiket: 'Çöp Kutusu' }]}>{icerik}</Sayfa>
  )
}

function CopKutusuIcerigi() {
  const queryClient = useQueryClient()
  const [kalici, setKalici] = useState<CopOgesi | null>(null)
  const liste = useQuery({ queryKey: ['cop-kutusu'], queryFn: async () => (await api.get<CopOgesi[]>('/cop-kutusu')).data })
  const tazele = () => {
    queryClient.invalidateQueries({ queryKey: ['cop-kutusu'] })
    queryClient.invalidateQueries({ queryKey: ['dersler'] })
  }
  const geriAl = useMutation({
    mutationFn: async (o: CopOgesi) => (await api.post<{ mesaj: string }>(`/cop-kutusu/${o.tur === 'Ders' ? 'dersler' : 'sinavlar'}/${o.id}/geri-al`)).data,
    onSuccess: (s) => { bildir(s.mesaj); tazele() },
  })
  const sil = useMutation({
    mutationFn: async (o: CopOgesi) => { await api.delete(`/cop-kutusu/${o.tur === 'Ders' ? 'dersler' : 'sinavlar'}/${o.id}`) },
    onSuccess: () => { bildir('Kalıcı olarak silindi.'); setKalici(null); tazele() },
  })

  return (
    <div className="space-y-5">
      <div>
        <h1 className="flex items-center gap-2 text-2xl font-bold text-selcuk-lacivert"><Trash2 className="h-6 w-6" /> Çöp Kutusu</h1>
        <p className="mt-1 max-w-3xl text-sm text-selcuk-metin-soluk">
          Silinen ders ve sınavlar 30 gün burada kalır; bu sürede tüm verileriyle geri alınabilir. Süre dolunca kalıcı olarak silinirler.
        </p>
      </div>
      {(geriAl.isError) && <Uyari tur="hata">{hataMesaji(geriAl.error)}</Uyari>}
      {liste.isLoading && <div className="flex justify-center p-8"><Loader2 className="h-6 w-6 animate-spin text-selcuk-mavi" /></div>}
      {liste.isError && <Uyari tur="hata">{hataMesaji(liste.error)}</Uyari>}
      {liste.data && (
        <section data-rehber="cop-tablo" className="kart overflow-x-auto">
          {liste.data.length === 0 ? <p className="p-5 text-sm text-selcuk-metin-soluk">Çöp kutusu boş.</p> : (
            <table className="w-full min-w-[760px] text-sm">
              <thead className="text-left text-xs font-semibold text-selcuk-metin-soluk">
                <tr className="border-b border-slate-100"><th className="px-5 py-2">Kayıt</th><th className="px-3 py-2">Silinme</th><th className="px-3 py-2">Kalan süre</th><th className="px-3 py-2" /></tr>
              </thead>
              <tbody>
                {liste.data.map((o) => (
                  <tr key={`${o.tur}-${o.id}`} className="border-b border-slate-100 align-top last:border-0">
                    <td className="px-5 py-3">
                      <div className="font-semibold">{o.tur === 'Ders' ? `${o.dersKodu} ${o.dersAdi}` : `${o.sinav} sınavı`}</div>
                      <div className="text-xs text-selcuk-metin-soluk">
                        {o.tur === 'Ders' ? 'Ders (tüm sınavlarıyla)' : `${o.dersKodu} ${o.dersAdi}`} · {o.donem}
                      </div>
                      {o.engel && <div className="mt-1 text-xs text-amber-700">{o.engel}</div>}
                    </td>
                    <td className="px-3 py-3 text-xs">{new Date(o.silinmeTarihi).toLocaleString('tr-TR')}<div className="text-selcuk-metin-soluk">{o.silenAdi}</div></td>
                    <td className="px-3 py-3 text-xs">
                      <span className={`rounded-full px-2 py-0.5 font-semibold ${o.kalanGun <= 3 ? 'bg-red-100 text-red-700' : 'bg-slate-100 text-slate-700'}`}>{o.kalanGun} gün</span>
                    </td>
                    <td className="px-3 py-3">
                      <div className="flex justify-end gap-1">
                        <button className="inline-flex items-center gap-1 rounded-lg px-2 py-1 text-xs font-semibold text-selcuk-mavi hover:bg-selcuk-mavi/10 disabled:opacity-40"
                          disabled={!!o.engel || geriAl.isPending} title={o.engel ?? 'Geri al'} onClick={() => geriAl.mutate(o)}>
                          <RotateCcw className="h-3.5 w-3.5" /> Geri Al
                        </button>
                        <button className="inline-flex items-center gap-1 rounded-lg px-2 py-1 text-xs font-semibold text-red-600 hover:bg-red-50" onClick={() => { sil.reset(); setKalici(o) }}>
                          <Trash2 className="h-3.5 w-3.5" /> Kalıcı Sil
                        </button>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </section>
      )}
      {kalici && (
        <Modal baslik="Kalıcı olarak silinsin mi?" aciklama={kalici.tur === 'Ders' ? `${kalici.dersKodu} ${kalici.dersAdi}` : `${kalici.dersKodu} ${kalici.sinav}`} kapat={() => setKalici(null)}>
          <div className="space-y-4 text-sm">
            <Uyari tur="hata">Kayıt tüm verileriyle (dosyalar, öğrenci puanları, çıktı eşleştirmeleri) kalıcı olarak silinir. Bu işlem geri alınamaz.</Uyari>
            {sil.isError && <Uyari tur="hata">{hataMesaji(sil.error)}</Uyari>}
            <div className="flex justify-end gap-2">
              <button className="btn-ikincil" onClick={() => setKalici(null)}>Vazgeç</button>
              <button className="btn bg-red-600 px-4 text-white hover:bg-red-700" disabled={sil.isPending} onClick={() => sil.mutate(kalici)}>
                {sil.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Trash2 className="h-4 w-4" />} Kalıcı Sil
              </button>
            </div>
          </div>
        </Modal>
      )}
    </div>
  )
}
