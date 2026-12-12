import { ShieldCheck } from 'lucide-react'
import Sayfa from '../components/layout/Sayfa'

const envanter: { veri: string; kimin: string; amac: string; erisim: string; sure: string }[] = [
  { veri: 'Öğrenci numarası, ad soyad', kimin: 'Öğrenci', amac: 'Sınav sonucunun öğrenciyle eşleştirilmesi', erisim: 'Dersin öğretim elemanları; toplu raporlarda maskelenir', sure: 'Dönem arşivlendikten sonra saklama süresi dolunca anonimleştirilir' },
  { veri: 'Optik cevaplar, soru puanları, sınav ve bileşen notları', kimin: 'Öğrenci', amac: 'Ölçme-değerlendirme, öğrenme ve program çıktısı analizi', erisim: 'Dersin öğretim elemanları; bölüm başkanı ve dekanlık kimliksiz görür', sure: 'Kimlik anonimleştirilse de istatistik için kimliksiz kalır' },
  { veri: 'Not değişikliği geçmişi (eski/yeni puan, gerekçe)', kimin: 'Öğrenci, öğretim elemanı', amac: 'Hesap verebilirlik ve denetim', erisim: 'Dersin öğretim elemanları', sure: 'Değiştirilemez; öğrenci kimliği anonimleştirmeyle maskelenir' },
  { veri: 'Ad soyad, unvan, e-posta, personel no, şifre özeti', kimin: 'Kullanıcı (personel)', amac: 'Kimlik doğrulama ve yetkilendirme', erisim: 'Hesabı yöneten bir üst kademe (bilgi işlem, dekanlık veya bölüm başkanı)', sure: 'Hesap kullanıldığı sürece; şifre yalnızca tek yönlü özet olarak' },
  { veri: 'İşlem kayıtları (kim, ne zaman, ne yaptı, IP)', kimin: 'Kullanıcı', amac: 'Bilgi güvenliği ve denetim', erisim: 'Bilgi işlem (ders ve not kayıtları hariç), dekanlık, bölüm başkanı ve öğretim elemanı kendi kapsamında', sure: 'Değiştirilemez; yasal saklama yükümlülüğü' },
  { veri: 'Yapay zekâya gönderilen veriler', kimin: 'Öğrenci, soru', amac: 'Cevap anahtarı, çıktı eşleştirme ve iyileştirme önerisi', erisim: 'Kimliksizleştirilerek gönderilir; çağrı kaydı tutulur', sure: 'Çağrı kayıtları değiştirilemez' },
]

/** KVKK aydınlatma metni ve kişisel veri envanteri (tüm kullanıcılar okuyabilir). */
export default function KvkkAydinlatma() {
  return (
    <Sayfa breadcrumb={[{ etiket: 'Sınav Değerlendirme Sistemi', yol: '/' }, { etiket: 'KVKK Aydınlatma Metni' }]}>
      <h1 className="flex items-center gap-2 text-2xl font-bold text-selcuk-lacivert"><ShieldCheck className="h-6 w-6" /> KVKK Aydınlatma Metni</h1>
      <div className="mt-4 max-w-4xl space-y-3 text-sm leading-relaxed">
        <p>
          Sınav Değerlendirme Sistemi, 6698 sayılı Kişisel Verilerin Korunması Kanunu kapsamında veri sorumlusu Selçuk Üniversitesi adına,
          ölçme-değerlendirme, öğrenme çıktısı ve program çıktısı analizi ile akreditasyon (MÜDEK) raporlaması amaçlarıyla kişisel veri işler.
          Veriler yalnızca bu amaçlarla ve görev gereği yetkili kişilerce işlenir; üçüncü kişilere aktarılmaz.
        </p>
        <p>
          <b>Güvenlik önlemleri:</b> ders ve bölüm bazında erişim kontrolü, şifrelerin tek yönlü özetle saklanması, toplu raporlarda öğrenci kimliğinin
          gizlenmesi, değiştirilemez işlem ve not değişikliği kayıtları, yapay zekâya kimliksizleştirilmiş veri gönderilmesi, düzenli ve doğrulanmış yedekleme.
        </p>
        <p>
          <b>Haklarınız (KVKK m.11):</b> kişisel verilerinizin işlenip işlenmediğini öğrenme, bilgi talep etme, düzeltilmesini veya silinmesini isteme.
          Talepler bölüm sekreterliği aracılığıyla iletilir; fakültenin dekanlığı kişisel veri dökümünü çıkarır veya kimliği anonimleştirir.
        </p>
      </div>
      <section className="kart mt-6 overflow-x-auto">
        <h2 className="border-b border-slate-100 px-5 py-3 font-bold text-selcuk-lacivert">Kişisel Veri Envanteri</h2>
        <table className="w-full min-w-[860px] text-sm">
          <thead className="text-left text-xs font-semibold text-selcuk-metin-soluk">
            <tr className="border-b border-slate-100"><th className="px-5 py-2">Veri</th><th className="px-3 py-2">İlgili kişi</th><th className="px-3 py-2">Amaç</th><th className="px-3 py-2">Erişim</th><th className="px-3 py-2">Saklama</th></tr>
          </thead>
          <tbody>
            {envanter.map((e) => (
              <tr key={e.veri} className="border-b border-slate-100 align-top last:border-0">
                <td className="px-5 py-2.5 font-semibold">{e.veri}</td><td className="px-3 py-2.5 text-xs">{e.kimin}</td>
                <td className="px-3 py-2.5 text-xs">{e.amac}</td><td className="px-3 py-2.5 text-xs">{e.erisim}</td><td className="px-3 py-2.5 text-xs">{e.sure}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </section>
    </Sayfa>
  )
}
