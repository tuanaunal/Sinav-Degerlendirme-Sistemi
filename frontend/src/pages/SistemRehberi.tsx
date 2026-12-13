import { useState } from 'react'
import { BookOpenCheck, ChevronRight, Compass, Printer } from 'lucide-react'
import Sayfa from '../components/layout/Sayfa'
import { useAuth } from '../auth/AuthContext'
import { ROL_REHBERLERI, SAYFA_REHBERLERI } from '../lib/rehber'
import type { Rol } from '../lib/roller'

const SUREC = [
  { no: 1, ad: 'Dosya Yükleme', metin: 'Optik okuyucu dosyası ve OBİS sınıf listesi' },
  { no: 2, ad: 'Cevap Anahtarı', metin: 'Kitapçık anahtarları veya soru puanları' },
  { no: 3, ad: 'Veri Eşleştirme', metin: 'Kâğıtlar öğrencilere bağlanır' },
  { no: 4, ad: 'Not Düzenleme', metin: 'Gerekçeli düzeltme, bonus, proje puanı' },
  { no: 5, ad: 'Öğrenme Çıktıları', metin: 'Her soru ölçtüğü çıktıyla eşlenir' },
  { no: 6, ad: 'Analiz ve Rapor', metin: 'İstatistikler, yapay zekâ yorumu, resmî form' },
]

/**
 * Sistem Rehberi: dört rolün kullandığı bütün ekranlar, kullanım sırasıyla. Her ekranın ne için var olduğu ve
 * üzerindeki her bölümün, düğmenin ne işe yaradığı anlatılır. İçerik sayfa turlarıyla aynı kaynaktan gelir.
 */
export default function SistemRehberi() {
  const { kullanici } = useAuth()
  const [rol, setRol] = useState<Rol>(kullanici?.rol ?? 'OgretimUyesi')
  const secili = ROL_REHBERLERI.find((r) => r.rol === rol) ?? ROL_REHBERLERI[0]

  return (
    <Sayfa breadcrumb={[{ etiket: 'Sınav Değerlendirme Sistemi', yol: '/' }, { etiket: 'Sistem Rehberi' }]}>
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <h1 className="flex items-center gap-2 text-2xl font-bold text-selcuk-lacivert"><BookOpenCheck className="h-6 w-6" /> Sistem Rehberi</h1>
          <p className="mt-1 max-w-3xl text-sm text-selcuk-metin-soluk">
            Sınav Değerlendirme Sistemi'nin dört rolü, her rolün kullandığı ekranlar ve bu ekranlardaki her bölümün, her düğmenin ne işe yaradığı.
            Bir ekran açıkken üst bardaki <b>Rehber</b> düğmesiyle o ekranın vurgulamalı turunu da başlatabilirsiniz.
          </p>
        </div>
        <button className="btn-ikincil yazdirma-gizle" onClick={() => window.print()}><Printer className="h-4 w-4" /> Yazdır / PDF</button>
      </div>

      {/* Sınav süreci */}
      <section className="kart mt-6 overflow-hidden">
        <div className="bg-selcuk-lacivert px-5 py-4 text-white sm:px-6">
          <div className="text-[11px] font-bold uppercase tracking-wider text-selcuk-altin">Uçtan uca süreç</div>
          <h2 className="mt-0.5 text-lg font-bold">Bir sınavın sistemdeki yolculuğu: 6 adım</h2>
        </div>
        <ol className="grid grid-cols-1 gap-px bg-slate-100 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-6">
          {SUREC.map((a) => (
            <li key={a.no} className="flex gap-3 bg-white p-4">
              <span className="flex h-8 w-8 shrink-0 items-center justify-center rounded-full bg-selcuk-altin text-sm font-bold text-selcuk-lacivert">{a.no}</span>
              <span>
                <span className="block text-sm font-bold text-selcuk-lacivert">{a.ad}</span>
                <span className="block text-xs text-selcuk-metin-soluk">{a.metin}</span>
              </span>
            </li>
          ))}
        </ol>
      </section>

      {/* Rol seçimi */}
      <div className="yazdirma-gizle mt-6 flex flex-wrap gap-2" role="tablist" aria-label="Rol seçimi">
        {ROL_REHBERLERI.map((r) => (
          <button key={r.rol} role="tab" aria-selected={r.rol === rol} onClick={() => setRol(r.rol)}
            className={r.rol === rol ? 'btn-birincil' : 'btn-ikincil'}>
            {r.ad}{kullanici?.rol === r.rol && <span className="ml-1 text-xs font-normal opacity-75">(siz)</span>}
          </button>
        ))}
      </div>

      <section className="kart mt-4 border-l-4 border-l-selcuk-altin p-5 sm:p-6">
        <div className="text-[11px] font-bold uppercase tracking-wider text-selcuk-mavi">Rol</div>
        <h2 className="text-xl font-bold text-selcuk-lacivert">{secili.ad}</h2>
        <p className="mt-2 max-w-4xl text-sm leading-relaxed text-selcuk-metin">{secili.ozet}</p>
        {rol === 'BolumBaskani' && (
          <p className="mt-2 text-xs text-selcuk-metin-soluk">Bölüm başkanı ders de verdiği için Öğretim Elemanı sekmesindeki bütün ekranları da kullanır.</p>
        )}
      </section>

      <div className="mt-6 grid grid-cols-1 gap-6 lg:grid-cols-[240px_1fr]">
        {/* İçindekiler */}
        <nav aria-label="İçindekiler" className="yazdirma-gizle hidden lg:block">
          <div className="kart sticky top-4 p-3">
            <div className="px-2 pb-2 text-[11px] font-bold uppercase tracking-wider text-selcuk-metin-soluk">Ekranlar</div>
            <ol className="space-y-0.5">
              {secili.sayfalar.map((a, i) => (
                <li key={a}>
                  <a href={`#rehber-${a}`} className="flex items-start gap-2 rounded-lg px-2 py-1.5 text-sm hover:bg-selcuk-zemin">
                    <span className="w-5 shrink-0 text-right text-xs font-bold text-selcuk-mavi">{i + 1}.</span>
                    <span className="leading-snug">{SAYFA_REHBERLERI[a].baslik}</span>
                  </a>
                </li>
              ))}
            </ol>
          </div>
        </nav>

        <div className="min-w-0 space-y-5">
          {secili.sayfalar.map((anahtar, i) => {
            const r = SAYFA_REHBERLERI[anahtar]
            return (
              <article key={anahtar} id={`rehber-${anahtar}`} className="kart scroll-mt-4 overflow-hidden" style={{ breakInside: 'avoid-page' }}>
                <header className="flex items-start gap-4 border-b border-slate-100 bg-selcuk-zemin/60 px-5 py-4 sm:px-6">
                  <span className="flex h-10 w-10 shrink-0 items-center justify-center rounded-xl bg-selcuk-lacivert text-sm font-bold text-selcuk-altin">{i + 1}</span>
                  <div className="min-w-0">
                    <h3 className="text-lg font-bold text-selcuk-lacivert">{r.baslik}</h3>
                    <p className="mt-1 text-sm leading-relaxed text-selcuk-metin">{r.aciklama}</p>
                  </div>
                </header>
                <ol className="divide-y divide-slate-100">
                  {r.adimlar.map((a, j) => (
                    <li key={`${a.hedef ?? ''}-${j}`} className="flex gap-3 px-5 py-3 sm:px-6">
                      <ChevronRight className="mt-0.5 h-4 w-4 shrink-0 text-selcuk-altin-koyu" />
                      <div className="min-w-0">
                        <div className="text-sm font-semibold text-selcuk-lacivert">{a.baslik}</div>
                        <p className="mt-0.5 text-sm leading-relaxed text-selcuk-metin-soluk">{a.aciklama}</p>
                      </div>
                    </li>
                  ))}
                </ol>
              </article>
            )
          })}
          <p className="flex items-center gap-2 text-xs text-selcuk-metin-soluk">
            <Compass className="h-4 w-4 text-selcuk-mavi" /> İpucu: ekranların turunu kapattıktan sonra istediğiniz zaman üst bardaki Rehber düğmesinden yeniden başlatabilirsiniz.
          </p>
        </div>
      </div>
    </Sayfa>
  )
}
