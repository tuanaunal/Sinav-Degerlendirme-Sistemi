import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { isAxiosError } from 'axios'
import { api, oturumDusunceCagir, tokenDeposu } from '../lib/api'

import type { Rol } from '../lib/roller'

export type { Rol }

export interface Kullanici {
  id: number
  tamAd: string
  unvan: string
  ad: string
  soyad: string
  eposta: string
  rol: Rol
  sifreDegistirmeli: boolean
  /** Bölüm (öğretim elemanı, bölüm başkanı) veya fakülte (dekanlık) adı */
  birim: string | null
  /** Bölüm başkanı ve öğretim elemanının bölümü */
  bolumId: number | null
  /** Dekanlık tercihi: "Bölümleri İzleme" bölümü de kullanılıyor mu */
  bolumIzleme: boolean
}

export interface OturumYaniti {
  token: string
  gecerlilikSonu: string
  kullanici: Kullanici
}

interface AuthDegeri {
  kullanici: Kullanici | null
  /** İlk açılışta kayıtlı token doğrulanırken true */
  yukleniyor: boolean
  /** Açılışta sunucuya ulaşılamadı; oturum korunur ve bağlantı yeniden denenir */
  baglantiYok: boolean
  oturumAc: (oturum: OturumYaniti) => void
  cikisYap: () => void
  kullaniciGuncelle: (kullanici: Kullanici) => void
  /** Bilgi işlem: fakülteler, dekanlık hesapları ve teknik ayarlar */
  yoneticiMi: boolean
  /** Hesap ve şifre yönetimi, her kademe yalnızca bir altını: bilgi işlem → dekanlık → bölüm başkanı → öğretim elemanı */
  hesapYonetir: boolean
  /** Dekanlık İşlemleri: dönemler, bölümler, bölüm başkanları, KVKK (yalnızca dekanlık) */
  dekanlikYonetir: boolean
}

const AuthContext = createContext<AuthDegeri | null>(null)

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const queryClient = useQueryClient()
  const [kullanici, setKullanici] = useState<Kullanici | null>(null)
  const [yukleniyor, setYukleniyor] = useState(() => tokenDeposu.oku() !== null)
  const [baglantiYok, setBaglantiYok] = useState(false)

  const cikisYap = useCallback(() => {
    tokenDeposu.yaz(null)
    setKullanici(null)
    queryClient.clear()
  }, [queryClient])

  const oturumAc = useCallback((oturum: OturumYaniti) => {
    tokenDeposu.yaz(oturum.token)
    setKullanici(oturum.kullanici)
  }, [])

  // Sayfa yenilendiğinde kayıtlı token ile kullanıcıyı geri yükle. Oturum yalnızca sunucu tokenı reddederse kapanır;
  // sunucu yeniden başlıyorsa veya bağlantı koptuysa birkaç saniye arayla yeniden denenir.
  useEffect(() => {
    if (!tokenDeposu.oku()) return
    let bekleyen: number | undefined
    let birakildi = false
    const dogrula = async () => {
      try {
        const r = await api.get<Kullanici>('/auth/ben')
        if (birakildi) return
        setKullanici(r.data)
      } catch (hata) {
        if (birakildi) return
        const durum = isAxiosError(hata) ? hata.response?.status : undefined
        if (durum === undefined || durum >= 500) {
          setBaglantiYok(true)
          bekleyen = window.setTimeout(dogrula, 3000)
          return
        }
        tokenDeposu.yaz(null)
      }
      setBaglantiYok(false)
      setYukleniyor(false)
    }
    dogrula()
    return () => { birakildi = true; window.clearTimeout(bekleyen) }
  }, [])

  useEffect(() => {
    oturumDusunceCagir(cikisYap)
    return () => oturumDusunceCagir(null)
  }, [cikisYap])

  const deger = useMemo<AuthDegeri>(
    () => ({
      kullanici,
      yukleniyor,
      baglantiYok,
      oturumAc,
      cikisYap,
      kullaniciGuncelle: setKullanici,
      yoneticiMi: kullanici?.rol === 'Admin',
      hesapYonetir: !!kullanici && (kullanici.rol === 'Admin' || kullanici.rol === 'BolumBaskani' || kullanici.rol === 'Dekanlik'),
      dekanlikYonetir: kullanici?.rol === 'Dekanlik',
    }),
    [kullanici, yukleniyor, baglantiYok, oturumAc, cikisYap],
  )

  return <AuthContext.Provider value={deger}>{children}</AuthContext.Provider>
}

export function useAuth() {
  const deger = useContext(AuthContext)
  if (!deger) throw new Error('useAuth, AuthProvider içinde kullanılmalıdır')
  return deger
}

/** Rolüne göre girişten sonra gidilecek sayfa: bilgi işlem yönetim paneline, dekanlık Dekanlık İşlemleri'ne, ders verenler ders panosuna. */
export function anaSayfaYolu(k: Kullanici): string {
  return k.rol === 'Admin' || k.rol === 'Dekanlik' ? '/yonetim' : '/panom'
}
