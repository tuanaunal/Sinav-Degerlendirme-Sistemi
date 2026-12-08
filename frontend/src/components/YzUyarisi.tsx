import { ShieldAlert } from 'lucide-react'

/**
 * Yapay zekâ önerisi gösterilen ekranlardaki ilke notu. Yönerge: "Yapay zekâ yalnızca öneride bulunur, hata yapabileceği kabul edilir;
 * notları kendiliğinden değiştirmez ve nihai karar öğretim elemanına aittir. Kullanılan model ve sürümü kaydedilir; yapay zekâya
 * gönderilen veriler kimliksizleştirilir."
 */
export default function YzUyarisi({ className = '' }: { className?: string }) {
  return (
    <p className={`flex items-start gap-1.5 rounded-lg bg-amber-50 px-3 py-2 text-xs text-amber-900 ${className}`}>
      <ShieldAlert className="mt-0.5 h-3.5 w-3.5 shrink-0" />
      <span>
        Yapay zekâ yalnızca öneri yapar ve <b>yanılabilir</b>; notları değiştirmez. Kaydetmeden önce kontrol edin, nihai karar sizindir.
        Öğrenci ve öğretim elemanı kimlikleri gönderilmeden önce gizlenir; kullanılan model kayda yazılır.
      </span>
    </p>
  )
}
