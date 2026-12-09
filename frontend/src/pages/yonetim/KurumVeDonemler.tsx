import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Archive, Building2, CalendarDays, GraduationCap, ListChecks, Loader2, Lock, LockOpen, Pencil, Plus, Star, Trash2 } from 'lucide-react'
import Modal from '../../components/Modal'
import ProgramCiktilariPenceresi from '../../components/ProgramCiktilariPenceresi'
import { Alan, Uyari } from '../../components/form'
import { useAuth } from '../../auth/AuthContext'
import { api, hataMesaji } from '../../lib/api'
import { bildir } from '../../lib/bildirim'
import { donemDurumuAdi, tanimSorgulari, type BolumBilgisi, type DonemBilgisi, type DonemDurumu, type FakulteBilgisi } from '../../lib/tanimlar'

type Duzenleme =
  | { tur: 'fakulte'; id?: number; ad: string }
  | { tur: 'bolum'; id?: number; fakulteId: number; ad: string }

type Silme = { yol: string; baslik: string; ad: string }

type DurumDegisimi = { donem: DonemBilgisi; durum: DonemDurumu }

interface Islem {
  yontem: 'post' | 'put' | 'delete'
  yol: string
  veri?: unknown
}

const secim =
  'w-full rounded-lg border border-slate-300 bg-white px-3 py-2.5 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20'

/**
 * Kurum ve dönem tanımları: fakülteler, bölümler ve akademik dönemler. Dersler ve öğretim elemanları bölüme,
 * dersler tanımlı bir döneme bağlıdır; kullanımdaki kayıt silinemez.
 */
export default function KurumVeDonemler() {
  const queryClient = useQueryClient()
  const { kullanici, yoneticiMi } = useAuth()
  // Dekanlık yalnızca kendi fakültesini görür ve onun bölümlerini yönetir; fakülte tanımı sistem yöneticisine aittir
  const dekanlik = !yoneticiMi && kullanici?.rol === 'Dekanlik'
  const tumFakulteler = useQuery(tanimSorgulari.fakulteler)
  const fakulteler = { ...tumFakulteler, data: dekanlik ? tumFakulteler.data?.filter((f) => f.ad === kullanici?.birim) : tumFakulteler.data }
  const donemler = useQuery(tanimSorgulari.donemler)
  const [duzenleme, setDuzenleme] = useState<Duzenleme | null>(null)
  const [silme, setSilme] = useState<Silme | null>(null)
  const [durumDegisimi, setDurumDegisimi] = useState<DurumDegisimi | null>(null)
  const [programBolumu, setProgramBolumu] = useState<BolumBilgisi | null>(null)

  /** Tüm ekleme/değiştirme/silme işlemleri; sunucunun mesajı bildirim olarak gösterilir. */
  const islem = useMutation({
    mutationFn: async ({ yontem, yol, veri }: Islem) =>
      (yontem === 'delete' ? await api.delete<{ mesaj: string }>(yol) : await api[yontem]<{ mesaj: string }>(yol, veri)).data,
    onSuccess: (s) => {
      bildir(s.mesaj)
      queryClient.invalidateQueries({ queryKey: ['tanimlar'] })
      queryClient.invalidateQueries({ queryKey: ['dersler'] })
      setDuzenleme(null)
      setSilme(null)
      setDurumDegisimi(null)
    },
  })

  const ac = (d: Duzenleme | null) => {
    islem.reset()
    setDuzenleme(d)
  }

  return (
    <div className="space-y-5">
      <div className="kart p-5 sm:p-6">
        <h2 className="text-lg font-bold text-selcuk-lacivert">Kurum ve Dönemler</h2>
        <p className="mt-1 text-sm text-selcuk-metin-soluk">
          Her ders ve her öğretim elemanı bir <b>bölüme</b>, bölümler bir <b>fakülteye</b> bağlıdır; raporlar ve yetkiler bu
          hiyerarşiye göre ayrılır. Dersler yalnızca burada tanımlanan <b>akademik dönemlerde</b> açılabilir; <b>güncel</b> dönem
          panoda ve yeni ders formunda önceden seçili gelir. Kullanımdaki kayıtlar silinemez.
        </p>
        {dekanlik && (
          <div className="mt-3">
            <Uyari tur="bilgi">
              Dekanlık olarak <b>{kullanici?.birim}</b> bölümlerini ve program çıktılarını, akademik dönemleri yönetirsiniz. Fakülte
              ekleme ve fakülte adını değiştirme sistem yöneticisine aittir.
            </Uyari>
          </div>
        )}
      </div>

      {islem.isError && !duzenleme && !silme && <Uyari tur="hata">{hataMesaji(islem.error)}</Uyari>}

      <div className="grid gap-5 xl:grid-cols-[1.3fr_1fr]">
        {/* Fakülteler ve bölümler */}
        <div data-rehber="yonetim-kurum-fakulteler" className="kart p-5 sm:p-6">
          <div className="flex items-center justify-between gap-3">
            <h3 className="flex items-center gap-2 font-bold"><Building2 className="h-5 w-5 text-selcuk-mavi" /> Fakülteler ve Bölümler</h3>
            {!dekanlik && (
              <button className="btn-ikincil px-3 py-1.5 text-sm" onClick={() => ac({ tur: 'fakulte', ad: '' })}>
                <Plus className="h-4 w-4" /> Fakülte Ekle
              </button>
            )}
          </div>
          {fakulteler.isLoading ? (
            <div className="flex justify-center p-8"><Loader2 className="h-6 w-6 animate-spin text-selcuk-mavi" /></div>
          ) : (
            <div className="mt-4 space-y-4">
              {fakulteler.data?.map((f) => (
                <FakulteKarti key={f.id} fakulte={f} fakulteYonetimi={!dekanlik}
                  duzenle={() => ac({ tur: 'fakulte', id: f.id, ad: f.ad })}
                  sil={() => setSilme({ yol: `/tanimlar/fakulteler/${f.id}`, baslik: 'Fakülte silinsin mi?', ad: f.ad })}
                  bolumEkle={() => ac({ tur: 'bolum', fakulteId: f.id, ad: '' })}
                  bolumDuzenle={(b) => ac({ tur: 'bolum', id: b.id, fakulteId: f.id, ad: b.ad })}
                  bolumSil={(b) => setSilme({ yol: `/tanimlar/bolumler/${b.id}`, baslik: 'Bölüm silinsin mi?', ad: b.ad })}
                  programCiktilari={setProgramBolumu}
                />
              ))}
              {fakulteler.data?.length === 0 && <p className="text-sm text-selcuk-metin-soluk">Henüz fakülte tanımlanmadı.</p>}
            </div>
          )}
        </div>

        {/* Akademik dönemler */}
        <Donemler
          donemler={donemler.data}
          yukleniyor={donemler.isLoading}
          bekliyor={islem.isPending}
          ekle={(akademikYil, donem) => islem.mutate({ yontem: 'post', yol: '/tanimlar/donemler', veri: { akademikYil, donem } })}
          guncelYap={(d) => islem.mutate({ yontem: 'post', yol: `/tanimlar/donemler/${d.id}/guncel` })}
          sil={(d) => setSilme({ yol: `/tanimlar/donemler/${d.id}`, baslik: 'Dönem silinsin mi?', ad: d.ad })}
          durumDegistir={(donem, durum) => { islem.reset(); setDurumDegisimi({ donem, durum }) }}
        />
      </div>

      {duzenleme && (
        <Modal
          baslik={`${duzenleme.tur === 'fakulte' ? 'Fakülte' : 'Bölüm'} ${duzenleme.id ? 'Düzenle' : 'Ekle'}`}
          kapat={() => setDuzenleme(null)}
        >
          <form
            className="space-y-4"
            onSubmit={(e) => {
              e.preventDefault()
              const d = duzenleme
              const yol = d.tur === 'fakulte' ? '/tanimlar/fakulteler' : '/tanimlar/bolumler'
              const veri = d.tur === 'fakulte' ? { ad: d.ad } : { fakulteId: d.fakulteId, ad: d.ad }
              islem.mutate(d.id ? { yontem: 'put', yol: `${yol}/${d.id}`, veri } : { yontem: 'post', yol, veri })
            }}
          >
            {islem.isError && <Uyari tur="hata">{hataMesaji(islem.error)}</Uyari>}
            <Alan
              etiket={duzenleme.tur === 'fakulte' ? 'Fakülte Adı' : 'Bölüm Adı'}
              placeholder={duzenleme.tur === 'fakulte' ? 'ör. Mühendislik Fakültesi' : 'ör. Elektrik-Elektronik Mühendisliği'}
              value={duzenleme.ad}
              onChange={(e) => setDuzenleme({ ...duzenleme, ad: e.target.value })}
              required
              autoFocus
            />
            {duzenleme.tur === 'bolum' && (
              <label className="block text-sm font-semibold">
                Fakülte
                <select className={`${secim} mt-1.5`} value={duzenleme.fakulteId} disabled={dekanlik}
                  onChange={(e) => setDuzenleme({ ...duzenleme, fakulteId: Number(e.target.value) })}>
                  {fakulteler.data?.map((f) => <option key={f.id} value={f.id}>{f.ad}</option>)}
                </select>
                {duzenleme.id && !dekanlik && (
                  <span className="mt-1 block text-xs font-normal text-selcuk-metin-soluk">
                    Bölüm başka fakülteye taşınırsa dersleri ve öğretim elemanları da onunla birlikte taşınır.
                  </span>
                )}
              </label>
            )}
            <div className="flex justify-end gap-2 pt-2">
              <button type="button" className="btn-ikincil" onClick={() => setDuzenleme(null)}>Vazgeç</button>
              <button type="submit" className="btn-birincil" disabled={islem.isPending || !duzenleme.ad.trim()}>
                {islem.isPending && <Loader2 className="h-4 w-4 animate-spin" />} Kaydet
              </button>
            </div>
          </form>
        </Modal>
      )}

      {programBolumu && (
        <ProgramCiktilariPenceresi bolumId={programBolumu.id} bolumAdi={programBolumu.ad} kapat={() => setProgramBolumu(null)} />
      )}

      {durumDegisimi && (
        <Modal baslik={durumDegisimi.durum === 'Arsiv' ? 'Dönem arşivlensin mi?' : durumDegisimi.durum === 'Kapali' ? 'Dönem kapatılsın mı?' : 'Dönem yeniden açılsın mı?'}
          aciklama={durumDegisimi.donem.ad} kapat={() => setDurumDegisimi(null)}>
          <div className="space-y-4 text-sm">
            {durumDegisimi.durum === 'Kapali' && (
              <p>Dönem sona erdi olarak işaretlenir: bu döneme <b>yeni ders açılamaz</b>. Mevcut derslerde sınav girişi ve gerekçeli not düzeltmeleri sürer; dönem gerekirse yeniden açılabilir.</p>
            )}
            {durumDegisimi.durum === 'Acik' && <p>Dönem yeniden açılır; bu döneme yeniden ders eklenebilir.</p>}
            {durumDegisimi.durum === 'Arsiv' && (
              <>
                <p>Dönemdeki <b>{durumDegisimi.donem.dersSayisi} dersin</b> tüm kayıtları (sınavlar, notlar, çıktı eşleştirmeleri, öneriler, önlemler) <b>salt okunur</b> olur.
                  Analizler, raporlar ve karşılaştırmalar okunmaya devam eder; yeni ayarlar arşivdeki sonuçları değiştirmez.</p>
                <Uyari tur="uyari">Arşivleme geri alınamaz.</Uyari>
                {durumDegisimi.donem.tamamlanmamisSinav > 0 && (
                  <Uyari tur="hata">Bu dönemde girişi tamamlanmamış {durumDegisimi.donem.tamamlanmamisSinav} sınav var; arşivlemeden önce tamamlanmalı veya silinmelidir.</Uyari>
                )}
              </>
            )}
            {islem.isError && <Uyari tur="hata">{hataMesaji(islem.error)}</Uyari>}
            <div className="flex justify-end gap-2">
              <button className="btn-ikincil" onClick={() => setDurumDegisimi(null)}>Vazgeç</button>
              <button className={durumDegisimi.durum === 'Arsiv' ? 'btn bg-selcuk-lacivert px-4 text-white hover:bg-selcuk-mavi' : 'btn-birincil'} disabled={islem.isPending}
                onClick={() => islem.mutate({ yontem: 'post', yol: `/tanimlar/donemler/${durumDegisimi.donem.id}/durum`, veri: { durum: durumDegisimi.durum } })}>
                {islem.isPending && <Loader2 className="h-4 w-4 animate-spin" />}
                {durumDegisimi.durum === 'Arsiv' ? 'Arşivle' : durumDegisimi.durum === 'Kapali' ? 'Kapat' : 'Yeniden Aç'}
              </button>
            </div>
          </div>
        </Modal>
      )}

      {silme && (
        <Modal baslik={silme.baslik} aciklama={silme.ad} kapat={() => setSilme(null)}>
          <div className="space-y-4">
            <p className="text-sm"><b>{silme.ad}</b> silinecek. Bu işlem geri alınamaz.</p>
            {islem.isError && <Uyari tur="hata">{hataMesaji(islem.error)}</Uyari>}
            <div className="flex justify-end gap-2">
              <button className="btn-ikincil" onClick={() => setSilme(null)}>Vazgeç</button>
              <button className="btn bg-red-600 px-4 text-white hover:bg-red-700" disabled={islem.isPending}
                onClick={() => islem.mutate({ yontem: 'delete', yol: silme.yol })}>
                {islem.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Trash2 className="h-4 w-4" />} Sil
              </button>
            </div>
          </div>
        </Modal>
      )}
    </div>
  )
}

function FakulteKarti({ fakulte, fakulteYonetimi, duzenle, sil, bolumEkle, bolumDuzenle, bolumSil, programCiktilari }: {
  fakulte: FakulteBilgisi
  /** Fakülte adı değiştirme ve silme (yalnızca sistem yöneticisi) */
  fakulteYonetimi: boolean
  duzenle: () => void
  sil: () => void
  bolumEkle: () => void
  bolumDuzenle: (b: BolumBilgisi) => void
  bolumSil: (b: BolumBilgisi) => void
  programCiktilari: (b: BolumBilgisi) => void
}) {
  return (
    <div className="rounded-xl border border-slate-200">
      <div className="flex items-center gap-2 border-b border-slate-100 bg-selcuk-zemin/60 px-4 py-3">
        <Building2 className="h-4 w-4 shrink-0 text-selcuk-lacivert" />
        <span className="font-semibold text-selcuk-lacivert">{fakulte.ad}</span>
        {fakulteYonetimi && (
          <div className="ml-auto flex gap-1">
            <IkonDugme etiket={`${fakulte.ad} adını değiştir`} onClick={duzenle}><Pencil className="h-4 w-4" /></IkonDugme>
            <IkonDugme etiket={`${fakulte.ad} sil`} onClick={sil} kirmizi
              devreDisi={fakulte.bolumler.length > 0 ? 'Bölümü olan fakülte silinemez' : undefined}>
              <Trash2 className="h-4 w-4" />
            </IkonDugme>
          </div>
        )}
      </div>
      <ul className="divide-y divide-slate-100">
        {fakulte.bolumler.map((b) => (
          <li key={b.id} className="flex items-center gap-3 px-4 py-2.5">
            <GraduationCap className="h-4 w-4 shrink-0 text-slate-400" />
            <div className="min-w-0">
              <div className="text-sm font-medium">{b.ad}</div>
              <div className="text-xs text-selcuk-metin-soluk">{b.dersSayisi} ders · {b.kullaniciSayisi} öğretim elemanı</div>
            </div>
            <div className="ml-auto flex gap-1">
              <IkonDugme etiket={`${b.ad} program çıktıları`} onClick={() => programCiktilari(b)}><ListChecks className="h-4 w-4" /></IkonDugme>
              <IkonDugme etiket={`${b.ad} düzenle`} onClick={() => bolumDuzenle(b)}><Pencil className="h-4 w-4" /></IkonDugme>
              <IkonDugme etiket={`${b.ad} sil`} onClick={() => bolumSil(b)} kirmizi
                devreDisi={b.dersSayisi + b.kullaniciSayisi > 0 ? 'Dersi veya öğretim elemanı olan bölüm silinemez' : undefined}>
                <Trash2 className="h-4 w-4" />
              </IkonDugme>
            </div>
          </li>
        ))}
        {fakulte.bolumler.length === 0 && <li className="px-4 py-2.5 text-sm text-selcuk-metin-soluk">Bölüm yok.</li>}
      </ul>
      <button className="flex w-full items-center gap-1.5 border-t border-slate-100 px-4 py-2 text-sm font-semibold text-selcuk-mavi hover:bg-slate-50"
        onClick={bolumEkle}>
        <Plus className="h-4 w-4" /> Bölüm Ekle
      </button>
    </div>
  )
}

const durumRozeti: Record<DonemDurumu, string> = {
  Acik: 'bg-emerald-50 text-emerald-700',
  Kapali: 'bg-slate-200 text-slate-700',
  Arsiv: 'bg-selcuk-lacivert/10 text-selcuk-lacivert',
}

function Donemler({ donemler, yukleniyor, bekliyor, ekle, guncelYap, sil, durumDegistir }: {
  donemler?: DonemBilgisi[]
  yukleniyor: boolean
  bekliyor: boolean
  ekle: (akademikYil: string, donem: 'Guz' | 'Bahar') => void
  guncelYap: (d: DonemBilgisi) => void
  sil: (d: DonemBilgisi) => void
  durumDegistir: (d: DonemBilgisi, durum: DonemDurumu) => void
}) {
  const kucukDugme = 'inline-flex items-center gap-1 rounded-lg px-2 py-1 text-xs font-semibold text-selcuk-mavi hover:bg-selcuk-mavi/10 disabled:opacity-40'
  const buYil = new Date().getMonth() >= 8 ? new Date().getFullYear() : new Date().getFullYear() - 1
  const yillar = [-1, 0, 1, 2].map((f) => `${buYil + f}-${buYil + f + 1}`)
  const [yil, setYil] = useState(yillar[2])
  const [donem, setDonem] = useState<'Guz' | 'Bahar'>('Guz')
  const varMi = donemler?.some((d) => d.akademikYil === yil && d.donem === donem)

  return (
    <div data-rehber="yonetim-kurum-donemler" className="kart h-fit p-5 sm:p-6">
      <h3 className="flex items-center gap-2 font-bold"><CalendarDays className="h-5 w-5 text-selcuk-mavi" /> Akademik Dönemler</h3>
      <div className="mt-4 flex flex-wrap items-end gap-2 rounded-xl border border-slate-200 bg-selcuk-zemin/60 p-3">
        <label className="min-w-[130px] flex-1 text-xs font-semibold text-selcuk-metin-soluk">
          Akademik Yıl
          <select className={`${secim} mt-1`} value={yil} onChange={(e) => setYil(e.target.value)}>
            {yillar.map((y) => <option key={y}>{y}</option>)}
          </select>
        </label>
        <label className="min-w-[110px] flex-1 text-xs font-semibold text-selcuk-metin-soluk">
          Dönem
          <select className={`${secim} mt-1`} value={donem} onChange={(e) => setDonem(e.target.value as 'Guz' | 'Bahar')}>
            <option value="Guz">Güz</option>
            <option value="Bahar">Bahar</option>
          </select>
        </label>
        <button className="btn-birincil px-4 py-2.5" disabled={bekliyor || varMi} onClick={() => ekle(yil, donem)}
          title={varMi ? 'Bu dönem zaten tanımlı' : undefined}>
          <Plus className="h-4 w-4" /> Ekle
        </button>
      </div>

      {yukleniyor ? (
        <div className="flex justify-center p-8"><Loader2 className="h-6 w-6 animate-spin text-selcuk-mavi" /></div>
      ) : (
        <ul className="mt-4 divide-y divide-slate-100 rounded-xl border border-slate-200">
          {donemler?.map((d) => (
            <li key={d.id} className={`flex items-center gap-3 px-4 py-2.5 ${d.guncel ? 'bg-amber-50/60' : ''}`}>
              <div>
                <div className="flex items-center gap-2 text-sm font-semibold">
                  {d.ad}
                  {d.guncel && (
                    <span className="inline-flex items-center gap-1 rounded-full bg-selcuk-altin/20 px-2 py-0.5 text-[11px] font-semibold text-amber-800">
                      <Star className="h-3 w-3" /> Güncel
                    </span>
                  )}
                  <span className={`inline-flex items-center gap-1 rounded-full px-2 py-0.5 text-[11px] font-semibold ${durumRozeti[d.durum]}`}
                    title={d.durumTarihi ? `${new Date(d.durumTarihi).toLocaleString('tr-TR')} — ${d.durumuDegistiren ?? ''}` : undefined}>
                    {d.durum === 'Arsiv' ? <Archive className="h-3 w-3" /> : d.durum === 'Kapali' ? <Lock className="h-3 w-3" /> : null}
                    {donemDurumuAdi[d.durum]}
                  </span>
                </div>
                <div className="text-xs text-selcuk-metin-soluk">
                  {d.dersSayisi} ders{d.tamamlanmamisSinav > 0 && d.durum !== 'Arsiv' && <> · {d.tamamlanmamisSinav} sınavın girişi sürüyor</>}
                </div>
              </div>
              <div className="ml-auto flex flex-wrap items-center justify-end gap-1">
                {d.durum === 'Acik' && (
                  <button className={kucukDugme} disabled={bekliyor || d.guncel} title={d.guncel ? 'Güncel dönem kapatılamaz' : 'Yeni ders açılmasını durdur'}
                    onClick={() => durumDegistir(d, 'Kapali')}>
                    <Lock className="h-3.5 w-3.5" /> Kapat
                  </button>
                )}
                {d.durum === 'Kapali' && (
                  <>
                    <button className={kucukDugme} disabled={bekliyor} onClick={() => durumDegistir(d, 'Acik')}><LockOpen className="h-3.5 w-3.5" /> Aç</button>
                    <button className={kucukDugme} disabled={bekliyor} title="Dönemi salt okunur arşive al" onClick={() => durumDegistir(d, 'Arsiv')}>
                      <Archive className="h-3.5 w-3.5" /> Arşivle
                    </button>
                  </>
                )}
                {!d.guncel && d.durum !== 'Arsiv' && (
                  <button className="rounded-lg px-2 py-1 text-xs font-semibold text-selcuk-mavi hover:bg-selcuk-mavi/10" disabled={bekliyor}
                    onClick={() => guncelYap(d)}>
                    Güncel yap
                  </button>
                )}
                <IkonDugme etiket={`${d.ad} sil`} onClick={() => sil(d)} kirmizi
                  devreDisi={d.guncel ? 'Güncel dönem silinemez' : d.durum === 'Arsiv' ? 'Arşivlenmiş dönem silinemez' : d.dersSayisi > 0 ? 'Dersi olan dönem silinemez' : undefined}>
                  <Trash2 className="h-4 w-4" />
                </IkonDugme>
              </div>
            </li>
          ))}
          {donemler?.length === 0 && <li className="px-4 py-3 text-sm text-selcuk-metin-soluk">Henüz dönem tanımlanmadı.</li>}
        </ul>
      )}
    </div>
  )
}

function IkonDugme({ etiket, onClick, kirmizi, devreDisi, children }: {
  etiket: string
  onClick: () => void
  kirmizi?: boolean
  /** Doluysa düğme pasiftir ve bu metin ipucu olarak gösterilir */
  devreDisi?: string
  children: React.ReactNode
}) {
  return (
    <button
      type="button"
      aria-label={etiket}
      title={devreDisi ?? etiket}
      disabled={!!devreDisi}
      onClick={onClick}
      className={`rounded-lg p-1.5 disabled:cursor-not-allowed disabled:opacity-30 ${
        kirmizi ? 'text-red-600 hover:bg-red-50' : 'text-selcuk-metin-soluk hover:bg-slate-100'
      }`}
    >
      {children}
    </button>
  )
}
