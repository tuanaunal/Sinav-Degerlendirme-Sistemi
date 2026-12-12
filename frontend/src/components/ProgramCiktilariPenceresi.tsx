import { useEffect, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ArrowDown, ArrowUp, Loader2, Plus, Save, Trash2 } from 'lucide-react'
import Modal from './Modal'
import { Uyari } from './form'
import { api, hataMesaji } from '../lib/api'
import { programCiktilariSorgusu } from '../lib/bologna'

interface Satir {
  id: number | null
  aciklama: string
}

/**
 * Bölümün program çıktıları. Bölüm başkanı düzenler, dekanlık salt okunur görür. Sıra, derslerdeki katkı matrisinin
 * sütun sırasıdır; silinen çıktının derslerdeki katkı ilişkileri de silinir.
 */
export default function ProgramCiktilariPenceresi({ bolumId, bolumAdi, saltOkunur = false, kapat }: { bolumId: number; bolumAdi: string; saltOkunur?: boolean; kapat: () => void }) {
  const queryClient = useQueryClient()
  const veri = useQuery(programCiktilariSorgusu(bolumId))
  const [satirlar, setSatirlar] = useState<Satir[] | null>(null)

  useEffect(() => {
    if (veri.data && satirlar === null) setSatirlar(veri.data.map((p) => ({ id: p.id, aciklama: p.aciklama })))
  }, [veri.data, satirlar])

  const kaydet = useMutation({
    meta: { bildirim: 'Program çıktıları kaydedildi' },
    mutationFn: async () => api.put(`/tanimlar/bolumler/${bolumId}/program-ciktilari`, satirlar),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['tanimlar', 'program-ciktilari', bolumId] })
      await queryClient.invalidateQueries({ queryKey: ['dersler'] })
      kapat()
    },
  })

  const silinecek = (veri.data ?? []).filter((p) => satirlar && satirlar.every((s) => s.id !== p.id)).length
  const tasi = (i: number, yon: -1 | 1) =>
    setSatirlar((l) => {
      const y = [...l!]
      ;[y[i], y[i + yon]] = [y[i + yon], y[i]]
      return y
    })

  return (
    <Modal baslik="Program Çıktıları" aciklama={bolumAdi} kapat={kapat} genis>
      {!satirlar ? (
        <div className="flex justify-center p-8"><Loader2 className="h-6 w-6 animate-spin text-selcuk-mavi" /></div>
      ) : saltOkunur ? (
        satirlar.length === 0 ? <p className="text-sm">Bölüm başkanı henüz program çıktısı tanımlamadı.</p> : (
          <ol className="max-h-[60vh] space-y-2 overflow-y-auto pr-1 text-sm">
            {satirlar.map((s, i) => <li key={s.id} className="flex gap-3"><b className="w-10 shrink-0 text-selcuk-lacivert">PÇ{i + 1}</b><span>{s.aciklama}</span></li>)}
          </ol>
        )
      ) : (
        <div className="space-y-3">
          <p className="text-sm text-selcuk-metin-soluk">
            Sıra, ders Bologna ekranlarındaki katkı matrisinin sütun sırasıdır (PÇ1, PÇ2, …).
          </p>
          {kaydet.isError && <Uyari tur="hata">{hataMesaji(kaydet.error)}</Uyari>}
          {silinecek > 0 && (
            <Uyari tur="uyari">{silinecek} program çıktısı listeden çıkarıldı; kaydederseniz derslerdeki bu çıktıya ait katkı düzeyleri de silinecek.</Uyari>
          )}
          <ol className="max-h-[55vh] space-y-2 overflow-y-auto pr-1">
            {satirlar.map((s, i) => (
              <li key={s.id ?? `yeni-${i}`} className="flex items-start gap-2">
                <span className="mt-2 w-10 shrink-0 text-sm font-semibold text-selcuk-lacivert">PÇ{i + 1}</span>
                <textarea rows={2} maxLength={500} value={s.aciklama} aria-label={`PÇ${i + 1} açıklaması`}
                  onChange={(e) => setSatirlar((l) => l!.map((x, j) => (j === i ? { ...x, aciklama: e.target.value } : x)))}
                  className="w-full resize-y rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20" />
                <div className="flex shrink-0 flex-col">
                  <button className="rounded p-1 text-slate-500 hover:bg-slate-100 disabled:opacity-30" disabled={i === 0} onClick={() => tasi(i, -1)} aria-label="Yukarı taşı">
                    <ArrowUp className="h-4 w-4" />
                  </button>
                  <button className="rounded p-1 text-slate-500 hover:bg-slate-100 disabled:opacity-30" disabled={i === satirlar.length - 1} onClick={() => tasi(i, 1)} aria-label="Aşağı taşı">
                    <ArrowDown className="h-4 w-4" />
                  </button>
                </div>
                <button className="mt-1 rounded p-1.5 text-red-600 hover:bg-red-50" aria-label={`PÇ${i + 1} sil`}
                  onClick={() => setSatirlar((l) => l!.filter((_, j) => j !== i))}>
                  <Trash2 className="h-4 w-4" />
                </button>
              </li>
            ))}
          </ol>
          <button className="btn-ikincil px-3 py-1.5 text-sm" disabled={satirlar.length >= 30}
            onClick={() => setSatirlar((l) => [...l!, { id: null, aciklama: '' }])}>
            <Plus className="h-4 w-4" /> Program Çıktısı Ekle
          </button>
          <div className="flex justify-end gap-2 border-t border-slate-100 pt-3">
            <button className="btn-ikincil" onClick={kapat}>Vazgeç</button>
            <button className="btn-birincil" disabled={kaydet.isPending} onClick={() => kaydet.mutate()}>
              {kaydet.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Save className="h-4 w-4" />} Kaydet
            </button>
          </div>
        </div>
      )}
    </Modal>
  )
}
