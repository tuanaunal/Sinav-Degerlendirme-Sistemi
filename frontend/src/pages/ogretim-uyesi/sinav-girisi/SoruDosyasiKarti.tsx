import { useRef, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { AlertTriangle, ArrowDownToLine, Bot, ChevronDown, Download, FileText, FileUp, Loader2, Trash2 } from 'lucide-react'
import { PdfOnizleDugmesi } from '../../../components/BelgeOnizleme'
import { Uyari } from '../../../components/form'
import { api, dosyaIndir, hataMesaji } from '../../../lib/api'
import { tarihSaat } from '../../../lib/bicim'
import { puanYaz, type AnahtarOnerisi, type SinavBilgisi } from '../../../lib/sinav'

interface SoruDosyasiBilgisi {
  dosyaAdi: string
  mimeTuru: string
  boyut: number
  yuklemeTarihi: string
  yukleyenAdi: string
  oneri: AnahtarOnerisi | null
}

const boyutYaz = (b: number) => (b < 1024 * 1024 ? `${Math.ceil(b / 1024)} KB` : `${(b / 1024 / 1024).toLocaleString('tr-TR', { maximumFractionDigits: 1 })} MB`)

/**
 * 2. adım: soru dosyası (PDF/Word) ve yapay zekâ ile cevap anahtarı önerisi. Öneri yalnızca öneridir: "Anahtara Aktar"
 * düzenleyiciyi doldurur; anahtar, öğretim elemanı düzeltip kaydedene kadar kesinleşmez.
 */
export function SoruDosyasiKarti({ sinav, aktar }: { sinav: SinavBilgisi; aktar: (o: AnahtarOnerisi) => void }) {
  const queryClient = useQueryClient()
  const anahtar = ['sinav', sinav.id, 'soru-dosyasi']
  const dosya = useQuery({
    queryKey: anahtar,
    // Dosya yoksa API 204 (boş gövde) döndürür
    queryFn: async () => ((await api.get<SoruDosyasiBilgisi | ''>(`/sinavlar/${sinav.id}/soru-dosyasi`)).data || null),
  })
  const input = useRef<HTMLInputElement>(null)
  const [onay, setOnay] = useState(false)
  const [acik, setAcik] = useState(true)
  const [hata, setHata] = useState<string | null>(null)

  const yukle = useMutation({
    meta: { bildirim: 'Soru dosyası yüklendi' },
    mutationFn: async (f: File) => {
      const form = new FormData()
      form.append('dosya', f)
      return (await api.post<SoruDosyasiBilgisi>(`/sinavlar/${sinav.id}/soru-dosyasi`, form)).data
    },
    onSuccess: (d) => {
      queryClient.setQueryData(anahtar, d)
      setOnay(false)
      // A dosyası değişince diğer kitapçıkların eşleştirme önerileri geçersizleşir
      queryClient.invalidateQueries({ queryKey: anahtar })
    },
  })
  const sil = useMutation({
    meta: { bildirim: 'Soru dosyası kaldırıldı' },
    mutationFn: async () => api.delete(`/sinavlar/${sinav.id}/soru-dosyasi`),
    onSuccess: () => queryClient.setQueryData(anahtar, null),
  })
  const ayristir = useMutation({
    mutationFn: async () => (await api.post<AnahtarOnerisi>(`/sinavlar/${sinav.id}/soru-dosyasi/ayristir`, { kisiselVeriYokOnayi: onay })).data,
    onSuccess: (o) => { queryClient.setQueryData(anahtar, (d: SoruDosyasiBilgisi | null) => (d ? { ...d, oneri: o } : d)); setAcik(true) },
  })

  const d = dosya.data
  const o = d?.oneri
  const pdf = d?.mimeTuru === 'application/pdf'
  const cevapli = o?.sorular.filter((s) => s.cevap).length ?? 0
  const okunamayan = o?.sorular.filter((s) => s.okunamadi).length ?? 0

  return (
    <section data-rehber="sinav2-soru-dosyasi" className="mb-5 rounded-xl border border-indigo-200 bg-indigo-50/40 p-4 sm:p-5">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h3 className="flex items-center gap-2 font-bold text-selcuk-lacivert"><Bot className="h-5 w-5 text-indigo-600" /> Soru Dosyasından Ayrıştır <span className="text-xs font-normal text-selcuk-metin-soluk">(isteğe bağlı)</span></h3>
          <p className="mt-0.5 max-w-3xl text-sm text-selcuk-metin-soluk">
            Soru dosyasını (PDF veya Word) yükleyin; yapay zekâ soruları, seçenekleri, cevapları ve puanları önerir. Belgede olmayan cevap
            uydurulmaz, boş bırakılır. Öneriyi aşağıdaki anahtara aktarıp kontrol ettikten sonra kaydettiğinizde kesinleşir.
            Birden çok kitapçık varsa buraya A kitapçığının dosyası yüklenir.
          </p>
        </div>
        <input ref={input} type="file" accept=".pdf,.docx" hidden onChange={(e) => { if (e.target.files?.[0]) yukle.mutate(e.target.files[0]); e.target.value = '' }} />
        <button className="btn-ikincil px-3 py-1.5 text-sm" disabled={yukle.isPending} onClick={() => input.current?.click()}>
          {yukle.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <FileUp className="h-4 w-4" />} {d ? 'Dosyayı Değiştir' : 'Soru Dosyası Yükle'}
        </button>
      </div>

      {yukle.isError && <div className="mt-3"><Uyari tur="hata">{hataMesaji(yukle.error)}</Uyari></div>}
      {hata && <div className="mt-3"><Uyari tur="hata">{hata}</Uyari></div>}

      {d && (
        <div className="mt-3 space-y-3">
          <div className="flex flex-wrap items-center gap-3 rounded-lg border border-slate-200 bg-white px-3 py-2 text-sm">
            <FileText className="h-5 w-5 text-indigo-600" />
            <span className="font-semibold">{d.dosyaAdi}</span>
            <span className="text-xs text-selcuk-metin-soluk">{boyutYaz(d.boyut)} · {tarihSaat(d.yuklemeTarihi)} · {d.yukleyenAdi}</span>
            <span className="ml-auto flex gap-1">
              {pdf && <PdfOnizleDugmesi yol={`/sinavlar/${sinav.id}/soru-dosyasi/indir`} ad={d.dosyaAdi} etiket="Soru dosyasını önizle" />}
              <button className="rounded p-1.5 text-slate-500 hover:bg-slate-100" title="İndir" aria-label="Soru dosyasını indir"
                onClick={() => { setHata(null); dosyaIndir(`/sinavlar/${sinav.id}/soru-dosyasi/indir`, d.dosyaAdi).catch((e) => setHata(hataMesaji(e))) }}>
                <Download className="h-4 w-4" />
              </button>
              <button className="rounded p-1.5 text-red-600 hover:bg-red-50" title="Kaldır" aria-label="Soru dosyasını kaldır" disabled={sil.isPending} onClick={() => sil.mutate()}>
                <Trash2 className="h-4 w-4" />
              </button>
            </span>
          </div>

          <div className="flex flex-wrap items-center justify-between gap-3">
            <label className="flex max-w-2xl items-start gap-2 text-sm">
              <input type="checkbox" className="mt-0.5 h-4 w-4 accent-selcuk-altin" checked={onay} onChange={(e) => setOnay(e.target.checked)} />
              <span>
                Bu dosya öğrenci kişisel verisi içermiyor; yapay zekâya gönderilmesini onaylıyorum.
                <span className="block text-xs text-selcuk-metin-soluk">
                  {pdf ? 'PDF; görsel, denklem ve tabloları korumak için olduğu gibi gönderilir (içeriği maskelenemez).'
                    : 'Word dosyasının metni çıkarılır; öğrenci numarası, e-posta ve öğretim elemanı adları maskelenerek gönderilir.'}
                </span>
              </span>
            </label>
            <button className="btn-mavi" disabled={!onay || ayristir.isPending} onClick={() => ayristir.mutate()}>
              {ayristir.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Bot className="h-4 w-4" />} {o ? 'Yeniden Ayrıştır' : 'Yapay Zekâ ile Ayrıştır'}
            </button>
          </div>
          {ayristir.isError && <Uyari tur="hata">{hataMesaji(ayristir.error)}</Uyari>}

          {o && (
            <div className="rounded-xl border border-slate-200 bg-white">
              <button className="flex w-full flex-wrap items-center gap-x-4 gap-y-1 p-3 text-left" onClick={() => setAcik(!acik)} aria-expanded={acik}>
                <span className="font-semibold">Öneri: {o.sorular.length} soru, {cevapli} cevap</span>
                {okunamayan > 0 && <span className="flex items-center gap-1 text-xs font-semibold text-amber-700"><AlertTriangle className="h-3.5 w-3.5" /> {okunamayan} soru kısmen okunamadı</span>}
                <span className="text-xs text-selcuk-metin-soluk">model {o.model} · {tarihSaat(o.tarih)}</span>
                <ChevronDown className={`ml-auto h-4 w-4 transition ${acik ? 'rotate-180' : ''}`} />
              </button>
              {acik && (
                <div className="border-t border-slate-100 p-3">
                  {o.uyarilar.length > 0 && (
                    <div className="mb-3"><Uyari tur="uyari"><ul className="list-disc pl-4">{o.uyarilar.map((u) => <li key={u}>{u}</li>)}</ul></Uyari></div>
                  )}
                  {o.sorular.length > 0 && (
                    <div className="max-h-80 overflow-auto rounded-lg border border-slate-100">
                      <table className="w-full min-w-[640px] text-sm">
                        <thead className="sticky top-0 bg-slate-50 text-left text-xs text-selcuk-metin-soluk">
                          <tr><th className="px-3 py-2">No</th><th className="px-3 py-2">Soru ve seçenekler</th><th className="px-3 py-2 text-center">Cevap</th><th className="px-3 py-2 text-right">Puan</th></tr>
                        </thead>
                        <tbody>
                          {o.sorular.map((s) => (
                            <tr key={s.soruNo} className={`border-t border-slate-100 align-top ${s.okunamadi || !s.cevap ? 'bg-amber-50/60' : ''}`}>
                              <td className="px-3 py-2 font-semibold">{s.soruNo}</td>
                              <td className="px-3 py-2">
                                <div>{s.metin || <i className="text-slate-400">metin yok</i>}</div>
                                {s.secenekler.length > 0 && (
                                  <div className="mt-1 flex flex-wrap gap-x-3 text-xs text-selcuk-metin-soluk">
                                    {s.secenekler.map((x) => <span key={x.harf} className={x.harf && s.cevap.includes(x.harf) ? 'font-semibold text-emerald-700' : ''}>{x.harf}) {x.metin}</span>)}
                                  </div>
                                )}
                                {(s.okunamadi || s.not) && <div className="mt-1 flex items-center gap-1 text-xs text-amber-800"><AlertTriangle className="h-3.5 w-3.5" /> {s.not || 'Kısmen okunamadı'}</div>}
                              </td>
                              <td className="px-3 py-2 text-center font-bold">{s.cevap || <span className="text-xs font-semibold text-amber-700">bulunamadı</span>}</td>
                              <td className="px-3 py-2 text-right">{s.puan ? puanYaz(s.puan) : '—'}</td>
                            </tr>
                          ))}
                        </tbody>
                      </table>
                    </div>
                  )}
                  <div className="mt-3 flex flex-wrap items-center justify-between gap-3">
                    <p className="text-xs text-selcuk-metin-soluk">Aktarınca aşağıdaki A kitapçığı cevapları{o.sorular.every((s) => s.puan) ? ' ve soru puanları' : ''} dolar; kontrol edip "Kaydet ve İleri" ile onaylayın.</p>
                    <button className="btn-birincil px-3 py-1.5 text-sm" disabled={cevapli === 0} onClick={() => aktar(o)}>
                      <ArrowDownToLine className="h-4 w-4" /> Anahtara Aktar
                    </button>
                  </div>
                </div>
              )}
            </div>
          )}
        </div>
      )}
    </section>
  )
}
