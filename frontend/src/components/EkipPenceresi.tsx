import { useMemo, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Loader2, Search, Star, Users } from 'lucide-react'
import Modal from './Modal'
import { Uyari } from './form'
import { api, hataMesaji } from '../lib/api'
import { bildir } from '../lib/bildirim'

interface DersEkibi {
  dersId: number
  kod: string
  ad: string
  donem: string
  duzenleyebilir: boolean
  engel: string | null
  ekip: { id: number; tamAd: string; gorev: 'Sorumlu' | 'Yardimci' }[]
  adaylar: { id: number; tamAd: string; bolum: string | null; kendiBolumu: boolean }[]
}

/**
 * Bölüm başkanının ders ekibi penceresi: derse bir veya birden fazla öğretim elemanı atar, sorumluyu seçer. Dekanlık salt okunur görür.
 * Yönerge (bölüm başkanlığı): "Derslere bir veya birden fazla öğretim elemanı atar."
 */
export default function EkipPenceresi({ dersId, kapat }: { dersId: number; kapat: () => void }) {
  const queryClient = useQueryClient()
  const veri = useQuery({ queryKey: ['birim', 'ekip', dersId], queryFn: async () => (await api.get<DersEkibi>(`/birim/dersler/${dersId}/ekip`)).data })
  const [secili, setSecili] = useState<number[] | null>(null)
  const [sorumlu, setSorumlu] = useState<number | null>(null)
  const [arama, setArama] = useState('')
  const e = veri.data
  const seciliIdler = secili ?? e?.ekip.map((x) => x.id) ?? []
  const sorumluId = sorumlu ?? e?.ekip.find((x) => x.gorev === 'Sorumlu')?.id ?? seciliIdler[0] ?? null
  const etkinSorumlu = sorumluId !== null && seciliIdler.includes(sorumluId) ? sorumluId : seciliIdler[0] ?? null

  const filtre = arama.trim().toLocaleLowerCase('tr-TR')
  const adaylar = useMemo(() => (e?.adaylar ?? []).filter((a) => !filtre || a.tamAd.toLocaleLowerCase('tr-TR').includes(filtre) || seciliIdler.includes(a.id)),
    [e, filtre, seciliIdler])

  const kaydet = useMutation({
    mutationFn: async () => (await api.put<{ mesaj: string }>(`/birim/dersler/${dersId}/ekip`, { kullaniciIdleri: seciliIdler, sorumluId: etkinSorumlu })).data,
    onSuccess: (s) => {
      bildir(s.mesaj)
      queryClient.invalidateQueries({ queryKey: ['birim'] })
      queryClient.invalidateQueries({ queryKey: ['birim-raporu'] })
      kapat()
    },
  })
  const degistir = (id: number) => setSecili(seciliIdler.includes(id) ? seciliIdler.filter((x) => x !== id) : [...seciliIdler, id])
  const duzenle = !!e?.duzenleyebilir && !e.engel

  return (
    <Modal baslik="Ders ekibi" aciklama={e ? `${e.kod} ${e.ad} · ${e.donem}` : undefined} kapat={kapat}>
      {veri.isLoading && <div className="flex justify-center p-6"><Loader2 className="h-5 w-5 animate-spin text-selcuk-mavi" /></div>}
      {veri.isError && <Uyari tur="hata">{hataMesaji(veri.error)}</Uyari>}
      {e && (
        <div className="space-y-3 text-sm">
          {e.engel && <Uyari tur="bilgi">{e.engel}</Uyari>}
          {!e.duzenleyebilir && !e.engel && <Uyari tur="bilgi">Ders ekibini dersin bölüm başkanı belirler; salt okunur görüntülüyorsunuz.</Uyari>}
          {duzenle ? (
            <>
              <p className="text-xs text-selcuk-metin-soluk">
                Derse atanacak öğretim elemanlarını işaretleyin ve birini <b>sorumlu</b> seçin. Sorumlu dersi silebilir ve yardımcı ekleyebilir;
                yardımcılar sınav girişinin ve değerlendirmenin tüm adımlarını yapar.
              </p>
              <div className="relative">
                <Search className="pointer-events-none absolute left-2.5 top-2.5 h-4 w-4 text-slate-400" />
                <input className="w-full rounded-lg border border-slate-300 py-2 pl-8 pr-3 text-sm focus:border-selcuk-mavi focus:outline-none" placeholder="Öğretim elemanı ara"
                  value={arama} onChange={(x) => setArama(x.target.value)} />
              </div>
              <ul className="max-h-72 divide-y divide-slate-100 overflow-y-auto rounded-lg border border-slate-200">
                {adaylar.map((a) => {
                  const sec = seciliIdler.includes(a.id)
                  return (
                    <li key={a.id} className={`flex items-center gap-3 px-3 py-2 ${sec ? 'bg-selcuk-mavi-acik/40' : ''}`}>
                      <input type="checkbox" checked={sec} onChange={() => degistir(a.id)} aria-label={`${a.tamAd} derse ata`} />
                      <div className="flex-1">
                        <div className="font-medium">{a.tamAd}</div>
                        <div className="text-[11px] text-selcuk-metin-soluk">{a.bolum ?? 'Bölümsüz'}{!a.kendiBolumu && ' (başka bölüm)'}</div>
                      </div>
                      {sec && (
                        <label className="flex items-center gap-1 text-xs font-semibold text-selcuk-lacivert">
                          <input type="radio" name="sorumlu" checked={etkinSorumlu === a.id} onChange={() => setSorumlu(a.id)} /> Sorumlu
                        </label>
                      )}
                    </li>
                  )
                })}
              </ul>
              {kaydet.isError && <Uyari tur="hata">{hataMesaji(kaydet.error)}</Uyari>}
              <div className="flex items-center justify-between gap-2 pt-1">
                <span className="text-xs text-selcuk-metin-soluk">{seciliIdler.length} öğretim elemanı seçildi</span>
                <div className="flex gap-2">
                  <button className="btn-ikincil" onClick={kapat}>Vazgeç</button>
                  <button className="btn-birincil" disabled={kaydet.isPending || seciliIdler.length === 0} onClick={() => kaydet.mutate()}>
                    {kaydet.isPending && <Loader2 className="h-4 w-4 animate-spin" />} Kaydet
                  </button>
                </div>
              </div>
            </>
          ) : (
            <ul className="space-y-1">
              {e.ekip.length === 0 && <li className="text-red-600">Öğretim elemanı atanmadı.</li>}
              {e.ekip.map((x) => (
                <li key={x.id} className="flex items-center gap-2">
                  {x.gorev === 'Sorumlu' ? <Star className="h-4 w-4 text-amber-500" /> : <Users className="h-4 w-4 text-selcuk-metin-soluk" />}
                  {x.tamAd} <span className="text-xs text-selcuk-metin-soluk">{x.gorev === 'Sorumlu' ? 'sorumlu' : 'yardımcı'}</span>
                </li>
              ))}
            </ul>
          )}
        </div>
      )}
    </Modal>
  )
}
