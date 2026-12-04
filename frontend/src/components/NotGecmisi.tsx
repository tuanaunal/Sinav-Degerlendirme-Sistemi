import { History } from 'lucide-react'
import { tarihSaat } from '../lib/bicim'
import { puanYaz } from '../lib/sinav'
import { degisiklikTuruAdi, GEREKCE_EN_AZ, type NotDegisiklik } from '../lib/notGecmisi'

/** Zorunlu gerekçe alanı; not değiştiren her işlemde kullanılır. */
export function GerekceAlani({ deger, degistir, ornek, etiket = 'Değişiklik gerekçesi' }: {
  deger: string; degistir: (g: string) => void; ornek?: string; etiket?: string
}) {
  const kisa = deger.length > 0 && deger.trim().length < GEREKCE_EN_AZ
  return (
    <label className="block text-sm font-semibold text-selcuk-metin">
      {etiket} <span className="text-red-600">*</span>
      <textarea rows={2} maxLength={500} value={deger} onChange={(e) => degistir(e.target.value)} placeholder={ornek}
        className={`mt-1 w-full rounded-lg border px-3 py-2 text-sm font-normal focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20 ${kisa ? 'border-red-400' : 'border-slate-300 focus:border-selcuk-mavi'}`} />
      <span className={`mt-0.5 block text-xs font-normal ${kisa ? 'text-red-600' : 'text-selcuk-metin-soluk'}`}>
        {kisa ? `En az ${GEREKCE_EN_AZ} karakter yazın.` : 'Gerekçe, eski ve yeni değerle birlikte değişiklik geçmişine kalıcı olarak kaydedilir.'}
      </span>
    </label>
  )
}

/** Değişiklik geçmişi tablosu (yeniden eskiye). ogrenciGoster=false ise tek öğrencinin geçmişidir. */
export function NotGecmisiTablosu({ kayitlar, ogrenciGoster = true }: { kayitlar: NotDegisiklik[]; ogrenciGoster?: boolean }) {
  if (kayitlar.length === 0) {
    return (
      <div className="flex flex-col items-center gap-2 rounded-xl border border-dashed border-slate-300 p-6 text-sm text-selcuk-metin-soluk">
        <History className="h-5 w-5" /> Henüz not değişikliği yapılmadı.
      </div>
    )
  }
  return (
    <div className="max-h-[60vh] overflow-auto rounded-xl border border-slate-200">
      <table className="w-full min-w-[640px] text-left text-sm">
        <thead className="sticky top-0 bg-slate-50 text-xs text-selcuk-metin-soluk">
          <tr>
            <th className="px-3 py-2">Tarih</th>
            {ogrenciGoster && <th className="px-3 py-2">Öğrenci</th>}
            <th className="px-3 py-2">İşlem</th>
            <th className="px-3 py-2 text-center">Eski → Yeni</th>
            <th className="px-3 py-2">Gerekçe</th>
            <th className="px-3 py-2">Kullanıcı</th>
          </tr>
        </thead>
        <tbody>
          {kayitlar.map((k) => (
            <tr key={k.id} className="border-t border-slate-100 align-top">
              <td className="whitespace-nowrap px-3 py-2 text-xs">{tarihSaat(k.tarih)}</td>
              {ogrenciGoster && (
                <td className="px-3 py-2"><div className="font-mono text-xs">{k.ogrenciNo}</div><div className="text-xs font-semibold">{k.adSoyad}</div></td>
              )}
              <td className="whitespace-nowrap px-3 py-2 text-xs">{degisiklikTuruAdi[k.tur]}</td>
              <td className="whitespace-nowrap px-3 py-2 text-center">
                <span className="text-slate-500">{k.eskiPuan === null ? '—' : puanYaz(k.eskiPuan)}</span>
                {' → '}
                <b className={k.yeniPuan !== null && k.eskiPuan !== null && k.yeniPuan < k.eskiPuan ? 'text-red-700' : 'text-emerald-700'}>
                  {k.yeniPuan === null ? 'silindi' : puanYaz(k.yeniPuan)}
                </b>
              </td>
              <td className="px-3 py-2 text-xs">{k.gerekce}</td>
              <td className="whitespace-nowrap px-3 py-2 text-xs">{k.kullaniciAdi}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
