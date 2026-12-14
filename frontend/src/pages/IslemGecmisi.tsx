import { Link, useSearchParams } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import Sayfa from '../components/layout/Sayfa'
import IslemKayitlari from './yonetim/IslemKayitlari'
import { anaSayfaYolu, useAuth } from '../auth/AuthContext'
import { api } from '../lib/api'

/**
 * İşlem Geçmişi: akademik hiyerarşiye göre işlem kayıtları. Öğretim elemanı kendi işlemlerini ve sorumlusu olduğu
 * derslerdeki işlemleri (yardımcılarınınki dahil), bölüm başkanı bölümünün, dekanlık fakültesinin işlemlerini görür.
 * ?dersId= ile tek bir dersin geçmişi açılır.
 */
export default function IslemGecmisi() {
  const { kullanici, dekanlikYonetir } = useAuth()
  const [arama] = useSearchParams()
  const dersId = Number(arama.get('dersId')) || undefined
  const ders = useQuery({
    queryKey: ['ders', dersId],
    queryFn: async () => (await api.get<{ id: number; kod: string; ad: string }>(`/dersler/${dersId}`)).data,
    enabled: !!dersId,
  })
  const ana = kullanici ? anaSayfaYolu(kullanici) : '/'
  const dersAdi = ders.data ? `${ders.data.kod} ${ders.data.ad}` : undefined

  return (
    <Sayfa breadcrumb={[
      { etiket: 'Sınav Değerlendirme Sistemi', yol: ana },
      ...(dersId ? [{ etiket: dersAdi ?? 'Ders', yol: `/dersler/${dersId}` }] : []),
      { etiket: 'İşlem Geçmişi' },
    ]}>
      <IslemKayitlari
        uc="/islem-gecmisi"
        baslik={dersId ? `İşlem Geçmişi${dersAdi ? ` · ${dersAdi}` : ''}` : 'İşlem Geçmişi'}
        aciklama={
          <>
            Kimin, ne zaman, neyi değiştirdiği. Puan, cevap anahtarı, değerlendirme planı, ders ekibi ve rapor durumu gibi
            değişikliklerde önceki ve yeni değer yan yana gösterilir.
            {dersId && <> <Link to={dekanlikYonetir ? '/yonetim/islem-kayitlari' : '/islem-gecmisi'} className="font-semibold text-selcuk-mavi hover:underline">{dekanlikYonetir ? 'Tüm işlem kayıtlarını göster' : 'Tüm işlemlerimi göster'}</Link></>}
          </>
        }
        dersId={dersId}
        rehber="islem-gecmisi"
      />
    </Sayfa>
  )
}
