import { useQuery } from '@tanstack/react-query'
import { Loader2 } from 'lucide-react'
import Modal from './Modal'
import { Uyari } from './form'
import { api, hataMesaji } from '../lib/api'

interface BolumHocasi { id: number; tamAd: string; eposta: string; baskan: boolean; dersler: string[] }

/** Bölümün öğretim elemanları ve seçilen yılda bu bölümdeki dersleri (salt okunur). */
export default function BolumHocalariPenceresi({ bolumId, bolumAdi, akademikYil, kapat }: { bolumId: number; bolumAdi: string; akademikYil: string; kapat: () => void }) {
  const veri = useQuery({
    queryKey: ['birim', 'hocalar', bolumId, akademikYil],
    queryFn: async () => (await api.get<BolumHocasi[]>(`/birim/bolumler/${bolumId}/ogretim-elemanlari`, { params: { akademikYil } })).data,
  })
  return (
    <Modal baslik="Öğretim Elemanları" aciklama={`${bolumAdi} · ${akademikYil}`} kapat={kapat} genis>
      <p className="text-sm text-selcuk-metin-soluk">Hesapları ve ders atamalarını bölüm başkanı yönetir; burada yalnızca görüntülenir.</p>
      {veri.isLoading && <div className="flex justify-center p-8"><Loader2 className="h-6 w-6 animate-spin text-selcuk-mavi" /></div>}
      {veri.isError && <Uyari tur="hata">{hataMesaji(veri.error)}</Uyari>}
      {veri.data?.length === 0 && <p className="py-4 text-sm">Bu bölümde öğretim elemanı yok.</p>}
      {!!veri.data?.length && (
        <ul className="mt-3 max-h-[60vh] divide-y divide-slate-100 overflow-y-auto">
          {veri.data.map((h) => (
            <li key={h.id} className="grid grid-cols-1 gap-1 py-2.5 pr-2 sm:grid-cols-2 sm:gap-4">
              <div>
                <div className="text-sm font-semibold">{h.tamAd} {h.baskan && <span className="ml-1 rounded-full bg-selcuk-altin/20 px-2 py-0.5 text-[11px] text-amber-800">Bölüm Başkanı</span>}</div>
                <div className="text-xs text-selcuk-metin-soluk">{h.eposta}</div>
              </div>
              <div className="text-xs text-selcuk-metin-soluk">{h.dersler.length ? h.dersler.map((d) => <div key={d}>{d}</div>) : 'Bu yıl bu bölümde dersi yok'}</div>
            </li>
          ))}
        </ul>
      )}
    </Modal>
  )
}
