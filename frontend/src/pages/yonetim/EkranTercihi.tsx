import { useMutation } from '@tanstack/react-query'
import { Eye, Settings } from 'lucide-react'
import { Uyari } from '../../components/form'
import { useAuth, type Kullanici } from '../../auth/AuthContext'
import { api, hataMesaji } from '../../lib/api'
import { bildir } from '../../lib/bildirim'

const secenekler = [
  {
    deger: true, ad: 'Her iki bölüm', Ikon: Eye,
    aciklama: 'Dekanlık İşlemleri ile birlikte Bölümleri İzleme de açıktır: bölüm başkanlarının gördüğü ders, sonuç ve raporları salt okunur görürsünüz.',
  },
  {
    deger: false, ad: 'Yalnızca Dekanlık İşlemleri', Ikon: Settings,
    aciklama: 'Yalnızca kendi işlemleriniz görünür: bölüm başkanları, bölümler, dönemler, notlandırma kuralları ve optik formlar.',
  },
]

/** Dekanlık hangi bölümleri kullanacağını seçer. Tercih hesapta saklanır ve istendiği zaman değiştirilir. */
export default function EkranTercihi() {
  const { kullanici, kullaniciGuncelle } = useAuth()
  const kaydet = useMutation({
    mutationFn: async (bolumIzleme: boolean) => (await api.put<Kullanici>('/auth/ekran-tercihi', { bolumIzleme })).data,
    onSuccess: (k) => { kullaniciGuncelle(k); bildir('Ekran tercihiniz kaydedildi.') },
  })
  return (
    <div className="kart p-5 sm:p-6">
      <h2 className="text-lg font-bold text-selcuk-lacivert">Ekran Tercihi</h2>
      <p className="mt-1 max-w-3xl text-sm text-selcuk-metin-soluk">Hangi bölümleri kullanmak istediğinizi seçin. Tercihiniz hesabınızda saklanır, istediğiniz zaman değiştirebilirsiniz.</p>
      {kaydet.isError && <div className="mt-4"><Uyari tur="hata">{hataMesaji(kaydet.error)}</Uyari></div>}
      <fieldset data-rehber="yonetim-ekran-secenekler" className="mt-5 grid grid-cols-1 gap-4 md:grid-cols-2" disabled={kaydet.isPending}>
        <legend className="sr-only">Kullanılacak bölümler</legend>
        {secenekler.map(({ deger, ad, aciklama, Ikon }) => {
          const secili = kullanici?.bolumIzleme === deger
          return (
            <label key={ad} className={`flex cursor-pointer gap-3 rounded-xl border-2 p-4 ${secili ? 'border-selcuk-mavi bg-selcuk-mavi/5' : 'border-slate-200 hover:border-slate-300'}`}>
              <input type="radio" name="ekran" className="mt-1 h-4 w-4 shrink-0 accent-selcuk-mavi" checked={secili} onChange={() => kaydet.mutate(deger)} />
              <span>
                <span className="flex items-center gap-2 font-semibold text-selcuk-lacivert"><Ikon className="h-4 w-4" /> {ad}</span>
                <span className="mt-1 block text-sm text-selcuk-metin-soluk">{aciklama}</span>
              </span>
            </label>
          )
        })}
      </fieldset>
    </div>
  )
}
