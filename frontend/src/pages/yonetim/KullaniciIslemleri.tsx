import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { KeyRound, Loader2, Pencil, Search, ShieldCheck, UserPlus, UsersRound } from 'lucide-react'
import Modal from '../../components/Modal'
import GeciciSifreKutusu from '../../components/GeciciSifreKutusu'
import { Alan, Uyari } from '../../components/form'
import { api, hataMesaji } from '../../lib/api'
import { useAuth } from '../../auth/AuthContext'
import { rolAdi, type Rol } from '../../lib/roller'
import { donemAdi, ogretimTuruKisa } from '../../lib/bicim'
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
  yoneticiYetkisi: boolean
  aktif: boolean
  sifreDegistirmeli: boolean
  dersler: DersOzeti[]
  bolumId: number | null
  bolum: string | null
  fakulteId: number | null
  fakulte: string | null
}

interface DersSatiri {
  id: number
  kod: string
  ad: string
  akademikYil: string
  donem: 'Guz' | 'Bahar'
  ogretimTuru: 'NormalOgretim' | 'IkinciOgretim'
  sinif: number
  egitmenler: { id: number; tamAd: string; gorev: 'Sorumlu' | 'Yardimci' }[]
  bolum: string
}

const unvanlar = ['Prof. Dr.', 'Doç. Dr.', 'Dr. Öğr. Üyesi', 'Öğr. Gör. Dr.', 'Öğr. Gör.', 'Arş. Gör. Dr.', 'Arş. Gör.']

export default function KullaniciIslemleri() {
  const { kullanici: ben, yoneticiMi, dekanlikYonetir } = useAuth()
  const [sekme, setSekme] = useState<'kullanicilar' | 'dersler'>('kullanicilar')

  return (
    <div className="kart p-5 sm:p-6">
      <h2 className="text-lg font-bold text-selcuk-lacivert">Kullanıcı İşlemleri</h2>
      <div className="mt-4 flex flex-wrap gap-2" role="tablist">
        <button data-rehber="yonetim-kullanici-sekme" role="tab" aria-selected={sekme === 'kullanicilar'} onClick={() => setSekme('kullanicilar')}
          className={sekme === 'kullanicilar' ? 'btn-birincil' : 'btn-ikincil'}>
          <UsersRound className="h-4 w-4" /> Kullanıcılar
        </button>
        {yoneticiMi && (
          <button data-rehber="yonetim-atama-sekme" role="tab" aria-selected={sekme === 'dersler'} onClick={() => setSekme('dersler')}
            className={sekme === 'dersler' ? 'btn-birincil' : 'btn-ikincil'}>
            <ShieldCheck className="h-4 w-4" /> Derslere Eğitmen Atama
          </button>
        )}
      </div>
      {!yoneticiMi && dekanlikYonetir && (
        <div className="mt-4">
          <Uyari tur="bilgi">
            Dekanlık olarak <b>{ben?.birim ?? 'fakültenizin'}</b> bölümlerindeki hesapları yönetirsiniz: hesap açar, düzenler, pasif yapar,
            şifre sıfırlar ve <b>bölüm başkanı atarsınız</b>. Dekanlık rolü ve yönetici yetkisi sistem yöneticisine aittir.
          </Uyari>
        </div>
      )}
      {!yoneticiMi && !dekanlikYonetir && (
        <div className="mt-4">
          <Uyari tur="bilgi">
            Bölüm başkanı olarak yalnızca <b>{ben?.birim ?? 'bölümünüzün'}</b> hesaplarını yönetirsiniz: öğretim elemanı hesabı açar, düzenler,
            pasif yapar ve şifre sıfırlarsınız. Rol ve yönetici yetkisi sistem yöneticisine aittir; derslere öğretim elemanı atamayı Bölüm
            Panosu'ndaki "Ekibi düzenle" ile yaparsınız.
          </Uyari>
        </div>
      )}
      <div className="mt-5">{sekme === 'kullanicilar' ? <KullaniciListesi /> : <EgitmenAtama />}</div>
    </div>
  )
}

function KullaniciListesi() {
  const { kullanici: ben } = useAuth()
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
          <UserPlus className="h-4 w-4" /> Yeni Kullanıcı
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
              <th className="py-3 pr-4 font-semibold">Yetki / Durum</th>
              <th className="py-3 pr-4 font-semibold">Dersleri</th>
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
            {liste.map((k) => (
              <tr key={k.id} className="border-b border-slate-100 align-top last:border-0">
                <td className="py-3 pr-4">
                  <div className="whitespace-nowrap font-semibold">{k.tamAd}</div>
                  <div className="whitespace-nowrap text-xs">{k.eposta}</div>
                  {(k.bolum ?? k.fakulte) && <div className="whitespace-nowrap text-xs text-selcuk-metin-soluk">{k.rol === 'Dekanlik' ? k.fakulte : k.bolum}</div>}
                  {k.id === ben?.id && <div className="text-xs text-selcuk-metin-soluk">(siz)</div>}
                </td>
                <td className="py-3 pr-4">{k.personelNo}</td>
                <td className="py-3 pr-4">
                  <div className="flex flex-wrap gap-1">
                    <Rozet renk={k.rol === 'Admin' ? 'lacivert' : k.rol === 'OgretimUyesi' ? 'gri' : 'yesil'}>{rolAdi[k.rol]}</Rozet>
                    {k.rol !== 'Admin' && k.yoneticiYetkisi && <Rozet renk="altin">Yönetici</Rozet>}
                  </div>
                  <div className="mt-1">
                    {!k.aktif ? (
                      <Rozet renk="kirmizi">Pasif</Rozet>
                    ) : k.sifreDegistirmeli ? (
                      <Rozet renk="sari">İlk giriş bekleniyor</Rozet>
                    ) : (
                      <Rozet renk="yesil">Aktif</Rozet>
                    )}
                  </div>
                </td>
                <td className="py-3 pr-4">
                  {k.rol === 'Admin' || k.rol === 'Dekanlik' ? (
                    <span className="text-selcuk-metin-soluk">Ders vermez</span>
                  ) : k.dersler.length === 0 ? (
                    <span className="text-selcuk-metin-soluk">—</span>
                  ) : (
                    <DersListesi dersler={k.dersler} />
                  )}
                </td>
                <td className="py-3 text-right">
                  {k.rol !== 'Admin' && (
                    <div className="flex justify-end gap-1.5">
                      {k.id !== ben?.id && k.aktif && (
                        <button data-rehber="yonetim-kullanici-sifre" className="btn-ikincil px-2.5 py-1.5 text-xs" title="Talep beklemeden yeni geçici şifre üret" onClick={() => setSifirlanan(k)}>
                          <KeyRound className="h-4 w-4" /> Şifre
                        </button>
                      )}
                      <button data-rehber="yonetim-kullanici-duzenle" className="btn-ikincil px-2.5 py-1.5 text-xs" onClick={() => setDuzenlenen(k)}>
                        <Pencil className="h-4 w-4" /> Düzenle
                      </button>
                    </div>
                  )}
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
  const { kullanici: ben, yoneticiMi } = useAuth()
  const queryClient = useQueryClient()
  const adminMi = ben?.rol === 'Admin'
  // Dekanlık yalnızca kendi fakültesinin bölümlerini seçer ve bölüm başkanı rolünü verip alabilir
  const dekanlikKullanicisi = !yoneticiMi && ben?.rol === 'Dekanlik'
  const tumFakulteler = useQuery(tanimSorgulari.fakulteler)
  const fakulteler = { ...tumFakulteler, data: dekanlikKullanicisi ? tumFakulteler.data?.filter((f) => f.ad === ben?.birim) : tumFakulteler.data }
  const bolumler = fakulteler.data?.flatMap((f) => f.bolumler) ?? []
  const rolSecebilir = adminMi || (dekanlikKullanicisi && kayit?.rol !== 'Dekanlik')
  const secimKutusu =
    'w-full rounded-lg border border-slate-300 bg-white px-3 py-2.5 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20 disabled:bg-slate-50'
  const [form, setForm] = useState({
    unvan: kayit?.unvan ?? 'Dr. Öğr. Üyesi',
    ad: kayit?.ad ?? '',
    soyad: kayit?.soyad ?? '',
    eposta: kayit?.eposta ?? '',
    personelNo: kayit?.personelNo ?? '',
    yoneticiYetkisi: kayit?.yoneticiYetkisi ?? false,
    aktif: kayit?.aktif ?? true,
    /** Boş bırakılırsa ve tek bölüm varsa o bölüm atanır */
    bolumId: kayit?.bolumId ? String(kayit.bolumId) : '',
    rol: (kayit?.rol ?? 'OgretimUyesi') as Rol,
    fakulteId: kayit?.fakulteId && kayit.rol === 'Dekanlik' ? String(kayit.fakulteId) : '',
  })
  const dekanlik = form.rol === 'Dekanlik'
  const degistir = (alan: keyof typeof form) => (e: React.ChangeEvent<HTMLInputElement | HTMLSelectElement>) =>
    setForm((f) => ({ ...f, [alan]: e.target.type === 'checkbox' ? (e.target as HTMLInputElement).checked : e.target.value }))

  // Yeni hesabın geçici şifresi yalnızca bu yanıtta gelir; pencere kapanmadan gösterilir
  const [eklenen, setEklenen] = useState<{ kullanici: KullaniciSatiri; geciciSifre: string } | null>(null)

  const kaydet = useMutation({
    meta: { bildirim: 'Kullanıcı kaydedildi' },
    mutationFn: async () => {
      const govde = {
        ...form,
        bolumId: !dekanlik && form.bolumId ? Number(form.bolumId) : null,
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
      baslik={kayit ? 'Kullanıcıyı Düzenle' : 'Yeni Kullanıcı'}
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
            className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2.5 text-sm focus:border-selcuk-mavi focus:outline-none focus:ring-2 focus:ring-selcuk-mavi/20">
            {unvanlar.map((u) => <option key={u}>{u}</option>)}
          </select>
        </div>
        <div className="grid gap-4 sm:grid-cols-2">
          <Alan etiket="Ad" value={form.ad} onChange={degistir('ad')} required />
          <Alan etiket="Soyad" value={form.soyad} onChange={degistir('soyad')} required />
        </div>
        {!kayit && (
          <Alan etiket="E-posta" type="email" placeholder="ad.soyad@selcuk.edu.tr" value={form.eposta} onChange={degistir('eposta')} required />
        )}
        <Alan etiket="Personel No" inputMode="numeric" value={form.personelNo} onChange={degistir('personelNo')} required />
        <div>
          <label className="mb-1.5 block text-sm font-semibold" htmlFor="rol">Rol</label>
          <select id="rol" value={form.rol} onChange={degistir('rol')} disabled={!rolSecebilir} className={secimKutusu}>
            <option value="OgretimUyesi">Öğretim Elemanı: kendi derslerine not girer</option>
            <option value="BolumBaskani">Bölüm Başkanı: ders verir, bölümünün tüm derslerini görür</option>
            {(adminMi || form.rol === 'Dekanlik') && <option value="Dekanlik">Dekanlık: fakültesinin tüm derslerini görür, ders vermez</option>}
          </select>
          {!rolSecebilir && (
            <p className="mt-1 text-xs text-selcuk-metin-soluk">
              {dekanlikKullanicisi ? 'Dekanlık rolünü yalnızca sistem yöneticisi verebilir veya alabilir.' : 'Rolleri sistem yöneticisi verir; bölüm başkanı rolünü dekanlık da verebilir.'}
            </p>
          )}
          {dekanlikKullanicisi && rolSecebilir && <p className="mt-1 text-xs text-selcuk-metin-soluk">Bir bölümün tek bir bölüm başkanı olur; önce mevcut başkanın rolünü değiştirin.</p>}
        </div>
        {dekanlik ? (
        <div>
          <label className="mb-1.5 block text-sm font-semibold" htmlFor="fakulte">Fakülte</label>
          <select id="fakulte" value={form.fakulteId} onChange={degistir('fakulteId')} required className={secimKutusu}>
            <option value="">Fakülte seçin</option>
            {fakulteler.data?.map((f) => <option key={f.id} value={f.id}>{f.ad}</option>)}
          </select>
        </div>
        ) : (
        <div>
          <label className="mb-1.5 block text-sm font-semibold" htmlFor="bolum">Bölüm</label>
          {!yoneticiMi && !dekanlikKullanicisi ? (
            <div className="rounded-lg border border-slate-200 bg-slate-50 px-3 py-2.5 text-sm">{ben?.birim ?? 'Bölümünüz'} <span className="text-xs text-selcuk-metin-soluk">(yalnızca kendi bölümünüz)</span></div>
          ) : (
          <select id="bolum" value={form.bolumId} onChange={degistir('bolumId')} required={bolumler.length > 1 || dekanlikKullanicisi}
            className={secimKutusu}>
            <option value="">{bolumler.length === 1 && !dekanlikKullanicisi ? bolumler[0].ad : 'Bölüm seçin'}</option>
            {(bolumler.length > 1 || dekanlikKullanicisi) && fakulteler.data?.map((f) => (
              <optgroup key={f.id} label={f.ad}>
                {f.bolumler.map((b) => <option key={b.id} value={b.id}>{b.ad}</option>)}
              </optgroup>
            ))}
          </select>
          )}
        </div>
        )}

        <label className={`flex items-start gap-3 rounded-lg border border-slate-200 p-3 ${!adminMi ? 'opacity-60' : ''}`}>
          <input type="checkbox" className="mt-0.5 h-4 w-4 accent-selcuk-mavi" checked={form.yoneticiYetkisi}
            onChange={degistir('yoneticiYetkisi')} disabled={!adminMi} />
          <span>
            <span className="block text-sm font-semibold">Yönetici yetkisi</span>
            <span className="block text-xs text-selcuk-metin-soluk">
              Rolüne ek olarak şifre sıfırlama, kullanıcı işlemleri, notlandırma, optik form ve kurum ayarlarını yönetir.
              {!adminMi && ' Bu yetkiyi yalnızca sistem yöneticisi verebilir.'}
            </span>
          </span>
        </label>

        {kayit && kayit.id !== ben?.id && (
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

function EgitmenAtama() {
  const [secilen, setSecilen] = useState<DersSatiri | null>(null)
  const [mesaj, setMesaj] = useState<string | null>(null)

  const dersler = useQuery({
    queryKey: ['yonetim', 'dersler'],
    queryFn: async () => (await api.get<DersSatiri[]>('/yonetim/dersler')).data,
  })

  return (
    <>
      <p className="text-sm text-selcuk-metin-soluk">
        Bir öğretim elemanı yalnızca eğitmen olarak atandığı derslerde sınav girişi yapabilir. Bölüm başkanı ve dekanlık sonuçları
        birim panosundan salt okunur görür.
      </p>
      {mesaj && (
        <div className="mt-4">
          <Uyari tur="basari">{mesaj}</Uyari>
        </div>
      )}
      <div className="mt-4 overflow-x-auto">
        <table className="w-full min-w-[720px] text-left text-sm">
          <thead>
            <tr className="border-b border-slate-200 text-selcuk-metin-soluk">
              <th className="py-3 pr-4 font-semibold">Kod</th>
              <th className="py-3 pr-4 font-semibold">Ders</th>
              <th className="py-3 pr-4 font-semibold">Dönem</th>
              <th className="py-3 pr-4 font-semibold">Eğitmen(ler)</th>
              <th className="py-3" />
            </tr>
          </thead>
          <tbody>
            {dersler.isLoading && (
              <tr>
                <td colSpan={5} className="py-8 text-center">
                  <Loader2 className="mx-auto h-5 w-5 animate-spin text-selcuk-mavi" />
                </td>
              </tr>
            )}
            {dersler.data?.map((d) => (
              <tr key={d.id} className="border-b border-slate-100 align-top last:border-0">
                <td className="py-3 pr-4 font-mono text-xs">{d.kod}</td>
                <td className="py-3 pr-4">
                  <div className="font-semibold">{d.ad}</div>
                  <div className="text-xs text-selcuk-metin-soluk">
                    {d.sinif}. sınıf · {ogretimTuruKisa(d.ogretimTuru)} · {d.bolum}
                  </div>
                </td>
                <td className="py-3 pr-4 whitespace-nowrap">{d.akademikYil} {donemAdi(d.donem)}</td>
                <td className="py-3 pr-4">
                  {d.egitmenler.length === 0 ? (
                    <span className="text-red-600">Atanmadı</span>
                  ) : (
                    d.egitmenler.map((e) => (
                      <div key={e.id}>
                        {e.tamAd}{' '}
                        <span className="text-[11px] text-selcuk-metin-soluk">({e.gorev === 'Sorumlu' ? 'sorumlu' : 'yardımcı'})</span>
                      </div>
                    ))
                  )}
                </td>
                <td className="py-3 text-right">
                  <button className="btn-ikincil px-3 py-1.5" onClick={() => setSecilen(d)}>
                    <UsersRound className="h-4 w-4" /> Eğitmen Ata
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {secilen && (
        <EgitmenSecimi
          ders={secilen}
          kapat={() => setSecilen(null)}
          tamamlandi={() => {
            setMesaj(`${secilen.ad} dersinin eğitmen ataması kaydedildi.`)
            setSecilen(null)
          }}
        />
      )}
    </>
  )
}

function EgitmenSecimi({ ders, kapat, tamamlandi }: { ders: DersSatiri; kapat: () => void; tamamlandi: () => void }) {
  const queryClient = useQueryClient()
  const [secili, setSecili] = useState<number[]>(ders.egitmenler.map((e) => e.id))
  const [sorumlu, setSorumlu] = useState<number | null>(ders.egitmenler.find((e) => e.gorev === 'Sorumlu')?.id ?? null)
  // Sorumlu listeden çıkarılırsa seçili kalan ilk eğitmen sorumlu olur
  const etkinSorumlu = sorumlu !== null && secili.includes(sorumlu) ? sorumlu : secili[0] ?? null

  const kullanicilar = useQuery({
    queryKey: ['yonetim', 'kullanicilar'],
    queryFn: async () => (await api.get<KullaniciSatiri[]>('/yonetim/kullanicilar')).data,
  })
  const ogretimUyeleri = (kullanicilar.data ?? []).filter((k) => (k.rol === 'OgretimUyesi' || k.rol === 'BolumBaskani' || k.rol === 'Dekanlik') && k.aktif)

  const kaydet = useMutation({
    meta: { bildirim: 'Eğitmenler güncellendi' },
    mutationFn: async () => api.put(`/yonetim/dersler/${ders.id}/egitmenler`, { kullaniciIdleri: secili, sorumluId: etkinSorumlu }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['yonetim'] })
      tamamlandi()
    },
  })

  return (
    <Modal baslik="Eğitmen Ata" aciklama={`${ders.kod} · ${ders.ad}`} kapat={kapat}>
      {kaydet.isError && (
        <div className="mb-4">
          <Uyari tur="hata">{hataMesaji(kaydet.error)}</Uyari>
        </div>
      )}
      <ul className="max-h-80 space-y-2 overflow-y-auto">
        {ogretimUyeleri.map((k) => (
          <li key={k.id}>
            <label className="flex items-center gap-3 rounded-lg border border-slate-200 p-3 hover:bg-selcuk-zemin">
              <input
                type="checkbox"
                className="h-4 w-4 accent-selcuk-mavi"
                checked={secili.includes(k.id)}
                onChange={(e) => setSecili((s) => (e.target.checked ? [...s, k.id] : s.filter((x) => x !== k.id)))}
              />
              <span className="min-w-0 flex-1">
                <span className="block text-sm font-semibold">{k.tamAd}</span>
                <span className="block text-xs text-selcuk-metin-soluk">{k.eposta}</span>
              </span>
              {secili.includes(k.id) && (
                <span className="flex shrink-0 items-center gap-1.5 text-xs font-semibold"
                  onClick={(e) => { e.preventDefault(); setSorumlu(k.id) }}>
                  <input type="radio" name="sorumlu" className="h-4 w-4 accent-selcuk-mavi" checked={etkinSorumlu === k.id}
                    onChange={() => setSorumlu(k.id)} aria-label={`${k.tamAd} sorumlu olsun`} />
                  {etkinSorumlu === k.id ? 'Sorumlu' : 'Yardımcı'}
                </span>
              )}
            </label>
          </li>
        ))}
      </ul>
      <div className="mt-5 flex justify-end gap-2">
        <button className="btn-ikincil" onClick={kapat}>Vazgeç</button>
        <button className="btn-birincil" disabled={kaydet.isPending || secili.length === 0} onClick={() => kaydet.mutate()}>
          {kaydet.isPending && <Loader2 className="h-4 w-4 animate-spin" />} Kaydet
        </button>
      </div>
    </Modal>
  )
}

function Rozet({ renk, children }: { renk: 'lacivert' | 'altin' | 'gri' | 'yesil' | 'sari' | 'kirmizi'; children: React.ReactNode }) {
  const stil = {
    lacivert: 'bg-selcuk-lacivert text-white',
    altin: 'bg-selcuk-altin/30 text-selcuk-lacivert',
    gri: 'bg-slate-100 text-slate-700',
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
