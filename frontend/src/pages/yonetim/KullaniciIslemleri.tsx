import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { KeyRound, Loader2, Pencil, Search, UserCog, UserPlus } from 'lucide-react'
import Modal from '../../components/Modal'
import GeciciSifreKutusu from '../../components/GeciciSifreKutusu'
import { Alan, Uyari } from '../../components/form'
import { api, hataMesaji } from '../../lib/api'
import { useAuth } from '../../auth/AuthContext'
import type { Rol } from '../../lib/roller'
import { bildir } from '../../lib/bildirim'
import { tanimSorgulari } from '../../lib/tanimlar'

interface DersOzeti {
  id: number
  kod: string
  ad: string
  akademikYil: string
  donem: string
}

interface KullaniciSatiri {
  id: number
  unvan: string
  ad: string
  soyad: string
  tamAd: string
  eposta: string
  personelNo: string
  rol: Rol
  aktif: boolean
  sifreDegistirmeli: boolean
  dersler: DersOzeti[]
  bolumId: number | null
  bolum: string | null
  fakulteId: number | null
  fakulte: string | null
}

interface BaskanAdayi {
  id: number
  tamAd: string
}

interface BolumBaskani {
  bolumId: number
  bolum: string
  baskan: BaskanAdayi | null
  adaylar: BaskanAdayi[]
}

/** Her kademe yalnızca bir altının hesaplarını yönetir */
const metinler: Partial<Record<Rol, { baslik: string; aciklama: string; yeni: string }>> = {
  Admin: {
    baslik: 'Dekanlık Hesapları', yeni: 'Yeni Dekanlık Hesabı',
    aciklama: 'Fakültelerin dekanlık hesaplarını açar ve şifrelerini sıfırlarsınız. Bölümleri ve bölüm başkanlarını dekanlık, öğretim elemanlarını bölüm başkanı yönetir.',
  },
  Dekanlik: {
    baslik: 'Bölüm Başkanları', yeni: 'Yeni Başkan Hesabı',
    aciklama: 'Fakültenizin bölüm başkanlarını belirler, hesaplarını ve şifrelerini yönetirsiniz. Öğretim elemanlarının hesaplarını ve ders atamalarını bölüm başkanı yapar.',
  },
  BolumBaskani: {
    baslik: 'Öğretim Elemanları', yeni: 'Yeni Öğretim Elemanı',
    aciklama: 'Bölümünüzün öğretim elemanlarının hesaplarını ve şifrelerini yönetirsiniz. Derslere öğretim elemanı atamayı Bölüm Panosu\'ndaki "Ekibi düzenle" ile yaparsınız.',
  },
}

const secimKutusu =
  'w-full rounded-lg border border-slate-300 bg-white px-3 py-2.5 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20'

const unvanlar = ['Prof. Dr.', 'Doç. Dr.', 'Dr. Öğr. Üyesi', 'Öğr. Gör. Dr.', 'Öğr. Gör.', 'Arş. Gör. Dr.', 'Arş. Gör.']

export default function KullaniciIslemleri() {
  const { kullanici: ben, dekanlikYonetir } = useAuth()
  const metin = metinler[ben?.rol ?? 'OgretimUyesi']

  return (
    <div className="space-y-5">
      <div className="kart p-5 sm:p-6">
        <h2 className="text-lg font-bold text-selcuk-lacivert">{metin?.baslik}</h2>
        <p className="mt-1 max-w-3xl text-sm text-selcuk-metin-soluk">
          {ben?.birim && <><b>{ben.birim}</b> · </>}{metin?.aciklama}
        </p>
      </div>
      {dekanlikYonetir && <BaskanAtama />}
      <div className="kart p-5 sm:p-6">
        {dekanlikYonetir && <h3 className="mb-4 font-bold">Bölüm başkanı hesapları</h3>}
        <KullaniciListesi />
      </div>
    </div>
  )
}

/** Dekanlık: her bölümün başkanı; görev bölümün öğretim elemanlarından birine devredilir. */
function BaskanAtama() {
  const [secilen, setSecilen] = useState<BolumBaskani | null>(null)
  const bolumler = useQuery({
    queryKey: ['yonetim', 'bolum-baskanlari'],
    queryFn: async () => (await api.get<BolumBaskani[]>('/yonetim/bolum-baskanlari')).data,
  })
  return (
    <div data-rehber="yonetim-baskan-atama" className="kart p-5 sm:p-6">
      <h3 className="font-bold">Bölümler ve başkanları</h3>
      {bolumler.isLoading && <Loader2 className="mx-auto my-6 h-5 w-5 animate-spin text-selcuk-mavi" />}
      {bolumler.isError && <div className="mt-3"><Uyari tur="hata">{hataMesaji(bolumler.error)}</Uyari></div>}
      {bolumler.data?.length === 0 && <p className="mt-2 text-sm text-selcuk-metin-soluk">Fakültenizde henüz bölüm yok. Önce Bölümler ve Dönemler ekranından bölüm ekleyin.</p>}
      <ul className="mt-3 divide-y divide-slate-100">
        {bolumler.data?.map((b) => (
          <li key={b.bolumId} className="flex flex-wrap items-center gap-x-4 gap-y-2 py-3">
            <div className="min-w-0 flex-1">
              <div className="text-sm font-semibold">{b.bolum}</div>
              <div className={`text-sm ${b.baskan ? 'text-selcuk-metin-soluk' : 'text-red-600'}`}>{b.baskan?.tamAd ?? 'Başkan atanmadı'}</div>
            </div>
            <button className="btn-ikincil px-3 py-1.5 text-sm" onClick={() => setSecilen(b)}>
              <UserCog className="h-4 w-4" /> {b.baskan ? 'Başkanı Değiştir' : 'Başkan Ata'}
            </button>
          </li>
        ))}
      </ul>
      {secilen && <BaskanPenceresi bolum={secilen} kapat={() => setSecilen(null)} />}
    </div>
  )
}

function BaskanPenceresi({ bolum, kapat }: { bolum: BolumBaskani; kapat: () => void }) {
  const queryClient = useQueryClient()
  const [secili, setSecili] = useState(bolum.baskan ? String(bolum.baskan.id) : '')
  const kaydet = useMutation({
    mutationFn: async () => (await api.put<{ mesaj: string }>(`/yonetim/bolumler/${bolum.bolumId}/baskan`, { kullaniciId: secili ? Number(secili) : null })).data,
    onSuccess: (r) => {
      bildir(r.mesaj)
      queryClient.invalidateQueries({ queryKey: ['yonetim'] })
      kapat()
    },
  })
  const adaylar = [...(bolum.baskan ? [bolum.baskan] : []), ...bolum.adaylar]
  return (
    <Modal baslik="Bölüm Başkanı" aciklama={bolum.bolum} kapat={kapat}>
      <form className="space-y-4 text-sm" onSubmit={(e) => { e.preventDefault(); kaydet.mutate() }}>
        {kaydet.isError && <Uyari tur="hata">{hataMesaji(kaydet.error)}</Uyari>}
        <label className="block font-semibold">
          Bölüm başkanı
          <select className={`${secimKutusu} mt-1.5 font-normal`} value={secili} onChange={(e) => setSecili(e.target.value)}>
            <option value="">Başkan yok</option>
            {adaylar.map((a) => <option key={a.id} value={a.id}>{a.tamAd}</option>)}
          </select>
        </label>
        <p className="text-selcuk-metin-soluk">
          {adaylar.length === 0
            ? 'Bölümde kayıtlı öğretim elemanı yok. "Yeni Başkan Hesabı" ile bu bölüme başkan hesabı açabilirsiniz.'
            : 'Önceki başkan öğretim elemanı olarak kalır, dersleri etkilenmez. Yeni başkanın yetkisi bir sonraki girişinde geçerli olur.'}
        </p>
        <div className="flex justify-end gap-2">
          <button type="button" className="btn-ikincil" onClick={kapat}>Vazgeç</button>
          <button type="submit" className="btn-birincil" disabled={kaydet.isPending || secili === String(bolum.baskan?.id ?? '')}>
            {kaydet.isPending && <Loader2 className="h-4 w-4 animate-spin" />} Kaydet
          </button>
        </div>
      </form>
    </Modal>
  )
}

function KullaniciListesi() {
  const { kullanici: ben } = useAuth()
  const dersSutunu = ben?.rol !== 'Admin'
  const [arama, setArama] = useState('')
  const [duzenlenen, setDuzenlenen] = useState<KullaniciSatiri | 'yeni' | null>(null)
  const [sifirlanan, setSifirlanan] = useState<KullaniciSatiri | null>(null)
  const [mesaj, setMesaj] = useState<string | null>(null)

  const kullanicilar = useQuery({
    queryKey: ['yonetim', 'kullanicilar'],
    queryFn: async () => (await api.get<KullaniciSatiri[]>('/yonetim/kullanicilar')).data,
  })

  const aranan = arama.trim().toLocaleLowerCase('tr-TR')
  const liste = (kullanicilar.data ?? []).filter(
    (k) => !aranan || `${k.tamAd} ${k.eposta} ${k.personelNo}`.toLocaleLowerCase('tr-TR').includes(aranan),
  )

  return (
    <>
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div className="relative sm:w-80">
          <Search className="absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
          <input
            className="w-full rounded-lg border border-slate-300 py-2 pl-9 pr-3 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20"
            placeholder="Ad, e-posta veya personel no ara…"
            value={arama}
            onChange={(e) => setArama(e.target.value)}
          />
        </div>
        <button data-rehber="yonetim-yeni-kullanici" className="btn-birincil" onClick={() => setDuzenlenen('yeni')}>
          <UserPlus className="h-4 w-4" /> {metinler[ben?.rol ?? 'OgretimUyesi']?.yeni}
        </button>
      </div>

      {mesaj && (
        <div className="mt-4">
          <Uyari tur="basari">{mesaj}</Uyari>
        </div>
      )}

      <div data-rehber="yonetim-kullanici-tablo" className="mt-4 overflow-x-auto">
        <table className="w-full min-w-[820px] text-left text-sm">
          <thead>
            <tr className="border-b border-slate-200 text-selcuk-metin-soluk">
              <th className="py-3 pr-4 font-semibold">Ad Soyad / E-posta</th>
              <th className="whitespace-nowrap py-3 pr-4 font-semibold">Personel No</th>
              <th className="py-3 pr-4 font-semibold">Durum</th>
              {dersSutunu && <th className="py-3 pr-4 font-semibold">Dersleri</th>}
              <th className="py-3" />
            </tr>
          </thead>
          <tbody>
            {kullanicilar.isLoading && (
              <tr>
                <td colSpan={5} className="py-8 text-center">
                  <Loader2 className="mx-auto h-5 w-5 animate-spin text-selcuk-mavi" />
                </td>
              </tr>
            )}
            {kullanicilar.isSuccess && liste.length === 0 && (
              <tr><td colSpan={5} className="py-6 text-center text-selcuk-metin-soluk">{aranan ? 'Aramaya uyan hesap yok.' : 'Henüz hesap yok.'}</td></tr>
            )}
            {liste.map((k) => (
              <tr key={k.id} className="border-b border-slate-100 align-top last:border-0">
                <td className="py-3 pr-4">
                  <div className="whitespace-nowrap font-semibold">{k.tamAd}</div>
                  <div className="whitespace-nowrap text-xs">{k.eposta}</div>
                  {(k.bolum ?? k.fakulte) && <div className="text-xs text-selcuk-metin-soluk">{k.bolum ?? k.fakulte}</div>}
                </td>
                <td className="py-3 pr-4">{k.personelNo}</td>
                <td className="py-3 pr-4">
                  <div>
                    {!k.aktif ? (
                      <Rozet renk="kirmizi">Pasif</Rozet>
                    ) : k.sifreDegistirmeli ? (
                      <Rozet renk="sari">İlk giriş bekleniyor</Rozet>
                    ) : (
                      <Rozet renk="yesil">Aktif</Rozet>
                    )}
                  </div>
                </td>
                {dersSutunu && (
                  <td className="py-3 pr-4">
                    {k.dersler.length === 0 ? <span className="text-selcuk-metin-soluk">—</span> : <DersListesi dersler={k.dersler} />}
                  </td>
                )}
                <td className="py-3 text-right">
                  <div className="flex justify-end gap-1.5">
                    {k.aktif && (
                      <button data-rehber="yonetim-kullanici-sifre" className="btn-ikincil px-2.5 py-1.5 text-xs" title="Talep beklemeden yeni geçici şifre üret" onClick={() => setSifirlanan(k)}>
                        <KeyRound className="h-4 w-4" /> Şifre
                      </button>
                    )}
                    <button data-rehber="yonetim-kullanici-duzenle" className="btn-ikincil px-2.5 py-1.5 text-xs" onClick={() => setDuzenlenen(k)}>
                      <Pencil className="h-4 w-4" /> Düzenle
                    </button>
                  </div>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      {sifirlanan && <SifreSifirlamaPenceresi kullanici={sifirlanan} kapat={() => setSifirlanan(null)} />}
      {duzenlenen && (
        <KullaniciFormu
          kayit={duzenlenen === 'yeni' ? null : duzenlenen}
          kapat={() => setDuzenlenen(null)}
          tamamlandi={(m) => {
            setMesaj(m)
            setDuzenlenen(null)
          }}
        />
      )}
    </>
  )
}

/** Talep beklemeden şifre sıfırlama: yeni geçici şifre bir kez gösterilir, kullanıcı ilk girişte değiştirir. */
function SifreSifirlamaPenceresi({ kullanici, kapat }: { kullanici: KullaniciSatiri; kapat: () => void }) {
  const queryClient = useQueryClient()
  const sifirla = useMutation({
    mutationFn: async () => (await api.post<{ geciciSifre: string; eposta: string }>(`/yonetim/kullanicilar/${kullanici.id}/sifre-sifirla`)).data,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['yonetim'] }),
  })
  return (
    <Modal baslik="Şifreyi Sıfırla" aciklama={`${kullanici.tamAd} · ${kullanici.eposta}`} kapat={kapat}>
      {sifirla.data ? (
        <>
          <GeciciSifreKutusu eposta={sifirla.data.eposta} sifre={sifirla.data.geciciSifre} />
          <div className="mt-5 flex justify-end"><button className="btn-birincil" onClick={kapat}>Şifreyi ilettim, kapat</button></div>
        </>
      ) : (
        <div className="space-y-4 text-sm">
          <p>Kullanıcının mevcut şifresi geçersiz olur ve rastgele bir <b>geçici şifre</b> üretilir. Geçici şifre size yalnızca bir kez gösterilir;
            kullanıcı ilk girişte kendi şifresini belirlemek zorundadır. Bekleyen şifre talebi varsa onaylanmış sayılır.</p>
          {sifirla.isError && <Uyari tur="hata">{hataMesaji(sifirla.error)}</Uyari>}
          <div className="flex justify-end gap-2">
            <button className="btn-ikincil" onClick={kapat}>Vazgeç</button>
            <button className="btn-birincil" disabled={sifirla.isPending} onClick={() => sifirla.mutate()}>
              {sifirla.isPending && <Loader2 className="h-4 w-4 animate-spin" />} Şifreyi Sıfırla
            </button>
          </div>
        </div>
      )}
    </Modal>
  )
}

function KullaniciFormu({
  kayit,
  kapat,
  tamamlandi,
}: {
  kayit: KullaniciSatiri | null
  kapat: () => void
  tamamlandi: (mesaj: string) => void
}) {
  const { kullanici: ben } = useAuth()
  const queryClient = useQueryClient()
  // Açılan hesabın rolü açan kişiden gelir: bilgi işlem → dekanlık, dekanlık → bölüm başkanı, bölüm başkanı → öğretim elemanı
  const dekanlik = ben?.rol === 'Admin'
  const baskan = ben?.rol === 'Dekanlik'
  const fakulteler = useQuery(tanimSorgulari.fakulteler)
  const bolumler = fakulteler.data?.find((f) => f.ad === ben?.birim)?.bolumler ?? []
  const [form, setForm] = useState({
    unvan: kayit?.unvan ?? 'Dr. Öğr. Üyesi',
    ad: kayit?.ad ?? '',
    soyad: kayit?.soyad ?? '',
    eposta: kayit?.eposta ?? '',
    personelNo: kayit?.personelNo ?? '',
    aktif: kayit?.aktif ?? true,
    bolumId: kayit?.bolumId ? String(kayit.bolumId) : '',
    fakulteId: kayit?.fakulteId ? String(kayit.fakulteId) : '',
  })
  const degistir = (alan: keyof typeof form) => (e: React.ChangeEvent<HTMLInputElement | HTMLSelectElement>) =>
    setForm((f) => ({ ...f, [alan]: e.target.type === 'checkbox' ? (e.target as HTMLInputElement).checked : e.target.value }))

  // Yeni hesabın geçici şifresi yalnızca bu yanıtta gelir; pencere kapanmadan gösterilir
  const [eklenen, setEklenen] = useState<{ kullanici: KullaniciSatiri; geciciSifre: string } | null>(null)

  const kaydet = useMutation({
    meta: { bildirim: 'Kullanıcı kaydedildi' },
    mutationFn: async () => {
      const govde = {
        ...form,
        bolumId: baskan && form.bolumId ? Number(form.bolumId) : null,
        fakulteId: dekanlik && form.fakulteId ? Number(form.fakulteId) : null,
      }
      return kayit
        ? { kullanici: (await api.put<KullaniciSatiri>(`/yonetim/kullanicilar/${kayit.id}`, govde)).data, geciciSifre: null }
        : (await api.post<{ kullanici: KullaniciSatiri; geciciSifre: string }>('/yonetim/kullanicilar', govde)).data
    },
    onSuccess: (r) => {
      queryClient.invalidateQueries({ queryKey: ['yonetim'] })
      if (r.geciciSifre) setEklenen({ kullanici: r.kullanici, geciciSifre: r.geciciSifre })
      else tamamlandi(`${r.kullanici.tamAd} güncellendi.`)
    },
  })

  if (eklenen) {
    const bitir = () => tamamlandi(`${eklenen.kullanici.tamAd} eklendi. İlk girişte geçici şifresini değiştirmesi istenecek.`)
    return (
      <Modal baslik="Hesap Oluşturuldu" aciklama={eklenen.kullanici.tamAd} kapat={bitir}>
        <GeciciSifreKutusu eposta={eklenen.kullanici.eposta} sifre={eklenen.geciciSifre} />
        <div className="mt-5 flex justify-end">
          <button type="button" className="btn-birincil" onClick={bitir}>Şifreyi ilettim, kapat</button>
        </div>
      </Modal>
    )
  }

  return (
    <Modal
      baslik={kayit ? 'Hesabı Düzenle' : metinler[ben?.rol ?? 'OgretimUyesi']?.yeni ?? 'Yeni Hesap'}
      aciklama={kayit ? kayit.eposta : 'Hesap oluşturulunca rastgele bir geçici şifre üretilir ve size bir kez gösterilir.'}
      kapat={kapat}
    >
      <form
        className="space-y-4"
        onSubmit={(e) => {
          e.preventDefault()
          kaydet.mutate()
        }}
      >
        {kaydet.isError && <Uyari tur="hata">{hataMesaji(kaydet.error)}</Uyari>}

        <div>
          <label className="mb-1.5 block text-sm font-semibold" htmlFor="unvan">Unvan</label>
          <select id="unvan" value={form.unvan} onChange={degistir('unvan')}
            className={secimKutusu}>
            {unvanlar.map((u) => <option key={u}>{u}</option>)}
          </select>
        </div>
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <Alan etiket="Ad" value={form.ad} onChange={degistir('ad')} required />
          <Alan etiket="Soyad" value={form.soyad} onChange={degistir('soyad')} required />
        </div>
        {!kayit && (
          <Alan etiket="E-posta" type="email" placeholder="ad.soyad@selcuk.edu.tr" value={form.eposta} onChange={degistir('eposta')} required />
        )}
        <Alan etiket="Personel No" inputMode="numeric" value={form.personelNo} onChange={degistir('personelNo')} required />
        {dekanlik && (
          <div>
            <label className="mb-1.5 block text-sm font-semibold" htmlFor="fakulte">Fakülte</label>
            <select id="fakulte" value={form.fakulteId} onChange={degistir('fakulteId')} required className={secimKutusu}>
              <option value="">Fakülte seçin</option>
              {fakulteler.data?.map((f) => <option key={f.id} value={f.id}>{f.ad}</option>)}
            </select>
          </div>
        )}
        {baskan && (
          <div>
            <label className="mb-1.5 block text-sm font-semibold" htmlFor="bolum">Başkanı olduğu bölüm</label>
            <select id="bolum" value={form.bolumId} onChange={degistir('bolumId')} required className={secimKutusu}>
              <option value="">Bölüm seçin</option>
              {bolumler.map((b) => <option key={b.id} value={b.id}>{b.ad}</option>)}
            </select>
            <p className="mt-1 text-xs text-selcuk-metin-soluk">Bir bölümün tek başkanı olur. Bölümün mevcut bir hocasını başkan yapmak için "Başkanı Değiştir" düğmesini kullanın.</p>
          </div>
        )}

        {kayit && (
          <label className="flex items-center gap-3 rounded-lg border border-slate-200 p-3">
            <input type="checkbox" className="h-4 w-4 accent-selcuk-mavi" checked={form.aktif} onChange={degistir('aktif')} />
            <span className="text-sm font-semibold">Hesap aktif</span>
          </label>
        )}

        <div className="flex justify-end gap-2 pt-2">
          <button type="button" className="btn-ikincil" onClick={kapat}>Vazgeç</button>
          <button type="submit" className="btn-birincil" disabled={kaydet.isPending}>
            {kaydet.isPending && <Loader2 className="h-4 w-4 animate-spin" />} Kaydet
          </button>
        </div>
      </form>
    </Modal>
  )
}

function Rozet({ renk, children }: { renk: 'yesil' | 'sari' | 'kirmizi'; children: React.ReactNode }) {
  const stil = {
    yesil: 'bg-emerald-100 text-emerald-800',
    sari: 'bg-amber-100 text-amber-800',
    kirmizi: 'bg-red-100 text-red-700',
  }[renk]
  return <span className={`inline-block whitespace-nowrap rounded-full px-2.5 py-1 text-xs font-semibold ${stil}`}>{children}</span>
}

/** Aynı ders birden çok yılda verilmişse bir kez gösterilir; uzun listeler kısaltılır, tamamı üzerine gelince görünür. */
function DersListesi({ dersler }: { dersler: DersOzeti[] }) {
  const tekil = [...new Map([...dersler].sort((a, b) => b.akademikYil.localeCompare(a.akademikYil)).map((d) => [d.kod, d])).values()]
    .sort((a, b) => a.kod.localeCompare(b.kod))
  const gosterilen = tekil.slice(0, 3)
  const tumu = tekil.map((d) => `${d.kod} ${d.ad}`).join('\n')
  return (
    <ul className="max-w-48 space-y-0.5" title={tumu}>
      {gosterilen.map((d) => (
        <li key={d.kod} className="truncate">
          <span className="font-mono text-xs text-selcuk-metin-soluk">{d.kod}</span> {d.ad}
        </li>
      ))}
      {tekil.length > 3 && <li className="text-xs font-semibold text-selcuk-mavi">+{tekil.length - 3} ders daha</li>}
    </ul>
  )
}
