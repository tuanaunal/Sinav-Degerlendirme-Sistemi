import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Bot, CheckCircle2, ClipboardPlus, Loader2, XCircle } from 'lucide-react'
import { BolumBasligi } from './RaporIndir'
import { Uyari } from './form'
import YzUyarisi from './YzUyarisi'
import { api, hataMesaji } from '../lib/api'
import { onlemSorgusu } from '../lib/onlemler'

interface Dayanak { tur: string; sinav: string | null; ciktiNo: number | null; deger: number; gercekDeger: number | null; tutarli: boolean }
interface DonemOnerisi {
  baslik: string; metin: string; hedefTuru: 'OgrenmeCiktisi' | 'Genel'; ciktiNo: number | null
  dayanaklar: Dayanak[]; tutarli: boolean; tutarlilikNotu: string | null
}
interface DonemYorumu {
  yorum: string; oneriler: DonemOnerisi[]; model: string; cagriId: number; tarih: string; yazan: string | null
  tutarli: boolean; tutarsizliklar: string[]; denetlenenSayi: number; oncekiDonem: string | null
}

const sayi = (d: number) => d.toLocaleString('tr-TR', { maximumFractionDigits: 2 })
const YUZDE = new Set(['donemBasari', 'sinavBasari', 'ciktiDonemBasari', 'ciktiSinavBasari', 'oncekiDonemBasari', 'oncekiCiktiBasari'])
function dayanakMetni(d: Dayanak) {
  const ad: Record<string, string> = {
    donemOrtalama: 'Dönem ortalaması', donemBasari: 'Dönem başarı oranı', sinavOrtalama: `${d.sinav} ortalaması`, sinavBasari: `${d.sinav} başarı oranı`,
    ciktiDonemBasari: `ÖÇ${d.ciktiNo} dönem başarısı`, ciktiSinavBasari: `ÖÇ${d.ciktiNo} ${d.sinav} başarısı`, oncekiDonemOrtalama: 'Önceki dönem ortalaması',
    oncekiDonemBasari: 'Önceki dönem başarı oranı', oncekiCiktiBasari: `Önceki dönem ÖÇ${d.ciktiNo} başarısı`,
  }
  return `${ad[d.tur] ?? d.tur} ${YUZDE.has(d.tur) ? '%' : ''}${sayi(d.deger)}`
}

/**
 * Dönem değerlendirmesinde yapay zekâ yorumu ve dönem önerileri. Hocanın şartı: yapay zekâ analiz ve değerlendirmede aktif
 * kullanılır. Sayılar dönem analiziyle karşılaştırılır; öneriler isteğe bağlı olarak sürekli iyileştirme (MÜDEK) önlemine dönüştürülür.
 * Dersin ekibi üretir; bölüm başkanı ve dekanlık son yorumu okur.
 */
export default function DonemYapayZekaYorumu({ dersId, ekip }: { dersId: number; ekip: boolean }) {
  const istemci = useQueryClient()
  const anahtar = ['donem', dersId, 'yorum']
  const yorum = useQuery({
    queryKey: anahtar,
    queryFn: async () => { const r = await api.get<DonemYorumu | ''>(`/dersler/${dersId}/donem/yorum`); return r.status === 204 || !r.data ? null : r.data },
  })
  const uret = useMutation({
    mutationFn: async () => (await api.post<DonemYorumu>(`/dersler/${dersId}/donem/yorum`)).data,
    onSuccess: (y) => istemci.setQueryData(anahtar, y),
  })
  const onlemler = useQuery({ ...onlemSorgusu(dersId), enabled: ekip })
  const donusmus = new Set((onlemler.data ?? []).filter((o) => o.kaynakDersId === dersId).map((o) => o.sorun))
  const onlemeDonustur = useMutation({
    meta: { bildirim: 'Öneri sürekli iyileştirme önlemi olarak eklendi' },
    mutationFn: async (o: DonemOnerisi) => api.post(`/dersler/${dersId}/onlemler`, {
      hedefTuru: o.hedefTuru, hedefNo: o.ciktiNo, sorun: o.baslik, aciklama: o.metin, yzCagriId: yorum.data?.cagriId,
    }),
    onSuccess: () => istemci.invalidateQueries({ queryKey: ['dersler', dersId, 'onlemler'] }),
  })
  const y = yorum.data
  const tarih = y ? new Date(y.tarih).toLocaleString('tr-TR', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' }) : ''

  return (
    <section data-rehber="donem-yz" className="kart mt-5 p-5">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          {y ? <BolumBasligi rapor={`/dersler/${dersId}/donem/rapor`} kisim="donem-degerlendirmesi-ve-oneriler" ad={<h2 className="flex items-center gap-2 font-bold"><Bot className="h-5 w-5 text-selcuk-mavi" /> Yapay Zekâ Dönem Değerlendirmesi</h2>} />
            : <h2 className="flex items-center gap-2 font-bold"><Bot className="h-5 w-5 text-selcuk-mavi" /> Yapay Zekâ Dönem Değerlendirmesi</h2>}
          <p className="mt-0.5 text-xs text-selcuk-metin-soluk">
            Dönemin bütün sınavları, öğrenme çıktılarının dönem başarısı ve önceki dönem birlikte yorumlanır; öneriler sayılarla gerekçelendirilir.
            Yalnızca istatistikler gönderilir, öğrenci kimliği gönderilmez.
          </p>
          {y && <p className="mt-1 text-xs font-semibold text-selcuk-metin-soluk">{y.model} · {tarih}{y.yazan ? ` · ${y.yazan}` : ''}{y.oncekiDonem ? ` · karşılaştırılan dönem: ${y.oncekiDonem}` : ' · önceki dönem verisi yok'}</p>}
        </div>
        {ekip && (
          <button data-rehber="donem-yz-uret" className="btn-mavi yazdirma-gizle" disabled={uret.isPending} onClick={() => uret.mutate()}>
            {uret.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Bot className="h-4 w-4" />} {y ? 'Yeniden yorumla' : 'Yapay zekâ ile yorumla'}
          </button>
        )}
      </div>
      {uret.isPending && <p className="mt-3 text-xs text-selcuk-metin-soluk">Yapay zekâ dönem sonuçlarını yorumluyor; sağlayıcı yoğunsa bu birkaç dakika sürebilir…</p>}
      {uret.isError && <div className="mt-3"><Uyari tur="hata">{hataMesaji(uret.error)}</Uyari></div>}
      {yorum.isError && <div className="mt-3"><Uyari tur="hata">{hataMesaji(yorum.error)}</Uyari></div>}
      {onlemeDonustur.isError && <div className="mt-3"><Uyari tur="hata">{hataMesaji(onlemeDonustur.error)}</Uyari></div>}
      {!y && !uret.isPending && !yorum.isLoading && (
        <p className="mt-3 text-sm text-selcuk-metin-soluk">{ekip ? 'Henüz yorum üretilmedi.' : 'Ders ekibi henüz yapay zekâ yorumu üretmedi.'}</p>
      )}
      {y && (
        <div className="mt-3 space-y-3">
          <YzUyarisi />
          {y.tutarli
            ? <Uyari tur="basari">Yorumdaki ve önerilerdeki {y.denetlenenSayi} sayı dönem analiziyle karşılaştırıldı, hepsi tutarlı.</Uyari>
            : (
              <Uyari tur="uyari">
                {y.denetlenenSayi} sayıdan {y.tutarsizliklar.length} tanesi dönem analiziyle uyuşmuyor; bu kısımları dikkate almayın:
                <ul className="mt-1 list-disc pl-5">{y.tutarsizliklar.map((t) => <li key={t}>{t}</li>)}</ul>
              </Uyari>
            )}
          <div className="whitespace-pre-line rounded-lg bg-slate-50 p-4 text-sm leading-relaxed">{y.yorum}</div>
          {y.oneriler.length > 0 && (
            <div>
              <h3 className="text-sm font-bold">Dönem Önerileri</h3>
              <div className="mt-2 grid grid-cols-1 gap-3 lg:grid-cols-2">
                {y.oneriler.map((o) => (
                  <div key={o.baslik} className={`rounded-lg border p-3 ${o.tutarli ? 'border-slate-200' : 'border-amber-300 bg-amber-50/40'}`}>
                    <div className="flex items-start justify-between gap-2">
                      <p className="text-sm font-semibold">{o.baslik}</p>
                      <span className="shrink-0 rounded bg-slate-100 px-1.5 py-0.5 text-xs font-semibold">{o.hedefTuru === 'OgrenmeCiktisi' ? `ÖÇ${o.ciktiNo}` : 'Genel'}</span>
                    </div>
                    <p className="mt-1 text-sm text-selcuk-metin">{o.metin}</p>
                    <div className="mt-2 flex flex-wrap gap-1.5">
                      {o.dayanaklar.map((d, i) => (
                        <span key={i} title={d.tutarli ? 'Analizle uyuşuyor' : `Analizde ${d.gercekDeger === null ? 'böyle bir değer yok' : sayi(d.gercekDeger)}`}
                          className={`inline-flex items-center gap-1 rounded-full px-2 py-0.5 text-xs ${d.tutarli ? 'bg-emerald-50 text-emerald-800' : 'bg-red-50 text-red-700'}`}>
                          {d.tutarli ? <CheckCircle2 className="h-3 w-3" /> : <XCircle className="h-3 w-3" />}{dayanakMetni(d)}
                        </span>
                      ))}
                    </div>
                    {o.tutarlilikNotu && <p className="mt-1 text-xs text-amber-800">{o.tutarlilikNotu}</p>}
                    {ekip && (
                      <div className="yazdirma-gizle mt-2 text-right">
                        {donusmus.has(o.baslik)
                          ? <span className="text-xs font-semibold text-emerald-700">Sürekli iyileştirme önlemi olarak eklendi</span>
                          : (
                            <button className="btn-ikincil px-2 py-1 text-xs" disabled={onlemeDonustur.isPending} onClick={() => onlemeDonustur.mutate(o)}
                              title="Öneriyi ders sayfasındaki Sürekli İyileştirme (MÜDEK) önlemlerine ekler; uygulama dönemi sonraki dönemdir">
                              <ClipboardPlus className="h-3.5 w-3.5" /> Önleme dönüştür
                            </button>
                          )}
                      </div>
                    )}
                  </div>
                ))}
              </div>
            </div>
          )}
        </div>
      )}
    </section>
  )
}
