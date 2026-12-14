import { Link, NavLink, Outlet } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { ArrowLeft, Bot, Bug, Building2, DatabaseBackup, FileText, History, KeyRound, ScanLine, ShieldCheck, SlidersHorizontal, Users } from 'lucide-react'
import Sayfa from '../../components/layout/Sayfa'
import { anaSayfaYolu, useAuth } from '../../auth/AuthContext'
import DekanlikSekmeleri from '../../components/DekanlikSekmeleri'
import { api } from '../../lib/api'
import type { Rol } from '../../lib/roller'

type MenuOgesi = { yol: string; ad: string; Ikon: typeof KeyRound }
const sifre: MenuOgesi = { yol: 'sifre-sifirlama', ad: 'Şifre Sıfırlama', Ikon: KeyRound }
const kayitlar: MenuOgesi[] = [
  { yol: 'islem-kayitlari', ad: 'İşlem Kayıtları', Ikon: History },
  { yol: 'hata-kayitlari', ad: 'Hata Kayıtları', Ikon: Bug },
]
/** Her kademe yalnızca kendi işini ve bir altının hesaplarını görür */
const menuler: Partial<Record<Rol, { baslik: string; ogeler: MenuOgesi[] }>> = {
  Admin: {
    baslik: 'Sistem Yönetimi',
    ogeler: [
      { yol: 'kullanicilar', ad: 'Dekanlık Hesapları', Ikon: Users },
      sifre,
      { yol: 'kurum', ad: 'Fakülteler', Ikon: Building2 },
      { yol: 'yapay-zeka', ad: 'Yapay Zekâ', Ikon: Bot },
      { yol: 'yedekleme', ad: 'Yedekleme', Ikon: DatabaseBackup },
      ...kayitlar,
    ],
  },
  Dekanlik: {
    baslik: 'Dekanlık İşlemleri',
    ogeler: [
      { yol: 'kullanicilar', ad: 'Bölüm Başkanları', Ikon: Users },
      sifre,
      { yol: 'kurum', ad: 'Bölümler ve Dönemler', Ikon: Building2 },
      { yol: 'kvkk', ad: 'KVKK', Ikon: ShieldCheck },
      ...kayitlar,
      { yol: 'ekran-tercihi', ad: 'Ekran Tercihi', Ikon: SlidersHorizontal },
    ],
  },
  BolumBaskani: {
    baslik: 'Bölüm Yönetimi',
    ogeler: [
      { yol: 'kullanicilar', ad: 'Öğretim Elemanları', Ikon: Users },
      sifre,
      { yol: 'notlandirma', ad: 'Notlandırma Kuralları', Ikon: FileText },
      { yol: 'optik-form', ad: 'Optik Form Ayarları', Ikon: ScanLine },
    ],
  },
}

/** Yönetim ekranları: solda modül menüsü, sağda seçili modülün içeriği. */
export default function YonetimDuzeni() {
  const { kullanici } = useAuth()
  const adminMi = kullanici?.rol === 'Admin'
  const { baslik, ogeler: gorunen } = menuler[kullanici?.rol ?? 'OgretimUyesi'] ?? { baslik: 'Yönetim', ogeler: [] }
  const ana = kullanici ? anaSayfaYolu(kullanici) : '/'

  const bekleyen = useQuery({
    queryKey: ['sifre-talepleri', 'bekleyen-sayisi'],
    queryFn: async () => (await api.get<number>('/yonetim/sifre-talepleri/bekleyen-sayisi')).data,
  })

  return (
    <Sayfa
      breadcrumb={
        adminMi || kullanici?.rol === 'Dekanlik'
          ? [{ etiket: 'Sınav Değerlendirme Sistemi' }, { etiket: baslik }]
          : [{ etiket: 'Sınav Değerlendirme Sistemi', yol: ana }, { etiket: baslik }]
      }
    >
      <DekanlikSekmeleri />
      <div className="flex items-center gap-3">
        {kullanici?.rol === 'BolumBaskani' && (
          <Link to={ana} className="btn-ikincil">
            <ArrowLeft className="h-4 w-4" /> Geri Dön
          </Link>
        )}
        <h1 className="text-2xl font-bold text-selcuk-lacivert">{baslik}</h1>
      </div>

      <div className="mt-6 grid grid-cols-1 gap-6 xl:grid-cols-[250px_1fr]">
        <nav data-rehber="yonetim-menu" aria-label="Yönetim menüsü" className="kart h-fit min-w-0 p-3">
          <ul className="flex flex-wrap gap-1 xl:flex-col xl:flex-nowrap">
            {gorunen.map(({ yol, ad, Ikon }) => (
              <li key={yol} className="shrink-0">
                <NavLink
                  to={yol}
                  className={({ isActive }) =>
                    `flex items-center gap-3 rounded-lg px-3 py-2.5 text-sm font-semibold transition-colors ${
                      isActive ? 'bg-selcuk-altin text-selcuk-lacivert' : 'text-selcuk-metin hover:bg-selcuk-zemin'
                    }`
                  }
                >
                  <Ikon className="h-4 w-4" />
                  <span className="whitespace-nowrap">{ad}</span>
                  {yol === 'sifre-sifirlama' && !!bekleyen.data && (
                    <span className="ml-auto rounded-full bg-red-600 px-2 py-0.5 text-xs font-bold text-white">
                      {bekleyen.data}
                    </span>
                  )}
                </NavLink>
              </li>
            ))}
          </ul>
        </nav>

        <section className="min-w-0">
          <Outlet />
        </section>
      </div>
    </Sayfa>
  )
}
