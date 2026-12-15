import { useRef, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ChevronDown, ChevronRight, FileQuestion, FileSpreadsheet, FileText, Info, Loader2, Plus, Upload, X } from 'lucide-react'
import { Uyari } from '../../../components/form'
import { api, hataMesaji } from '../../../lib/api'
import { sinavAnahtari, type OptikOnizleme, type SinavBilgisi, type SinifListesiOnizleme } from '../../../lib/sinav'
import { dersSorgulari, type SinavFormati, type SinavTuru } from '../../../lib/dersler'
import { dersSablonSorgusu, dosyaSatirlari, sablonOzeti, varsayilanSablon } from '../../../lib/optikSablon'
import OkunanKagitlar from './OkunanKagitlar'

const EN_FAZLA_LISTE = 2

interface SeciliOptik {
  dosya: File
  onizleme?: OptikOnizleme
  /** Dosyanın ham satırları: okunan kâğıtlar tablosunda satırın şablon renkleriyle gösterilmesi için */
  hamSatirlar?: string[]
  hata?: string
}
interface SeciliListe {
  dosya: File
  onizleme?: SinifListesiOnizleme
  hata?: string
}

/** Bugünün tarihi (yyyy-aa-gg): sınav tarihi ileri bir gün olamaz */
const bugun = () => new Date().toLocaleDateString('sv-SE')

/** Nesnenin verilen anahtar dışındaki kopyası */
const disinda = <T,>(o: Record<string, T>, k: string) => Object.fromEntries(Object.entries(o).filter(([x]) => x !== k))

const boyut = (b: number) => (b < 1024 * 1024 ? `${(b / 1024).toFixed(1)} KB` : `${(b / 1024 / 1024).toFixed(1)} MB`)

/**
 * 1. adım: optik okuyucu dosyası (.txt), sınıf listesi (.xlsx) ve isteğe bağlı soru dosyası (PDF/Word) yüklenir; seçilir seçilmez
 * okunup özetlenir. Soru dosyası 2. adımda yapay zekâyla cevap anahtarı önerisi için kullanılır (orada da yüklenebilir).
 * Açık uçlu sınavda yalnızca sınıf listesi yüklenir.
 */
export default function Adim1DosyaYukleme({
  dersId,
  tur,
  yol,
  format,
  sinav,
  ileri,
}: {
  dersId: number
  tur: SinavTuru
  /** Adres anahtarı: "vize", "final", "butunleme" veya "bilesen-12" */
  yol: string
  format: SinavFormati
  sinav: SinavBilgisi | null
  ileri: () => void
}) {
  const acikUclu = format === 'AcikUclu'
  const [tarih, setTarih] = useState(sinav?.tarih ?? '')
  const queryClient = useQueryClient()
  const ders = useQuery(dersSorgulari.detay(dersId))
  const [optik, setOptik] = useState<SeciliOptik | null>(null)
  const [listeler, setListeler] = useState<SeciliListe[]>([])
  // Daha önce yüklenmiş dosyalar (sayfaya geri dönüldüğünde)
  const [oncekiKullan, setOncekiKullan] = useState(!!sinav?.sinifListesiDosyaAdi)
  const [formatAcik, setFormatAcik] = useState(false)
  const optikInput = useRef<HTMLInputElement>(null)
  // İsteğe bağlı soru dosyaları (kitapçık başına bir dosya): sınav kaydedildikten sonra sınava eklenir.
  // Açık uçlu sınavda kitapçık yoktur; tek dosya A olarak saklanır.
  const [soruKitapciklari, setSoruKitapciklari] = useState<string[]>(['A'])
  const [soruDosyalari, setSoruDosyalari] = useState<Record<string, File>>({})
  const soruDosyasiVar = Object.keys(soruDosyalari).length > 0
  const sonrakiKitapcik = [...'ABCDE'].find((x) => !soruKitapciklari.includes(x))
  const [soruHatasi, setSoruHatasi] = useState<string | null>(null)
  const soruInputlari = useRef<Record<string, HTMLInputElement | null>>({})
  const soruSec = (k: string, f: File) => {
    const uzanti = f.name.toLowerCase().split('.').pop()
    if (uzanti !== 'pdf' && uzanti !== 'docx') { setSoruHatasi('Yalnızca PDF ve Word (.docx) dosyaları desteklenir. Eski .doc dosyasını .docx olarak kaydedin.'); return }
    if (f.size > 20 * 1024 * 1024) { setSoruHatasi('Soru dosyası en fazla 20 MB olabilir.'); return }
    setSoruHatasi(null)
    setSoruDosyalari((d) => ({ ...d, [k]: f }))
  }
  const soruKaldir = (k: string) => {
    setSoruDosyalari((d) => disinda(d, k))
    // A satırı hep kalır; eklenen kitapçık satırı dosyasıyla birlikte kalkar
    if (k !== 'A') setSoruKitapciklari((l) => l.filter((x) => x !== k))
  }
  const soruYukle = async (sinavId: number) => {
    const bekleyen = Object.entries(soruDosyalari)
    if (bekleyen.length === 0) return true
    const yuklenemeyen: string[] = []
    for (const [k, dosya] of bekleyen) {
      const form = new FormData()
      form.append('dosya', dosya)
      try {
        await api.post(`/sinavlar/${sinavId}/soru-dosyasi?kitapcik=${k}`, form)
        setSoruDosyalari((d) => disinda(d, k))
      } catch (e) {
        yuklenemeyen.push(`${acikUclu ? '' : `${k} kitapçığı: `}${hataMesaji(e)}`)
      }
    }
    queryClient.invalidateQueries({ queryKey: ['sinav', sinavId, 'soru-dosyasi'] })
    if (yuklenemeyen.length === 0) return true
    setSoruHatasi(`Sınav dosyaları kaydedildi ancak soru dosyası yüklenemedi (${yuklenemeyen.join('; ')}). 2. adımda yeniden yükleyebilirsiniz.`)
    return false
  }
  const listeInput = useRef<HTMLInputElement>(null)
  const sablonlar = useQuery({ ...dersSablonSorgusu(dersId), enabled: !acikUclu })
  // Seçim yapılmadıysa sınavın daha önce okunduğu şablon, o da yoksa varsayılan şablon
  const [secilenSablonId, setSecilenSablonId] = useState<number | null>(null)
  const sablonId =
    secilenSablonId ??
    (sablonlar.data?.some((s) => s.id === sinav?.optikSablonId) ? sinav!.optikSablonId : null) ??
    varsayilanSablon(sablonlar.data)?.id ??
    null
  const secilenSablon = sablonlar.data?.find((s) => s.id === sablonId)

  const onizle = async <T,>(yol: string, dosya: File, ekler: Record<string, string> = {}) => {
    const form = new FormData()
    form.append('dosya', dosya)
    Object.entries(ekler).forEach(([k, v]) => form.append(k, v))
    return (await api.post<T>(yol, form)).data
  }

  const optikSec = async (dosya: File, sablon = sablonId) => {
    setOncekiKullan(false)
    setOptik({ dosya })
    try {
      const ekler: Record<string, string> = { dersId: String(dersId), ...(sablon ? { sablonId: String(sablon) } : {}) }
      const [onizleme, hamSatirlar] = await Promise.all([
        onizle<OptikOnizleme>('/dosyalar/optik/onizle', dosya, ekler),
        dosyaSatirlari(dosya),
      ])
      setOptik({ dosya, onizleme, hamSatirlar })
    } catch (e) {
      setOptik({ dosya, hata: hataMesaji(e) })
    }
  }

  /** Şablon değişince seçili dosya yeni şablonla yeniden okunur. */
  const sablonDegistir = (id: number) => {
    setSecilenSablonId(id)
    if (optik) optikSec(optik.dosya, id)
  }

  const listeEkle = async (dosya: File) => {
    setOncekiKullan(false)
    setListeler((l) => [...l, { dosya }])
    let sonuc: SeciliListe
    try {
      sonuc = { dosya, onizleme: await onizle<SinifListesiOnizleme>('/dosyalar/sinif-listesi/onizle', dosya) }
    } catch (e) {
      sonuc = { dosya, hata: hataMesaji(e) }
    }
    setListeler((l) => l.map((x) => (x.dosya === dosya ? sonuc : x)))
  }

  // Önizlemede zaten gösterilen uyarılar kayıttan sonra tekrar gösterilmez
  const gosterilenUyarilar = new Set([...(optik?.onizleme?.uyarilar ?? []), ...listeler.flatMap((l) => l.onizleme?.uyarilar ?? [])])
  const yeniUyarilar = (s: SinavBilgisi) => s.uyarilar.filter((u) => !gosterilenUyarilar.has(u))

  const yukle = useMutation({
    meta: { bildirim: 'Dosyalar yüklendi' },
    mutationFn: async () => {
      const form = new FormData()
      form.append('format', format)
      form.append('tarih', tarih)
      if (!acikUclu) {
        form.append('optik', optik!.dosya)
        if (sablonId) form.append('optikSablonId', String(sablonId))
      }
      listeler.forEach((l) => form.append('sinifListeleri', l.dosya))
      const s = (await api.post<SinavBilgisi>(`/dersler/${dersId}/sinavlar/${yol}/dosyalar`, form)).data
      const soruTamam = await soruYukle(s.id)
      return { s, soruTamam }
    },
    onSuccess: ({ s, soruTamam }) => {
      queryClient.setQueryData(sinavAnahtari(dersId, yol), s)
      queryClient.invalidateQueries({ queryKey: ['dersler'] })
      queryClient.removeQueries({ queryKey: ['cevap-anahtari', s.id] })
      if (yeniUyarilar(s).length === 0 && soruTamam) ileri()
    },
  })
  // Dosyalar daha önce yüklendiyse yalnızca seçilen soru dosyası eklenir
  const soruEkle = useMutation({ mutationFn: async (sinavId: number) => soruYukle(sinavId), onSuccess: (tamam) => tamam && ileri() })

  // Dosyalar yüklüyken tarih tek başına düzeltilebilir
  const tarihDegisti = !!sinav && !!tarih && tarih !== sinav.tarih
  const tarihKaydet = useMutation({
    meta: { bildirim: 'Sınav tarihi kaydedildi' },
    mutationFn: async () => (await api.put<SinavBilgisi>(`/sinavlar/${sinav!.id}/tarih`, { tarih })).data,
    onSuccess: (s) => {
      queryClient.setQueryData(sinavAnahtari(dersId, yol), s)
      queryClient.invalidateQueries({ queryKey: ['dersler'] })
    },
  })
  const ilerle = async () => {
    if (!oncekiKullan || !sinav) return yukle.mutate()
    if (tarihDegisti) {
      try { await tarihKaydet.mutateAsync() } catch { return }
    }
    if (soruDosyasiVar) soruEkle.mutate(sinav.id)
    else ileri()
  }
  const bekliyor = yukle.isPending || soruEkle.isPending || tarihKaydet.isPending

  const yeniDosyalarHazir =
    (acikUclu || (!!optik?.onizleme && !optik.hata)) && listeler.length > 0 && listeler.every((l) => l.onizleme)
  const devamEdilebilir = oncekiKullan || (yeniDosyalarHazir && !!tarih)
  const toplamOgrenci = listeler.reduce((t, l) => t + (l.onizleme?.ogrenciSayisi ?? 0), 0)

  return (
    <div className="kart p-5 sm:p-6">
      <h2 className="text-lg font-bold text-selcuk-lacivert">{acikUclu ? 'Açık Uçlu Sınıf Listesi' : 'Dosya Yükleme'}</h2>
      {acikUclu && (
        <div className="mt-4">
          <Uyari tur="uyari">
            Lütfen <b>OBİS</b> sisteminden temin ettiğiniz orijinal sınıf listesi dosyasını yükleyin. Öğrencilerin soru bazlı puanlarını
            3. adımda (Not Yükleme) bu listeden üretilen şablonla gireceksiniz.
          </Uyari>
        </div>
      )}

      {oncekiKullan && sinav && (
        <div className="mt-4">
          <Uyari tur="basari">
            Dosyalar daha önce yüklendi:{' '}
            {sinav.optikDosyaAdi && (
              <>
                <b>{sinav.optikDosyaAdi}</b> ({sinav.optikKagitSayisi} kâğıt{sinav.optikSablonAdi && <>, “{sinav.optikSablonAdi}” şablonunun {sinav.optikSablonSurumNo ? `${sinav.optikSablonSurumNo}. sürümüyle` : 'ile'}</>}) ve{' '}
              </>
            )}
            <b>{sinav.sinifListesiDosyaAdi}</b> ({sinav.sinifMevcudu} öğrenci). Değiştirmek için yeni dosya seçin.
          </Uyari>
        </div>
      )}

      <div data-rehber="sinav1-tarih" className="mt-5 rounded-xl border border-slate-200 bg-white p-3">
        <label className="block max-w-xs">
          <span className="text-xs font-semibold text-selcuk-metin-soluk">Sınav Tarihi <span className="text-red-600">*</span></span>
          <input type="date" value={tarih} max={bugun()} onChange={(e) => setTarih(e.target.value)}
            className="mt-1 w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20" />
        </label>
        <p className="mt-1.5 text-xs text-selcuk-metin-soluk">Sınavın yapıldığı gün. Bütün raporlarda bu tarih yer alır.</p>
      </div>

      <div className={`mt-5 grid gap-5 ${acikUclu ? 'max-w-xl' : 'lg:grid-cols-2'}`}>
        {/* Optik dosyası */}
        <div className={`space-y-3 ${acikUclu ? 'hidden' : ''}`}>
          <label data-rehber="sinav1-sablon" className="block rounded-xl border border-slate-200 bg-white p-3">
            <span className="text-xs font-semibold text-selcuk-metin-soluk">Optik Form Şablonu</span>
            <select
              className="mt-1 w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20"
              value={sablonId ?? ''}
              disabled={!sablonlar.data}
              onChange={(e) => sablonDegistir(Number(e.target.value))}
            >
              {sablonlar.data?.map((s) => (
                <option key={s.id} value={s.id}>{s.ad}{s.id === varsayilanSablon(sablonlar.data)?.id ? ' (varsayılan)' : ''}</option>
              ))}
            </select>
            {secilenSablon && (
              <span className="mt-1.5 block font-mono text-[11px] text-selcuk-metin-soluk">{sablonOzeti(secilenSablon)}</span>
            )}
          </label>
          <div className={`rounded-xl border-2 border-dashed p-4 ${optik?.onizleme ? 'border-emerald-300 bg-emerald-50/60' : 'border-emerald-300/70 bg-emerald-50/30'}`}>
            <div className="flex items-center gap-2 font-semibold">
              <Upload className="h-4 w-4" /> Optik Okuyucu Dosyası (.txt)
            </div>
            <input ref={optikInput} type="file" accept=".txt,.dat" hidden
              onChange={(e) => e.target.files?.[0] && optikSec(e.target.files[0])} />
            {optik ? (
              <>
                <button className="btn mt-4 w-full bg-red-100 py-2.5 text-red-700 hover:bg-red-200"
                  onClick={() => { setOptik(null); if (optikInput.current) optikInput.current.value = '' }}>
                  <X className="h-4 w-4" /> Kaldır
                </button>
                <DosyaKarti ad={optik.dosya.name} boyut={boyut(optik.dosya.size)} Ikon={FileText} yukleniyor={!optik.onizleme && !optik.hata} />
              </>
            ) : (
              <button data-rehber="sinav1-optik" className="btn mt-4 w-full bg-emerald-600 py-2.5 text-white hover:bg-emerald-700" onClick={() => optikInput.current?.click()}>
                <FileText className="h-4 w-4" /> Dosya Seç
              </button>
            )}
          </div>

          {optik?.hata && <Uyari tur="hata">{optik.hata}</Uyari>}
          {optik?.onizleme && (
            <div className="rounded-lg border border-slate-200 bg-white p-3 text-sm">
              <div className="grid grid-cols-2 gap-2 sm:grid-cols-4">
                <Ozet etiket="Öğrenci kâğıdı" deger={optik.onizleme.ogrenciSayisi} />
                <Ozet etiket="Cevap anahtarı" deger={optik.onizleme.cevapAnahtariSayisi} />
                <Ozet etiket="Soru" deger={optik.onizleme.tahminiSoruSayisi} />
                <Ozet etiket="Kitapçık" deger={Object.entries(optik.onizleme.kitapcikDagilimi).map(([k, v]) => `${k}:${v}`).join(' ')} />
              </div>
              <p className="mt-2 text-xs text-selcuk-metin-soluk">Karakter kodlaması: {optik.onizleme.kodlama}</p>
            </div>
          )}
          {optik?.onizleme?.uyarilar.map((u) => <Uyari key={u} tur="uyari">{u}</Uyari>)}

          <div className="flex gap-2 rounded-lg border border-amber-200 bg-amber-50 px-3 py-2.5 text-sm text-amber-800">
            <Info className="mt-0.5 h-4 w-4 shrink-0" />
            Optik dosyanız seçilen şablondaki alan konumlarına göre okunur. Dosya okunamazsa veya alanlar kaymış görünürse farklı bir
            şablon seçin; kullandığınız form listede yoksa dekanlıktan eklemesini isteyin.
          </div>
        </div>

        {/* Sınıf listesi */}
        <div className="space-y-3">
          <div data-rehber="sinav1-liste" className="rounded-xl border-2 border-dashed border-amber-300 bg-amber-50/40 p-4">
            <div className="flex items-center justify-between gap-2">
              <span className="flex items-center gap-2 font-semibold">
                <Upload className="h-4 w-4" /> Sınıf Listesi (.xlsx)
              </span>
              <span className="text-sm text-selcuk-metin-soluk">{listeler.length}/{EN_FAZLA_LISTE}</span>
            </div>
            <input ref={listeInput} type="file" accept=".xlsx" hidden
              onChange={(e) => {
                if (e.target.files?.[0]) listeEkle(e.target.files[0])
                e.target.value = ''
              }} />
            <div className="mt-4 space-y-2">
              {listeler.map((l) => (
                <DosyaKarti key={l.dosya.name + l.dosya.size} ad={l.dosya.name} boyut={boyut(l.dosya.size)} Ikon={FileSpreadsheet}
                  yukleniyor={!l.onizleme && !l.hata} ek={l.onizleme ? `${l.onizleme.ogrenciSayisi} öğrenci` : undefined}
                  kaldir={() => setListeler((x) => x.filter((y) => y !== l))} />
              ))}
            </div>
            {listeler.length < EN_FAZLA_LISTE && (
              <button className="btn-birincil mt-3 w-full py-2.5" onClick={() => listeInput.current?.click()}>
                <Plus className="h-4 w-4" /> Dosya Ekle
              </button>
            )}
          </div>

          {listeler.filter((l) => l.hata).map((l) => <Uyari key={l.dosya.name} tur="hata">{l.dosya.name}: {l.hata}</Uyari>)}
          {listeler.filter((l) => ders.data && l.onizleme?.dersKodu && l.onizleme.dersKodu !== ders.data.kod).map((l) => (
            <Uyari key={`ders-${l.dosya.name}`} tur="uyari">
              {l.dosya.name} {l.onizleme!.dersKodu} kodlu derse ait görünüyor; bu ders {ders.data!.kod}. Doğru sınıf listesini yüklediğinizden emin olun.
            </Uyari>
          ))}
          {listeler.flatMap((l) => l.onizleme?.uyarilar ?? []).map((u) => <Uyari key={u} tur="uyari">{u}</Uyari>)}
          {listeler.length > 1 && toplamOgrenci > 0 && (
            <p className="text-sm text-selcuk-metin-soluk">İki şubenin listesi birleştirilecek: toplam {toplamOgrenci} öğrenci.</p>
          )}

          <div className="rounded-lg border border-slate-200 bg-white">
            <button type="button" onClick={() => setFormatAcik((a) => !a)}
              className="flex w-full items-center justify-between px-3 py-2.5 text-sm font-semibold">
              <span className="flex items-center gap-2"><Info className="h-4 w-4 text-emerald-600" /> Sınıf Listesi Formatı Nasıl Olmalı?</span>
              {formatAcik ? <ChevronDown className="h-4 w-4" /> : <ChevronRight className="h-4 w-4" />}
            </button>
            {formatAcik && (
              <div className="border-t border-slate-100 px-3 py-3 text-sm text-selcuk-metin-soluk">
                <p>OBİS'ten indirdiğiniz orijinal sınıf listesini doğrudan yükleyebilirsiniz. Sistem başlık satırını kendisi bulur.</p>
                <ul className="mt-2 list-disc space-y-1 pl-5">
                  <li><b>Öğrenci No</b> (veya OGRENCINO / Numara) sütunu zorunludur.</li>
                  <li><b>Adı</b> + <b>Soyadı</b> ya da tek bir <b>Ad Soyad</b> sütunu bulunmalıdır.</li>
                  <li>İki şube için iki ayrı liste yükleyebilirsiniz; listeler birleştirilir.</li>
                </ul>
              </div>
            )}
          </div>
        </div>
      </div>

      {!acikUclu && optik?.onizleme && secilenSablon && (
        <OkunanKagitlar
          satirlar={optik.onizleme.satirlar}
          hamSatirlar={optik.hamSatirlar ?? []}
          alanlar={secilenSablon.alanlar}
          soruSayisi={optik.onizleme.tahminiSoruSayisi}
          beklenenTur={tur === 'Vize' ? '1' : tur === 'Final' ? '2' : tur === 'Butunleme' ? '3' : ''}
        />
      )}

      {!oncekiKullan && sinav && sinav.tamamlananAdim > 1 && (optik || listeler.length > 0) && (
        <div className="mt-4">
          <Uyari tur="uyari">
            Yeni dosya yüklerseniz bu sınavın eşleştirmesi, puanları ve eklemeleri sıfırlanır{sinav.durum === 'Tamamlandi' ? '; sınav yeniden tamamlanana kadar analizde görünmez' : ''}.
            Girdiğiniz {acikUclu ? 'soru ayarları' : 'cevap anahtarı'} korunur.
          </Uyari>
        </div>
      )}
      {/* Soru dosyası (isteğe bağlı); test sınavında kitapçık başına bir dosya */}
      <div data-rehber="sinav1-soru-dosyasi" className="mt-6 rounded-xl border-2 border-dashed border-slate-300 p-4">
        <span className="flex items-center gap-2 font-semibold">
          <FileQuestion className="h-4 w-4" /> {acikUclu ? 'Soru Dosyası' : 'Soru Dosyaları'} (PDF veya Word) <span className="text-xs font-normal text-selcuk-metin-soluk">isteğe bağlı</span>
        </span>
        <p className="mt-1 text-xs text-selcuk-metin-soluk">
          {acikUclu
            ? 'Yüklerseniz öğrenme çıktıları adımında yapay zekâ soruları bu dosyadan okuyarak soru–çıktı eşleştirmesi önerir; öneri siz onaylamadan uygulanmaz.'
            : 'Yüklerseniz 2. adımda yapay zekâ A kitapçığının dosyasından soru, seçenek, cevap ve puanları önerir; B, C… kitapçıklarının dosyalarından da soruların A kitapçığındaki karşılığını bulur. Öneriler siz onaylamadan kesinleşmez. Dosyaları 2. adımda da yükleyebilirsiniz.'}
        </p>
        <div className="mt-3 space-y-2">
          {(acikUclu ? ['A'] : soruKitapciklari).map((k) => {
            const f = soruDosyalari[k]
            return (
              <div key={k} className="flex flex-wrap items-center gap-3 rounded-lg border border-slate-200 bg-white px-3 py-2">
                {!acikUclu && <span className="w-28 shrink-0 text-sm font-semibold text-selcuk-lacivert">{k} Kitapçığı</span>}
                {f ? (
                  <span className="flex min-w-0 flex-1 items-center gap-2 text-sm">
                    <FileText className="h-4 w-4 shrink-0 text-emerald-600" />
                    <span className="truncate font-medium">{f.name}</span>
                    <span className="shrink-0 text-xs text-selcuk-metin-soluk">{boyut(f.size)}</span>
                  </span>
                ) : (
                  <span className="flex-1 text-sm text-selcuk-metin-soluk">Dosya seçilmedi</span>
                )}
                <input ref={(el) => { soruInputlari.current[k] = el }} type="file" accept=".pdf,.docx" hidden
                  aria-label={acikUclu ? 'Soru dosyası' : `${k} kitapçığının soru dosyası`}
                  onChange={(e) => { if (e.target.files?.[0]) soruSec(k, e.target.files[0]); e.target.value = '' }} />
                <button className="btn-ikincil px-3 py-1.5 text-sm" onClick={() => soruInputlari.current[k]?.click()}>
                  <Upload className="h-4 w-4" /> {f ? 'Değiştir' : 'Dosya Seç'}
                </button>
                {(f || k !== 'A') && (
                  <button type="button" className="rounded p-1.5 text-red-600 hover:bg-red-50" title="Kaldır"
                    aria-label={acikUclu ? 'Soru dosyasını kaldır' : `${k} kitapçığının soru dosyasını kaldır`} onClick={() => soruKaldir(k)}>
                    <X className="h-4 w-4" />
                  </button>
                )}
              </div>
            )
          })}
        </div>
        {!acikUclu && sonrakiKitapcik && (
          <button type="button" className="mt-2 inline-flex items-center gap-1.5 text-sm font-semibold text-selcuk-mavi hover:underline"
            onClick={() => setSoruKitapciklari((l) => [...l, sonrakiKitapcik].sort())}>
            <Plus className="h-4 w-4" /> {sonrakiKitapcik} Kitapçığının Soru Dosyasını Ekle
          </button>
        )}
        {soruHatasi && <div className="mt-3"><Uyari tur="uyari">{soruHatasi}</Uyari></div>}
      </div>

      {tarihKaydet.isError && <div className="mt-4"><Uyari tur="hata">{hataMesaji(tarihKaydet.error)}</Uyari></div>}
      {yukle.isError && <div className="mt-4"><Uyari tur="hata">{hataMesaji(yukle.error)}</Uyari></div>}
      {yukle.data && yeniUyarilar(yukle.data.s).length > 0 && (
        <div className="mt-4 space-y-2">
          <Uyari tur="basari">Dosyalar kaydedildi. Lütfen aşağıdaki uyarıları kontrol edin.</Uyari>
          {yeniUyarilar(yukle.data.s).map((u) => <Uyari key={u} tur="uyari">{u}</Uyari>)}
        </div>
      )}

      <div data-rehber="sinav1-ileri" className="mt-6 flex justify-end">
        {yukle.data && (yeniUyarilar(yukle.data.s).length > 0 || !yukle.data.soruTamam) ? (
          <button className="btn-birincil" onClick={ileri}>Uyarıları gördüm, devam et <ChevronRight className="h-4 w-4" /></button>
        ) : (
          <button
            className="btn-birincil"
            disabled={!devamEdilebilir || bekliyor}
            onClick={ilerle}
          >
            {bekliyor ? <><Loader2 className="h-4 w-4 animate-spin" /> Yükleniyor…</> : <>İleri <ChevronRight className="h-4 w-4" /></>}
          </button>
        )}
      </div>
    </div>
  )
}

function DosyaKarti({ ad, boyut, Ikon, yukleniyor, ek, kaldir }: {
  ad: string; boyut: string; Ikon: typeof FileText; yukleniyor?: boolean; ek?: string; kaldir?: () => void
}) {
  return (
    <div className="mt-3 flex items-center gap-3 rounded-lg border border-emerald-200 bg-white px-3 py-2.5">
      <Ikon className="h-5 w-5 shrink-0 text-emerald-600" />
      <div className="min-w-0 flex-1">
        <div className="truncate text-sm font-semibold text-emerald-800">{ad}</div>
        <div className="text-xs text-selcuk-metin-soluk">{boyut}{ek && ` · ${ek}`}</div>
      </div>
      {yukleniyor && <Loader2 className="h-4 w-4 animate-spin text-selcuk-mavi" aria-label="Okunuyor" />}
      {kaldir && (
        <button onClick={kaldir} className="rounded p-1 text-red-600 hover:bg-red-50" aria-label={`${ad} dosyasını kaldır`}>
          <X className="h-4 w-4" />
        </button>
      )}
    </div>
  )
}

function Ozet({ etiket, deger }: { etiket: string; deger: string | number }) {
  return (
    <div>
      <div className="text-xs text-selcuk-metin-soluk">{etiket}</div>
      <div className="font-bold text-selcuk-lacivert">{deger}</div>
    </div>
  )
}
