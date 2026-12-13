import { Fragment, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { AlertTriangle, ArrowDownRight, ArrowUpRight, ChevronDown, ChevronRight, Database, EyeOff, Loader2, Pencil, Repeat, Search } from 'lucide-react'
import RaporIndir from '../../components/RaporIndir'
import Sayfa from '../../components/layout/Sayfa'
import Modal from '../../components/Modal'
import { Uyari } from '../../components/form'
import { api, hataMesaji } from '../../lib/api'
import { bildir } from '../../lib/bildirim'
import { dersKokYolu, dersSorgulari, sinavTuruYolu, type SinavTuru } from '../../lib/dersler'
import { puanYaz, yuzdeYaz } from '../../lib/sinav'
import type { BankaListesi, BankaSorusu } from '../../lib/soruBankasi'

const yuzde = (v: number | null) => (v === null ? '—' : yuzdeYaz(v))
const sinavYolu: Record<string, SinavTuru> = { Vize: 'Vize', Final: 'Final', 'Bütünleme': 'Butunleme' }

/**
 * Dersin soru bankası: ders kodunun tüm dönemlerinde bankaya eklenmiş sorular, her kullanımın başarısı, güçlüğü ve ayırt ediciliği.
 * Soru metni yalnızca dersin öğretim elemanlarına görünür; bölüm başkanı ve dekanlık istatistikleri görür.
 */
export default function SoruBankasi() {
  const { dersId } = useParams()
  const id = Number(dersId)
  const ders = useQuery(dersSorgulari.detay(id))
  const veri = useQuery({
    queryKey: ['soru-bankasi', 'ders', id],
    queryFn: async () => (await api.get<BankaListesi>(`/soru-bankasi/dersler/${id}`)).data,
  })
  const [acik, setAcik] = useState<Record<number, boolean>>({})
  const [arama, setArama] = useState('')
  const [indirHata, setIndirHata] = useState<string | null>(null)
  const [sadeceTekrar, setSadeceTekrar] = useState(false)
  const [duzenle, setDuzenle] = useState<BankaSorusu | null>(null)

  const b = veri.data
  const filtre = arama.trim().toLocaleLowerCase('tr-TR')
  const sorular = (b?.sorular ?? []).filter((s) => (!sadeceTekrar || s.kullanimSayisi > 1)
    && (!filtre || [s.metin, s.konu, ...s.ciktilar].some((x) => x?.toLocaleLowerCase('tr-TR').includes(filtre))))
  const tekrar = b?.sorular.filter((s) => s.kullanimSayisi > 1).length ?? 0

  const breadcrumb = [
    { etiket: 'Sınav Değerlendirme Sistemi', yol: dersKokYolu(ders.data) },
    { etiket: ders.data?.ad ?? '…', yol: `/dersler/${id}` },
    { etiket: 'Soru Bankası' },
  ]

  return (
    <Sayfa breadcrumb={breadcrumb}>
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h1 className="flex items-center gap-2 text-2xl font-bold text-selcuk-lacivert"><Database className="h-6 w-6" /> Soru Bankası</h1>
          <p className="mt-1 max-w-3xl text-sm text-selcuk-metin-soluk">
            {b ? <><span className="font-mono">{b.dersKodu}</span> {b.dersAdi} — </> : null}
            ders kodunun tüm dönemlerinde bankaya eklenen sorular ve her kullanımdaki başarıları. Sorular sınav analizi ekranından eklenir.
          </p>
        </div>
        {b && <RaporIndir rehber="banka-indir" yol={`/soru-bankasi/dersler/${id}/rapor`} etiket="Soru Bankası Raporu" dosyaAdi="Soru_Bankasi" onHata={setIndirHata}
          title="Sorular ve her kullanımdaki başarıları (PDF, Word, Excel)" />}
      </div>
      {indirHata && <div className="mt-3"><Uyari tur="hata">{indirHata}</Uyari></div>}
      {veri.isLoading && <div className="flex justify-center p-10"><Loader2 className="h-6 w-6 animate-spin text-selcuk-mavi" /></div>}
      {veri.isError && <div className="mt-6"><Uyari tur="hata">{hataMesaji(veri.error)}</Uyari></div>}

      {b && (
        <>
          {!b.metinGorunur && (
            <div className="mt-4"><Uyari tur="bilgi">Sınav güvenliği için soru metinleri yalnızca dersin öğretim elemanlarına açıktır; istatistikleri görüyorsunuz.</Uyari></div>
          )}
          <div data-rehber="banka-ozet" className="mt-5 flex flex-wrap items-center gap-3">
            <span className="rounded-full bg-selcuk-zemin px-3 py-1 text-sm font-semibold">{b.sorular.length} soru</span>
            <span className="inline-flex items-center gap-1 rounded-full bg-blue-50 px-3 py-1 text-sm font-semibold text-blue-800"><Repeat className="h-3.5 w-3.5" /> {tekrar} tekrar kullanılan</span>
            <div className="relative ml-auto">
              <Search className="pointer-events-none absolute left-2.5 top-2.5 h-4 w-4 text-slate-400" />
              <input className="w-64 rounded-lg border border-slate-300 py-2 pl-8 pr-3 text-sm focus:border-selcuk-mavi focus:outline-none" placeholder="Metin, konu veya ÖÇ ara"
                value={arama} onChange={(e) => setArama(e.target.value)} />
            </div>
            <label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={sadeceTekrar} onChange={(e) => setSadeceTekrar(e.target.checked)} /> Yalnızca tekrar kullanılanlar</label>
          </div>

          <section data-rehber="banka-tablo" className="kart mt-4 overflow-x-auto">
            {sorular.length === 0 ? (
              <p className="p-5 text-sm text-selcuk-metin-soluk">{b.sorular.length === 0 ? 'Bankada soru yok. Sınav analizi ekranındaki "Soru Bankası" bölümünden ekleyebilirsiniz.' : 'Eşleşen soru yok.'}</p>
            ) : (
              <table className="w-full min-w-[860px] text-sm">
                <thead className="text-left text-xs font-semibold text-selcuk-metin-soluk">
                  <tr className="border-b border-slate-100">
                    <th className="w-8 px-3 py-2" />
                    <th className="py-2 pr-3">Soru</th>
                    <th className="px-3 py-2">Kullanım</th>
                    <th className="px-3 py-2">Ortalama başarı</th>
                    <th className="px-3 py-2">Son kullanım</th>
                    <th className="px-3 py-2">Değişim</th>
                    <th className="w-10 px-3 py-2" />
                  </tr>
                </thead>
                <tbody>
                  {sorular.map((s) => (
                    <Fragment key={s.id}>
                      <tr className="cursor-pointer border-b border-slate-100 align-top hover:bg-selcuk-zemin/50" onClick={() => setAcik((o) => ({ ...o, [s.id]: !o[s.id] }))}>
                        <td className="px-3 py-3">{acik[s.id] ? <ChevronDown className="h-4 w-4" /> : <ChevronRight className="h-4 w-4" />}</td>
                        <td className="max-w-lg py-3 pr-3">
                          {s.metin === null
                            ? <span className="inline-flex items-center gap-1 text-xs italic text-slate-400"><EyeOff className="h-3.5 w-3.5" /> Metin gizli (soru #{s.id})</span>
                            : <div className="line-clamp-2">{s.metin}</div>}
                          <div className="mt-1 flex flex-wrap gap-1 text-[11px]">
                            <span className="rounded bg-slate-100 px-1.5 py-0.5">{s.tur === 'AcikUclu' ? 'Açık uçlu' : 'Çoktan seçmeli'}</span>
                            {s.konu && <span className="rounded bg-blue-50 px-1.5 py-0.5 text-blue-800">{s.konu}</span>}
                            {s.ciktilar.map((c) => <span key={c} className="rounded bg-emerald-50 px-1.5 py-0.5 text-emerald-700">{c}</span>)}
                          </div>
                          {s.uyarilar.map((u) => <div key={u} className="mt-1 flex items-center gap-1 text-xs text-amber-700"><AlertTriangle className="h-3 w-3" /> {u}</div>)}
                        </td>
                        <td className="px-3 py-3">{s.kullanimSayisi}</td>
                        <td className="px-3 py-3 font-semibold">{yuzde(s.ortalamaBasari)}</td>
                        <td className="px-3 py-3">{yuzde(s.sonBasari)}</td>
                        <td className="px-3 py-3">
                          {s.degisim === null ? <span className="text-slate-400">—</span> : (
                            <span className={`inline-flex items-center gap-0.5 font-semibold ${s.degisim > 0 ? 'text-emerald-700' : s.degisim < 0 ? 'text-red-600' : ''}`}>
                              {s.degisim > 0 ? <ArrowUpRight className="h-3.5 w-3.5" /> : s.degisim < 0 ? <ArrowDownRight className="h-3.5 w-3.5" /> : null}
                              {s.degisim > 0 ? '+' : ''}{puanYaz(s.degisim)}
                            </span>
                          )}
                        </td>
                        <td className="px-3 py-3">
                          {b.duzenleyebilir && (
                            <button className="rounded p-1 text-selcuk-metin-soluk hover:bg-slate-100" aria-label="Soruyu düzenle" onClick={(e) => { e.stopPropagation(); setDuzenle(s) }}>
                              <Pencil className="h-4 w-4" />
                            </button>
                          )}
                        </td>
                      </tr>
                      {acik[s.id] && (
                        <tr className="border-b border-slate-100 bg-selcuk-zemin/40">
                          <td />
                          <td colSpan={6} className="py-3 pr-5">
                            {s.secenekler && (
                              <ul className="mb-2 grid grid-cols-1 gap-0.5 text-xs sm:grid-cols-2">
                                {s.secenekler.map((o) => (
                                  <li key={o.harf} className={s.dogruCevap?.includes(o.harf) ? 'font-semibold text-emerald-700' : ''}>{o.harf}) {o.metin}</li>
                                ))}
                              </ul>
                            )}
                            {s.notlar && <p className="mb-2 text-xs italic text-selcuk-metin-soluk">Not: {s.notlar}</p>}
                            <table className="w-full text-xs">
                              <thead className="text-left text-selcuk-metin-soluk">
                                <tr><th className="py-1">Dönem</th><th>Sınav</th><th>Soru</th><th>Öğrenci</th><th>Başarı</th><th>Güçlük (p)</th><th>Ayırt edicilik (D)</th></tr>
                              </thead>
                              <tbody>
                                {s.kullanimlar.map((k) => (
                                  <tr key={k.sinavId} className="border-t border-slate-200">
                                    <td className="py-1">{k.donem}</td>
                                    <td>{k.erisilebilir
                                      ? <Link className="text-selcuk-mavi hover:underline" to={`/dersler/${k.dersId}/sinav/${k.yol || sinavTuruYolu(sinavYolu[k.sinav] ?? 'Vize')}/analiz`}>{k.sinav}</Link>
                                      : k.sinav}</td>
                                    <td>S{k.soruNo}</td>
                                    <td>{k.ogrenciSayisi ?? '—'}</td>
                                    <td className="font-semibold">{k.iptal ? <span className="text-red-600">iptal</span> : yuzde(k.basari)}</td>
                                    <td>{k.guclik === null ? '—' : puanYaz(k.guclik)}</td>
                                    <td>{k.ayirtEdicilik === null ? '—' : puanYaz(k.ayirtEdicilik)}</td>
                                  </tr>
                                ))}
                              </tbody>
                            </table>
                            <p className="mt-2 text-[11px] text-selcuk-metin-soluk">Değerler her kullanımın sınav analizinden hesaplanır. Ekleyen: {s.olusturanAdi}.</p>
                          </td>
                        </tr>
                      )}
                    </Fragment>
                  ))}
                </tbody>
              </table>
            )}
          </section>
        </>
      )}
      {duzenle && <SoruDuzenle soru={duzenle} kapat={() => setDuzenle(null)} />}
    </Sayfa>
  )
}

function SoruDuzenle({ soru, kapat }: { soru: BankaSorusu; kapat: () => void }) {
  const queryClient = useQueryClient()
  const [metin, setMetin] = useState(soru.metin ?? '')
  const [konu, setKonu] = useState(soru.konu ?? '')
  const [notlar, setNotlar] = useState(soru.notlar ?? '')
  const kaydet = useMutation({
    mutationFn: async () => (await api.put(`/soru-bankasi/${soru.id}`, { metin, konu, notlar })).data,
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['soru-bankasi'] })
      bildir('Soru güncellendi.')
      kapat()
    },
  })
  const alan = 'mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20'
  return (
    <Modal baslik="Banka sorusunu düzenle" aciklama={`${soru.kullanimSayisi} kullanım`} kapat={kapat}>
      <div className="space-y-3">
        {kaydet.isError && <Uyari tur="hata">{hataMesaji(kaydet.error)}</Uyari>}
        <label className="block text-sm font-semibold">Soru metni<textarea className={alan} rows={4} value={metin} onChange={(e) => setMetin(e.target.value)} /></label>
        <label className="block text-sm font-semibold">Konu<input className={alan} value={konu} maxLength={150} onChange={(e) => setKonu(e.target.value)} /></label>
        <label className="block text-sm font-semibold">Not<textarea className={alan} rows={2} value={notlar} maxLength={2000} onChange={(e) => setNotlar(e.target.value)} /></label>
        <div className="flex justify-end gap-2 pt-1">
          <button className="btn-ikincil" onClick={kapat}>Vazgeç</button>
          <button className="btn-birincil" disabled={kaydet.isPending || metin.trim().length < 5} onClick={() => kaydet.mutate()}>
            {kaydet.isPending && <Loader2 className="h-4 w-4 animate-spin" />} Kaydet
          </button>
        </div>
      </div>
    </Modal>
  )
}
