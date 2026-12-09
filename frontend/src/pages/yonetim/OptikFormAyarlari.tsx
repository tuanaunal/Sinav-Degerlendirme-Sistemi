import { useEffect, useRef, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { FileUp, History, Loader2, Plus, Save, Star, Trash2 } from 'lucide-react'
import Modal from '../../components/Modal'
import OptikSatirGorunumu from '../../components/OptikSatirGorunumu'
import { Uyari } from '../../components/form'
import { api, hataMesaji } from '../../lib/api'
import { useAuth } from '../../auth/AuthContext'
import { tanimSorgulari } from '../../lib/tanimlar'
import {
  alanBilgisi,
  alanSirasi,
  metniCoz,
  optikSablonSorgusu,
  sablonOzeti,
  type OptikAlanAdi,
  type OptikAlanKonumu,
  type OptikSablon,
} from '../../lib/optikSablon'

interface Taslak {
  ad: string
  aciklama: string
  alanlar: OptikAlanKonumu[]
}

const ORNEK_SATIR = '213301042' + '1' + 'AYŞE DEMİR'.padEnd(21, ' ') + 'A' + 'BACEDBBADCEABDCEBADCBAEDCAB'

const kutu =
  'w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20'

const taslakOlustur = (s?: OptikSablon): Taslak => ({
  ad: s?.ad ?? '',
  aciklama: s?.aciklama ?? '',
  alanlar: alanSirasi.map((a) => ({ ...(s?.alanlar.find((x) => x.alan === a) ?? { alan: a, baslangic: 1, bitis: 1 }) })),
})

/**
 * Optik form şablonları: kurumda kullanılan her optik form için alan konumları adıyla kaydedilir.
 * Öğretim üyesi optik dosyasını yüklerken şablonu seçer; varsayılan şablon önceden seçili gelir.
 */
export default function OptikFormAyarlari() {
  const queryClient = useQueryClient()
  const veri = useQuery(optikSablonSorgusu)
  const [secili, setSecili] = useState<number | 'yeni' | null>(null)
  const [taslak, setTaslak] = useState<Taslak>(taslakOlustur())
  const [ornek, setOrnek] = useState(ORNEK_SATIR)
  const [dosyaSatirlari, setDosyaSatirlari] = useState<string[]>([])
  const [silinecek, setSilinecek] = useState<OptikSablon | null>(null)
  const [surumleri, setSurumleri] = useState<OptikSablon | null>(null)
  // Çok fakülteli kullanım: ortak şablonları yönetici, fakülte şablonlarını yönetici veya o fakültenin dekanlığı düzenler
  const { kullanici, yoneticiMi } = useAuth()
  const fakulteler = useQuery(tanimSorgulari.fakulteler)
  const kendiFakultem = !yoneticiMi ? fakulteler.data?.find((f) => f.ad === kullanici?.birim)?.id ?? null : null
  const [yeniKapsam, setYeniKapsam] = useState<number | null>(null)
  const dosyaInput = useRef<HTMLInputElement>(null)

  const sablon = veri.data?.find((s) => s.id === secili)

  // İlk açılışta varsayılan şablon seçilir
  useEffect(() => {
    if (secili === null && veri.data?.length) sec(veri.data[0])
  }, [veri.data, secili])

  const sec = (s: OptikSablon) => {
    setSecili(s.id)
    setTaslak(taslakOlustur(s))
  }

  const yeni = () => {
    setSecili('yeni')
    // Yeni şablon seçili şablonun konumlarından başlar; çoğu form yalnızca birkaç alanda farklıdır
    setTaslak({ ...taslakOlustur(sablon ?? veri.data?.[0]), ad: '', aciklama: '' })
  }

  const yenile = () => queryClient.invalidateQueries({ queryKey: optikSablonSorgusu.queryKey })

  const kaydet = useMutation({
    meta: { bildirim: 'Optik şablon kaydedildi' },
    mutationFn: async () =>
      secili === 'yeni'
        ? (await api.post<OptikSablon>('/ayarlar/optik-sablonlar', { ...taslak, fakulteId: yoneticiMi ? yeniKapsam : kendiFakultem })).data
        : (await api.put<OptikSablon>(`/ayarlar/optik-sablonlar/${secili}`, taslak)).data,
    onSuccess: async (s) => {
      await yenile()
      setSecili(s.id)
      setTaslak(taslakOlustur(s))
    },
  })

  const varsayilanYap = useMutation({
    meta: { bildirim: 'Varsayılan şablon değişti' },
    mutationFn: async (id: number) => (await api.post<{ mesaj: string }>(`/ayarlar/optik-sablonlar/${id}/varsayilan`)).data,
    onSuccess: yenile,
  })

  const sil = useMutation({
    meta: { bildirim: 'Optik şablon silindi' },
    mutationFn: async (id: number) => (await api.delete<{ mesaj: string }>(`/ayarlar/optik-sablonlar/${id}`)).data,
    onSuccess: async () => {
      setSilinecek(null)
      setSecili(null)
      await yenile()
    },
  })

  const guncelle = (alan: OptikAlanAdi, degisiklik: Partial<OptikAlanKonumu>) => {
    kaydet.reset()
    setTaslak((t) => ({ ...t, alanlar: t.alanlar.map((x) => (x.alan === alan ? { ...x, ...degisiklik } : x)) }))
  }
  const sayi = (d: string) => (d === '' ? 0 : Number(d))

  const ayristir = (a: OptikAlanKonumu) => ornek.slice(a.baslangic - 1, a.bitis === null ? undefined : a.bitis)

  const dosyadanYukle = async (f: File) => {
    const satirlar = metniCoz(await f.arrayBuffer())
      .split('\n')
      .map((s) => s.replace(/\r$/, ''))
      .filter((s) => s.trim().length > 0)
      .slice(0, 8)
    setDosyaSatirlari(satirlar)
    if (satirlar[0]) setOrnek(satirlar[0])
  }

  // Dekanlık ortak şablonu ve başka fakültenin şablonunu yalnızca görür
  const duzenleyebilir = secili === 'yeni' || yoneticiMi || (!!sablon && sablon.fakulteId !== null && sablon.fakulteId === kendiFakultem)
  const degisti = secili === 'yeni' || (!!sablon && JSON.stringify(taslakOlustur(sablon)) !== JSON.stringify(taslak))

  if (veri.isLoading) return <div className="kart flex justify-center p-10"><Loader2 className="h-6 w-6 animate-spin text-selcuk-mavi" /></div>

  return (
    <div className="space-y-5">
      <div className="kart p-5 sm:p-6">
        <h2 className="text-lg font-bold text-selcuk-lacivert">Optik Form Şablonları</h2>
        <p className="mt-1 text-sm text-selcuk-metin-soluk">
          Kurumda kullanılan her optik form için alanların satırdaki konumunu bir şablon olarak kaydedin. Konumlar <b>1'den başlar</b>{' '}
          ve bitiş dahildir: satırın ilk 9 karakteri öğrenci numarasıysa Başlangıç 1, Bitiş 9 girin. Öğretim üyesi optik dosyasını
          yüklerken şablonu seçer; <b>varsayılan</b> şablon önceden seçili gelir.
        </p>
      </div>

      <div className="grid gap-5 lg:grid-cols-[300px_1fr]">
        {/* Şablon listesi */}
        <div data-rehber="yonetim-optik-liste" className="kart h-fit p-3">
          <ul className="space-y-1.5">
            {veri.data?.map((s) => (
              <li key={s.id}>
                <button
                  onClick={() => sec(s)}
                  className={`w-full rounded-xl border px-3 py-2.5 text-left transition ${
                    secili === s.id ? 'border-selcuk-mavi bg-selcuk-mavi/5' : 'border-transparent hover:bg-slate-50'
                  }`}
                >
                  <div className="flex items-center gap-2">
                    <span className="font-semibold text-selcuk-lacivert">{s.ad}</span>
                    {s.varsayilan && (
                      <span className="ml-auto inline-flex shrink-0 items-center gap-1 rounded-full bg-selcuk-altin/20 px-2 py-0.5 text-[11px] font-semibold text-amber-800">
                        <Star className="h-3 w-3" /> {s.fakulteId ? 'Fakülte varsayılanı' : 'Varsayılan'}
                      </span>
                    )}
                  </div>
                  <div className="mt-1 font-mono text-[11px] leading-4 text-selcuk-metin-soluk">{sablonOzeti(s)}</div>
                  <div className="mt-1 text-xs text-selcuk-metin-soluk">
                    <span className={`mr-1 rounded px-1.5 py-0.5 text-[10px] font-semibold ${s.fakulteId ? 'bg-indigo-50 text-indigo-700' : 'bg-slate-100 text-slate-600'}`}>
                      {s.fakulteAdi ?? 'Ortak'}
                    </span>
                    {s.surumNo > 0 && `Sürüm ${s.surumNo} · `}{s.kullananSinavSayisi > 0 ? `${s.kullananSinavSayisi} sınavda kullanıldı` : 'Henüz kullanılmadı'}
                  </div>
                </button>
              </li>
            ))}
            {secili === 'yeni' && (
              <li className="rounded-xl border border-dashed border-selcuk-mavi bg-selcuk-mavi/5 px-3 py-2.5 text-sm font-semibold text-selcuk-mavi">
                {taslak.ad || 'Yeni şablon'}
              </li>
            )}
          </ul>
          <button data-rehber="yonetim-optik-yeni" className="btn-ikincil mt-3 w-full py-2 text-sm" onClick={yeni} disabled={secili === 'yeni'}>
            <Plus className="h-4 w-4" /> Yeni Şablon
          </button>
        </div>

        {/* Düzenleyici */}
        <div className="space-y-5">
          <div data-rehber="yonetim-optik-alanlar" className="kart p-5 sm:p-6">
            <div className="flex flex-wrap items-center gap-2">
              <h3 className="font-bold">{secili === 'yeni' ? 'Yeni Şablon' : sablon?.ad}</h3>
              {sablon && (
                <button className="inline-flex items-center gap-1 text-xs font-semibold text-selcuk-mavi hover:underline" onClick={() => setSurumleri(sablon)}>
                  <History className="h-3.5 w-3.5" /> Sürüm geçmişi{sablon.surumNo > 0 ? ` (${sablon.surumNo})` : ''}
                </button>
              )}
              {sablon && !sablon.varsayilan && duzenleyebilir && (
                <div className="ml-auto flex gap-2">
                  <button className="btn-ikincil px-3 py-1.5 text-sm" disabled={varsayilanYap.isPending} onClick={() => varsayilanYap.mutate(sablon.id)}>
                    <Star className="h-4 w-4" /> Varsayılan Yap
                  </button>
                  <button className="btn-ikincil px-3 py-1.5 text-sm text-red-700" onClick={() => setSilinecek(sablon)}>
                    <Trash2 className="h-4 w-4" /> Sil
                  </button>
                </div>
              )}
            </div>
            {sablon && !duzenleyebilir && (
              <div className="mt-3">
                <Uyari tur="bilgi">
                  {sablon.fakulteId === null
                    ? 'Bu ortak şablonu yalnızca sistem yöneticisi düzenleyebilir. Fakülteniz için farklı bir form kullanılıyorsa "Yeni Şablon" ile fakültenize özel şablon ekleyip fakülte varsayılanı yapabilirsiniz.'
                    : 'Bu şablon başka bir fakülteye ait.'}
                </Uyari>
              </div>
            )}
            {secili === 'yeni' && (
              <div className="mt-3 text-sm">
                {yoneticiMi ? (
                  <label className="text-xs font-semibold text-selcuk-metin-soluk">
                    Kapsam
                    <select className={`${kutu} mt-1 max-w-sm`} value={yeniKapsam ?? ''} onChange={(e) => setYeniKapsam(e.target.value ? Number(e.target.value) : null)}>
                      <option value="">Ortak (tüm fakülteler)</option>
                      {fakulteler.data?.map((f) => <option key={f.id} value={f.id}>{f.ad}</option>)}
                    </select>
                  </label>
                ) : (
                  <p className="text-xs text-selcuk-metin-soluk">Şablon <b>{kullanici?.birim}</b> için eklenecek; yalnızca fakültenizin derslerinde seçilebilir.</p>
                )}
              </div>
            )}
            {sablon && sablon.kullananSinavSayisi > 0 && (
              <p className="mt-1 text-xs text-selcuk-metin-soluk">
                Değişiklikler yalnızca bundan sonra yüklenecek optik dosyalarını etkiler; daha önce okunmuş sınavlar değişmez. Her değişiklik
                yeni sürüm olarak saklanır; sınavlar okundukları sürümün numarasını korur.
              </p>
            )}

            {kaydet.isError && <div className="mt-4"><Uyari tur="hata">{hataMesaji(kaydet.error)}</Uyari></div>}
            {varsayilanYap.isError && <div className="mt-4"><Uyari tur="hata">{hataMesaji(varsayilanYap.error)}</Uyari></div>}

            <div className="mt-4 grid gap-3 sm:grid-cols-2">
              <label className="text-xs font-semibold text-selcuk-metin-soluk">
                Şablon Adı
                <input className={`${kutu} mt-1`} value={taslak.ad} maxLength={100} placeholder="ör. Fakülte Standart Formu"
                  onChange={(e) => { kaydet.reset(); setTaslak((t) => ({ ...t, ad: e.target.value })) }} />
              </label>
              <label className="text-xs font-semibold text-selcuk-metin-soluk">
                Açıklama (isteğe bağlı)
                <input className={`${kutu} mt-1`} value={taslak.aciklama} maxLength={300} placeholder="Hangi formlarda kullanıldığı"
                  onChange={(e) => { kaydet.reset(); setTaslak((t) => ({ ...t, aciklama: e.target.value })) }} />
              </label>
            </div>

            <div className="mt-4 space-y-2.5">
              {taslak.alanlar.map((a) => (
                <div key={a.alan} className="grid items-end gap-3 rounded-xl border border-slate-200 bg-selcuk-zemin/60 p-3.5 sm:grid-cols-[1fr_130px_130px]">
                  <div className="flex items-center gap-2 self-center">
                    <span className={`h-3 w-3 rounded-full ${alanBilgisi[a.alan].nokta}`} />
                    <span className="font-semibold">{alanBilgisi[a.alan].ad}</span>
                    {a.bitis !== null && (
                      <span className="text-xs text-selcuk-metin-soluk">
                        ({Math.max(0, a.bitis - a.baslangic + 1)} karakter)
                      </span>
                    )}
                  </div>
                  <label className="text-xs font-semibold text-selcuk-metin-soluk">
                    Başlangıç
                    <input type="number" min={1} className={`${kutu} mt-1`} value={a.baslangic}
                      onChange={(e) => guncelle(a.alan, { baslangic: sayi(e.target.value) })} />
                  </label>
                  <label className="text-xs font-semibold text-selcuk-metin-soluk">
                    Bitiş (dahil)
                    {a.bitis === null ? (
                      <div className="mt-1 rounded-lg border border-dashed border-slate-300 bg-white px-3 py-2 text-sm font-normal">Satır sonu</div>
                    ) : (
                      <input type="number" min={1} className={`${kutu} mt-1`} value={a.bitis}
                        onChange={(e) => guncelle(a.alan, { bitis: sayi(e.target.value) })} />
                    )}
                  </label>
                  {a.alan === 'Cevaplar' && (
                    <label className="flex items-center gap-2 text-sm sm:col-span-3">
                      <input type="checkbox" className="h-4 w-4 accent-selcuk-mavi" checked={a.bitis === null}
                        onChange={(e) => guncelle(a.alan, { bitis: e.target.checked ? null : Math.max(a.baslangic, a.baslangic + 24) })} />
                      Satırın sonuna kadar oku <span className="text-xs text-selcuk-metin-soluk">(soru sayısı dosyadan anlaşılır)</span>
                    </label>
                  )}
                </div>
              ))}
            </div>

            <div className="mt-5 flex items-center justify-end gap-3">
              {secili === 'yeni' && (
                <button className="btn-ikincil px-5" onClick={() => veri.data?.[0] && sec(veri.data[0])}>Vazgeç</button>
              )}
              <button className="btn-birincil px-6" disabled={kaydet.isPending || !degisti || !taslak.ad.trim() || !duzenleyebilir} onClick={() => kaydet.mutate()}>
                {kaydet.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Save className="h-4 w-4" />}
                {secili === 'yeni' ? 'Şablonu Oluştur' : 'Kaydet'}
              </button>
            </div>
          </div>

          {/* Canlı önizleme */}
          <div data-rehber="yonetim-optik-dene" className="kart p-5 sm:p-6">
            <div className="flex flex-wrap items-start justify-between gap-3">
              <div>
                <h3 className="font-bold">Örnek Satırla Dene</h3>
                <p className="mt-1 text-sm text-selcuk-metin-soluk">
                  Optik dosyanızı seçin veya bir satır yapıştırın; konumları değiştirdikçe satırın nasıl okunacağı anında görünür.
                </p>
              </div>
              <input ref={dosyaInput} type="file" accept=".txt,.dat" hidden
                onChange={(e) => { if (e.target.files?.[0]) dosyadanYukle(e.target.files[0]); e.target.value = '' }} />
              <button className="btn-ikincil px-3 py-1.5 text-sm" onClick={() => dosyaInput.current?.click()}>
                <FileUp className="h-4 w-4" /> Optik Dosyasından Al
              </button>
            </div>
            {dosyaSatirlari.length > 1 && (
              <select className={`${kutu} mt-3 font-mono`} value={ornek} aria-label="Dosyadan satır seç" onChange={(e) => setOrnek(e.target.value)}>
                {dosyaSatirlari.map((s, i) => <option key={i} value={s}>{i + 1}. satır: {s.slice(0, 60)}</option>)}
              </select>
            )}
            <input className={`${kutu} mt-3 font-mono`} value={ornek} spellCheck={false} aria-label="Örnek optik satırı"
              onChange={(e) => setOrnek(e.target.value)} />
            <div className="mt-3"><OptikSatirGorunumu satir={ornek} alanlar={taslak.alanlar} /></div>
            <dl className="mt-4 grid gap-2 sm:grid-cols-2">
              {taslak.alanlar.map((a) => (
                <div key={a.alan} className="rounded-lg border border-slate-200 px-3 py-2">
                  <dt className="flex items-center gap-1.5 text-xs font-semibold text-selcuk-metin-soluk">
                    <span className={`h-2 w-2 rounded-full ${alanBilgisi[a.alan].nokta}`} />
                    {alanBilgisi[a.alan].ad}
                    <span className="ml-auto font-mono font-normal">{a.baslangic}–{a.bitis ?? 'son'}</span>
                  </dt>
                  <dd className="mt-0.5 break-all font-mono text-sm">{ayristir(a).trim() || <span className="text-slate-400">(boş)</span>}</dd>
                </div>
              ))}
            </dl>
          </div>
        </div>
      </div>

      {silinecek && (
        <Modal baslik="Şablon silinsin mi?" aciklama={silinecek.ad} kapat={() => setSilinecek(null)}>
          <div className="space-y-4 p-5">
            <p className="text-sm">
              <b>{silinecek.ad}</b> şablonu silinecek.
              {silinecek.kullananSinavSayisi > 0 &&
                ` Bu şablonla okunmuş ${silinecek.kullananSinavSayisi} sınavın kayıtları etkilenmez; sınavlarda şablonun adı görünmeye devam eder.`}
            </p>
            {sil.isError && <Uyari tur="hata">{hataMesaji(sil.error)}</Uyari>}
            <div className="flex justify-end gap-2">
              <button className="btn-ikincil px-4" onClick={() => setSilinecek(null)}>Vazgeç</button>
              <button className="btn bg-red-600 px-4 text-white hover:bg-red-700" disabled={sil.isPending} onClick={() => sil.mutate(silinecek.id)}>
                {sil.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Trash2 className="h-4 w-4" />} Sil
              </button>
            </div>
          </div>
        </Modal>
      )}
      {surumleri && <SablonSurumleri sablon={surumleri} kapat={() => setSurumleri(null)} />}
    </div>
  )
}

/** Şablonun sürüm geçmişi: her sürümde alan konumları, tarih ve değiştiren. */
function SablonSurumleri({ sablon, kapat }: { sablon: OptikSablon; kapat: () => void }) {
  const veri = useQuery({
    queryKey: ['ayarlar', 'optik-sablonlar', sablon.id, 'surumler'],
    queryFn: async () => (await api.get<{ surumNo: number; tarih: string; degistirenAdi: string; sablonAdi: string; ozet: string }[]>(
      `/ayarlar/optik-sablonlar/${sablon.id}/surumler`)).data,
  })
  return (
    <Modal baslik="Şablon sürüm geçmişi" aciklama={sablon.ad} kapat={kapat}>
      {veri.isLoading ? <div className="flex justify-center p-6"><Loader2 className="h-5 w-5 animate-spin text-selcuk-mavi" /></div>
        : veri.isError ? <Uyari tur="hata">{hataMesaji(veri.error)}</Uyari>
        : veri.data!.length === 0 ? <p className="text-sm text-selcuk-metin-soluk">Bu şablonun sürüm kaydı yok.</p>
        : (
          <ol className="space-y-2">
            {veri.data!.map((v) => (
              <li key={v.surumNo} className="rounded-lg border border-slate-200 px-3 py-2">
                <div className="flex flex-wrap items-center justify-between gap-2 text-sm">
                  <span className="font-semibold text-selcuk-lacivert">Sürüm {v.surumNo}{v.sablonAdi !== sablon.ad ? ` (“${v.sablonAdi}”)` : ''}</span>
                  <span className="text-xs text-selcuk-metin-soluk">{new Date(v.tarih).toLocaleString('tr-TR')}{v.degistirenAdi ? ` · ${v.degistirenAdi}` : ''}</span>
                </div>
                <div className="mt-1 font-mono text-[11px] text-selcuk-metin-soluk">{v.ozet}</div>
              </li>
            ))}
          </ol>
        )}
      <div className="mt-4 flex justify-end"><button className="btn-ikincil" onClick={kapat}>Kapat</button></div>
    </Modal>
  )
}
