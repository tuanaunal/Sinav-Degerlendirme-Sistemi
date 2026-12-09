import { Link, NavLink, Outlet } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { ArrowLeft, Bot, Bug, Building2, DatabaseBackup, FileText, History, KeyRound, ScanLine, ShieldCheck, Trash2, Users } from 'lucide-react'
import Sayfa from '../../components/layout/Sayfa'
import { useAuth } from '../../auth/AuthContext'
import { api } from '../../lib/api'

/** kapsam: hesap = bölüm başkanı, dekanlık ve yönetici; dekanlik = dekanlık ve yönetici; belirtilmemişse yalnızca yönetici */
const menu: { yol: string; ad: string; Ikon: typeof KeyRound; kapsam?: 'hesap' | 'dekanlik' }[] = [
  { yol: 'sifre-sifirlama', ad: 'Şifre Sıfırlama', Ikon: KeyRound, kapsam: 'hesap' },
  { yol: 'kullanicilar', ad: 'Kullanıcı İşlemleri', Ikon: Users, kapsam: 'hesap' },
  { yol: 'kurum', ad: 'Kurum ve Dönemler', Ikon: Building2, kapsam: 'dekanlik' },
  { yol: 'notlandirma', ad: 'Notlandırma Kuralları', Ikon: FileText, kapsam: 'dekanlik' },
  { yol: 'optik-form', ad: 'Optik Form Ayarları', Ikon: ScanLine, kapsam: 'dekanlik' },
  { yol: 'yapay-zeka', ad: 'Yapay Zekâ', Ikon: Bot },
  { yol: 'islem-kayitlari', ad: 'İşlem Kayıtları', Ikon: History, kapsam: 'dekanlik' },
  { yol: 'hata-kayitlari', ad: 'Hata Kayıtları', Ikon: Bug, kapsam: 'dekanlik' },
  { yol: 'yedekleme', ad: 'Yedekleme', Ikon: DatabaseBackup },
  { yol: 'cop-kutusu', ad: 'Çöp Kutusu', Ikon: Trash2 },
  { yol: 'kvkk', ad: 'KVKK', Ikon: ShieldCheck },
]

/** Sistem Yönetimi: solda modül menüsü, sağda seçili modülün içeriği. */
export default function YonetimDuzeni() {
  const { kullanici, yoneticiMi, dekanlikYonetir } = useAuth()
  const adminMi = kullanici?.rol === 'Admin'
  // Bölüm başkanı yalnızca hesap ve şifre modüllerini, dekanlık ayrıca Dekanlık Yönetimi modüllerini görür
  const gorunen = menu.filter((m) => yoneticiMi || m.kapsam === 'hesap' || (m.kapsam === 'dekanlik' && dekanlikYonetir))

  const bekleyen = useQuery({
    queryKey: ['sifre-talepleri', 'bekleyen-sayisi'],
    queryFn: async () => (await api.get<number>('/yonetim/sifre-talepleri/bekleyen-sayisi')).data,
  })

  return (
    <Sayfa
      breadcrumb={
        adminMi
          ? [{ etiket: 'Sınav Değerlendirme Sistemi' }, { etiket: 'Sistem Yönetimi' }]
          : [{ etiket: 'Sınav Değerlendirme Sistemi', yol: '/panom' }, { etiket: 'Sistem Yönetimi' }]
      }
    >
      <div className="flex items-center gap-3">
        {!adminMi && (
          <Link to="/panom" className="btn-ikincil">
            <ArrowLeft className="h-4 w-4" /> Geri Dön
          </Link>
        )}
        <h1 className="text-2xl font-bold text-selcuk-lacivert">{yoneticiMi ? 'Sistem Yönetimi' : dekanlikYonetir ? 'Dekanlık Yönetimi' : 'Hesap Yönetimi'}</h1>
      </div>

      <div className="mt-6 grid gap-6 xl:grid-cols-[250px_1fr]">
        <nav data-rehber="yonetim-menu" aria-label="Yönetim menüsü" className="kart h-fit min-w-0 p-3">
          <ul className="flex gap-1 overflow-x-auto xl:flex-col">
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
