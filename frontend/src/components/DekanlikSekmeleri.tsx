import { Link, NavLink, useLocation } from 'react-router-dom'
import { Eye, Settings, SlidersHorizontal } from 'lucide-react'
import { useAuth } from '../auth/AuthContext'

/**
 * Dekanlık ekranının iki bölümü: kendi işlemleri ve bölümleri izleme (salt okunur). İzleme kapatıldıysa sekme gösterilmez.
 * Dekanlık dışındaki rollerde hiçbir şey çizmez.
 */
export default function DekanlikSekmeleri() {
  const { kullanici } = useAuth()
  const { pathname } = useLocation()
  if (kullanici?.rol !== 'Dekanlik') return null
  const sekmeler = [
    { yol: '/yonetim', ad: 'Dekanlık İşlemleri', Ikon: Settings },
    ...(kullanici.bolumIzleme ? [{ yol: '/birim', ad: 'Bölümleri İzleme', Ikon: Eye }] : []),
  ]
  return (
    <div data-rehber="dekanlik-sekmeler" className="mb-6 flex flex-wrap items-end gap-x-2 gap-y-2 border-b border-slate-200">
      <nav aria-label="Dekanlık bölümleri" className="flex gap-1">
        {sekmeler.map(({ yol, ad, Ikon }) => (
          <NavLink key={yol} to={yol}
            className={`-mb-px flex items-center gap-2 border-b-[3px] px-4 py-3 text-sm font-bold ${
              pathname.startsWith(yol) ? 'border-selcuk-altin text-selcuk-lacivert' : 'border-transparent text-selcuk-metin-soluk hover:text-selcuk-lacivert'
            }`}>
            <Ikon className="h-4 w-4" /> {ad}
          </NavLink>
        ))}
      </nav>
      <Link to="/yonetim/ekran-tercihi" className="ml-auto flex items-center gap-1.5 px-2 py-3 text-xs font-semibold text-selcuk-mavi hover:underline">
        <SlidersHorizontal className="h-3.5 w-3.5" /> Ekran tercihi
      </Link>
    </div>
  )
}
