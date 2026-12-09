import SayfaIskeleti from './SayfaIskeleti'
import KullaniciMenusu from './KullaniciMenusu'
import RehberDugmesi from '../rehber/RehberDugmesi'
import type { BreadcrumbOge } from './Breadcrumb'

/** Giriş yapılmış sayfalar için: kurumsal iskelet + üst barda kullanıcı menüsü. */
export default function Sayfa({ breadcrumb, children }: { breadcrumb: BreadcrumbOge[]; children: React.ReactNode }) {
  return (
    <SayfaIskeleti breadcrumb={breadcrumb} ustBarSag={<div className="flex items-center gap-2 sm:gap-3"><RehberDugmesi /><KullaniciMenusu /></div>}>
      {children}
    </SayfaIskeleti>
  )
}
