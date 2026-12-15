import { useEffect, useRef, useState } from 'react'
import { Link } from 'react-router-dom'
import { BookOpen, BookOpenCheck, Building2, ChevronDown, History, KeyRound, LogOut, Settings, Trash2 } from 'lucide-react'
import { useAuth } from '../../auth/AuthContext'
import { rolAdi } from '../../lib/roller'

function basHarfler(ad: string, soyad: string) {
  return `${ad.charAt(0)}${soyad.charAt(0)}`.toLocaleUpperCase('tr-TR')
}

/** Üst barın sağındaki kullanıcı adı ve açılır menü. */
export default function KullaniciMenusu() {
  const { kullanici, yoneticiMi, hesapYonetir, dekanlikYonetir, cikisYap } = useAuth()
  const [acik, setAcik] = useState(false)
  const kutu = useRef<HTMLDivElement>(null)

  // Menünün dışına tıklanınca veya Esc'ye basılınca kapat
  useEffect(() => {
    if (!acik) return
    const tikla = (e: MouseEvent) => !kutu.current?.contains(e.target as Node) && setAcik(false)
    const tus = (e: KeyboardEvent) => e.key === 'Escape' && setAcik(false)
    document.addEventListener('mousedown', tikla)
    document.addEventListener('keydown', tus)
    return () => {
      document.removeEventListener('mousedown', tikla)
      document.removeEventListener('keydown', tus)
    }
  }, [acik])

  if (!kullanici) return null

  const adminMi = kullanici.rol === 'Admin'
  const dersVerir = kullanici.rol === 'OgretimUyesi' || kullanici.rol === 'BolumBaskani' || kullanici.rol === 'Dekanlik'
  const birimGorur = kullanici.rol === 'BolumBaskani' || (kullanici.rol === 'Dekanlik' && kullanici.bolumIzleme)
  const rolEtiketi = rolAdi[kullanici.rol]
  const menuOgesi = 'flex w-full items-center gap-2 px-4 py-2.5 text-left text-sm hover:bg-selcuk-zemin'

  return (
    <div ref={kutu} className="relative">
      <button data-rehber="kullanici-menusu"
        type="button"
        onClick={() => setAcik((a) => !a)}
        className="flex items-center gap-2 rounded-lg px-2 py-1.5 hover:bg-white/10"
        aria-label="Kullanıcı menüsü"
        aria-haspopup="menu"
        aria-expanded={acik}
      >
        <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-full bg-selcuk-altin text-sm font-bold text-selcuk-lacivert">
          {adminMi ? <Settings className="h-4 w-4" /> : basHarfler(kullanici.ad, kullanici.soyad)}
        </span>
        <span className="hidden text-left leading-tight md:block">
          <span className="block text-sm font-semibold">{adminMi ? 'Sistem Yönetimi' : kullanici.tamAd}</span>
          <span className="block text-xs text-white/70">{rolEtiketi}</span>
        </span>
        <ChevronDown className="h-4 w-4 text-white/80" />
      </button>

      {acik && (
        <div
          role="menu"
          className="absolute right-0 z-30 mt-2 w-64 overflow-hidden rounded-xl border border-slate-200 bg-white py-1 text-selcuk-metin shadow-lg"
        >
          <div className="border-b border-slate-100 px-4 py-3">
            <div className="truncate text-sm font-semibold">{kullanici.tamAd}</div>
            <div className="truncate text-xs text-selcuk-metin-soluk">{kullanici.eposta}</div>
            {kullanici.birim && <div className="mt-0.5 truncate text-xs text-selcuk-metin-soluk">{kullanici.birim}</div>}
          </div>
          {birimGorur && (
            <Link role="menuitem" to="/birim" className={menuOgesi} onClick={() => setAcik(false)}>
              <Building2 className="h-4 w-4 text-selcuk-mavi" /> {kullanici.rol === 'Dekanlik' ? 'Bölümleri İzleme' : 'Bölüm Panosu'}
            </Link>
          )}
          {dekanlikYonetir && (
            <Link role="menuitem" to="/yonetim/kullanicilar" className={menuOgesi} onClick={() => setAcik(false)}>
              <Settings className="h-4 w-4 text-selcuk-mavi" /> Dekanlık İşlemleri
            </Link>
          )}
          {!yoneticiMi && !dekanlikYonetir && hesapYonetir && (
            <Link role="menuitem" to="/yonetim/kullanicilar" className={menuOgesi} onClick={() => setAcik(false)}>
              <Settings className="h-4 w-4 text-selcuk-mavi" /> Bölüm Yönetimi
            </Link>
          )}
          {dersVerir && (
            <Link role="menuitem" to="/panom" className={menuOgesi} onClick={() => setAcik(false)}>
              <BookOpen className="h-4 w-4 text-selcuk-mavi" /> Derslerim
            </Link>
          )}
          {/* Çöp kutusu kişinin kendi dersleri içindir; dekan ve bölüm başkanı ona Derslerim sayfasından ulaşır */}
          {dersVerir && !dekanlikYonetir && kullanici.rol !== 'BolumBaskani' && (
            <Link role="menuitem" to="/cop-kutusu" className={menuOgesi} onClick={() => setAcik(false)}>
              <Trash2 className="h-4 w-4 text-selcuk-mavi" /> Çöp Kutusu
            </Link>
          )}
          {/* Dekanlık aynı kayıtları Dekanlık İşlemleri → İşlem Kayıtları'nda görür */}
          {(dersVerir || birimGorur) && !dekanlikYonetir && (
            <Link role="menuitem" to="/islem-gecmisi" className={menuOgesi} onClick={() => setAcik(false)}>
              <History className="h-4 w-4 text-selcuk-mavi" /> İşlem Geçmişi
            </Link>
          )}
          {yoneticiMi && (
            <Link role="menuitem" to="/yonetim" className={menuOgesi} onClick={() => setAcik(false)}>
              <Settings className="h-4 w-4 text-selcuk-mavi" /> Sistem Yönetimi
            </Link>
          )}
          <Link role="menuitem" to="/rehber" className={menuOgesi} onClick={() => setAcik(false)}>
            <BookOpenCheck className="h-4 w-4 text-selcuk-mavi" /> Sistem Rehberi
          </Link>
          <Link role="menuitem" to="/sifre-degistir" className={menuOgesi} onClick={() => setAcik(false)}>
            <KeyRound className="h-4 w-4 text-selcuk-mavi" /> Şifre Değiştir
          </Link>
          <button role="menuitem" type="button" onClick={cikisYap} className={`${menuOgesi} border-t border-slate-100 text-red-600`}>
            <LogOut className="h-4 w-4" /> Çıkış Yap
          </button>
        </div>
      )}
    </div>
  )
}
