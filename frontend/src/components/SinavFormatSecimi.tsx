import { useNavigate } from 'react-router-dom'
import { FilePenLine, Layers, ListChecks } from 'lucide-react'
import Modal from './Modal'
import { sinavFormatiAdi, type SinavFormati } from '../lib/dersler'

/**
 * "… için sınav giriş türü seçin": çoktan seçmeli, açık uçlu veya karma. Vize/final/bütünleme kartlarından ve değerlendirme planındaki
 * kısa sınav, ödev, proje gibi bileşenlerden açılır. yol: sınavın adres anahtarı ("vize", "bilesen-12").
 */
export default function SinavFormatSecimi({ dersId, yol, ad, kapat }: { dersId: number; yol: string; ad: string; kapat: () => void }) {
  const navigate = useNavigate()
  const secenekler: { format: SinavFormati; Ikon: typeof ListChecks; aciklama: string }[] = [
    { format: 'CoktanSecmeli', Ikon: ListChecks, aciklama: 'Optik ve cevap anahtarı ile otomatik puanlama yapın.' },
    { format: 'AcikUclu', Ikon: FilePenLine, aciklama: 'Açık uçlu değerlendirme için soru bazlı puanları girin.' },
    { format: 'Karma', Ikon: Layers, aciklama: 'Test soruları optikten, klasik sorular Excel ile puanlanır; sınav puanı ikisinin toplamıdır.' },
  ]
  return (
    <Modal
      baslik={`${ad} için sınav giriş türü seçin`}
      aciklama="Devam etmeden önce hangi sınav türü ile ilerleyeceğinizi belirleyin."
      kapat={kapat}
    >
      <div className="space-y-3">
        {secenekler.map(({ format, Ikon, aciklama }) => (
          <button
            key={format}
            type="button"
            onClick={() => navigate(`/dersler/${dersId}/sinav/${yol}/yeni?format=${format === 'CoktanSecmeli' ? 'coktan-secmeli' : format === 'Karma' ? 'karma' : 'acik-uclu'}`)}
            className="flex w-full items-start gap-4 rounded-xl border border-slate-200 p-4 text-left transition-colors hover:border-selcuk-altin hover:bg-amber-50/50 focus:outline-none focus:ring-2 focus:ring-selcuk-altin"
          >
            <span className="flex h-10 w-10 shrink-0 items-center justify-center rounded-lg bg-selcuk-mavi-acik text-selcuk-mavi">
              <Ikon className="h-5 w-5" />
            </span>
            <span>
              <span className="block font-semibold">{sinavFormatiAdi[format]}</span>
              <span className="block text-sm text-selcuk-metin-soluk">{aciklama}</span>
            </span>
          </button>
        ))}
      </div>
    </Modal>
  )
}
