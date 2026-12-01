import { useState } from 'react'
import { Check, Copy, KeyRound } from 'lucide-react'

/**
 * Yeni hesap veya onaylanan şifre sıfırlama sonrası üretilen geçici şifre. Sunucu şifrenin yalnızca özetini tutar,
 * bu yüzden şifre bu pencere kapanınca bir daha gösterilemez.
 */
export default function GeciciSifreKutusu({ eposta, sifre }: { eposta: string; sifre: string }) {
  const [kopyalandi, setKopyalandi] = useState(false)
  const kopyala = async () => {
    try {
      await navigator.clipboard.writeText(sifre)
      setKopyalandi(true)
      setTimeout(() => setKopyalandi(false), 2000)
    } catch {
      setKopyalandi(false)
    }
  }

  return (
    <div className="space-y-3">
      <div className="rounded-xl border border-selcuk-altin bg-amber-50/60 p-4">
        <div className="text-xs font-semibold text-selcuk-metin-soluk">{eposta} için geçici şifre</div>
        <div className="mt-2 flex items-center gap-3">
          <KeyRound className="h-5 w-5 shrink-0 text-selcuk-mavi" />
          <code className="select-all font-mono text-xl font-bold tracking-wider text-selcuk-lacivert">{sifre}</code>
          <button type="button" onClick={kopyala} className="btn-ikincil ml-auto px-3 py-1.5 text-sm">
            {kopyalandi ? <Check className="h-4 w-4 text-emerald-600" /> : <Copy className="h-4 w-4" />}
            {kopyalandi ? 'Kopyalandı' : 'Kopyala'}
          </button>
        </div>
      </div>
      <p className="text-sm text-selcuk-metin-soluk">
        Bu şifreyi kullanıcıya güvenli bir yolla iletin. Güvenlik nedeniyle <b>bir daha gösterilmeyecek</b>; kullanıcı ilk girişte
        kendi şifresini belirlemek zorundadır.
      </p>
    </div>
  )
}
