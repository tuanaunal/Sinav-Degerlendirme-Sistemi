import { Navigate, Route, Routes } from 'react-router-dom'
import { anaSayfaYolu, useAuth } from './auth/AuthContext'
import KorumaliRota, { YukleniyorEkrani } from './auth/KorumaliRota'
import { birimRolleri, dersVerenRoller, okuyucuRoller } from './lib/roller'
import BirimPanosu from './pages/birim/BirimPanosu'
import BirimRaporu from './pages/birim/BirimRaporu'
import BolognaAktarim from './pages/birim/BolognaAktarim'
import SoruBankasi from './pages/ogretim-uyesi/SoruBankasi'
import BolognaBilgileri from './pages/ogretim-uyesi/BolognaBilgileri'
import BilesenNotGirisi from './pages/ogretim-uyesi/BilesenNotGirisi'
import Giris from './pages/auth/Giris'
import SifremiUnuttum from './pages/auth/SifremiUnuttum'
import SifreDegistir from './pages/auth/SifreDegistir'
import DersPanosu from './pages/ogretim-uyesi/DersPanosu'
import DersDetay from './pages/ogretim-uyesi/DersDetay'
import SinavGirisi from './pages/ogretim-uyesi/sinav-girisi/SinavGirisi'
import SinavAnalizi from './pages/ogretim-uyesi/SinavAnalizi'
import DonemDegerlendirme from './pages/ogretim-uyesi/DonemDegerlendirme'
import YonetimDuzeni from './pages/yonetim/YonetimDuzeni'
import SifreSifirlama from './pages/yonetim/SifreSifirlama'
import KullaniciIslemleri from './pages/yonetim/KullaniciIslemleri'
import NotlandirmaYonetmeligi from './pages/yonetim/NotlandirmaYonetmeligi'
import YapayZekaAyarlari from './pages/yonetim/YapayZekaAyarlari'
import OptikFormAyarlari from './pages/yonetim/OptikFormAyarlari'
import KurumVeDonemler from './pages/yonetim/KurumVeDonemler'
import IslemKayitlari from './pages/yonetim/IslemKayitlari'
import HataKayitlari from './pages/yonetim/HataKayitlari'
import Yedekleme from './pages/yonetim/Yedekleme'
import EkranTercihi from './pages/yonetim/EkranTercihi'
import KvkkAraclari from './pages/yonetim/KvkkAraclari'
import CopKutusu from './pages/CopKutusu'
import KvkkAydinlatma from './pages/KvkkAydinlatma'
import SistemRehberi from './pages/SistemRehberi'
import IslemGecmisi from './pages/IslemGecmisi'

/** Kök adres: giriş yapılmışsa rolüne göre ana sayfaya, yapılmamışsa giriş ekranına. */
function KokYonlendirme() {
  const { kullanici, yukleniyor } = useAuth()
  if (yukleniyor) return <YukleniyorEkrani />
  return <Navigate to={kullanici ? anaSayfaYolu(kullanici) : '/giris'} replace />
}

export default function App() {
  return (
    <Routes>
      <Route path="/" element={<KokYonlendirme />} />
      <Route path="/giris" element={<Giris />} />
      <Route path="/sifremi-unuttum" element={<SifremiUnuttum />} />
      <Route path="/sifre-degistir" element={<SifreDegistir />} />
      <Route path="/kvkk" element={<KvkkAydinlatma />} />

      {/* Sistem rehberi: giriş yapmış her kullanıcıya açık */}
      <Route element={<KorumaliRota />}>
        <Route path="/rehber" element={<SistemRehberi />} />
      </Route>

      {/* Ders verenler: ders panosu ve sınav girişi */}
      <Route element={<KorumaliRota roller={dersVerenRoller} />}>
        <Route path="/panom" element={<DersPanosu />} />
        <Route path="/cop-kutusu" element={<CopKutusu />} />
        <Route path="/dersler/:dersId/sinav/:tur/yeni" element={<SinavGirisi />} />
        <Route path="/dersler/:dersId/sinav/:tur" element={<SinavGirisi />} />
        <Route path="/dersler/:dersId/sinav/:tur/duzenle" element={<SinavGirisi />} />
      </Route>
      {/* Sonuçları görenler: eğitmen kendi dersini, bölüm başkanı bölümünü, dekanlık fakültesini salt okunur görür */}
      <Route element={<KorumaliRota roller={okuyucuRoller} />}>
        <Route path="/dersler/:dersId" element={<DersDetay />} />
        <Route path="/dersler/:dersId/sinav/:tur/analiz" element={<SinavAnalizi />} />
        <Route path="/dersler/:dersId/donem" element={<DonemDegerlendirme />} />
        <Route path="/dersler/:dersId/bologna" element={<BolognaBilgileri />} />
        <Route path="/dersler/:dersId/soru-bankasi" element={<SoruBankasi />} />
        <Route path="/dersler/:dersId/bilesen/:bilesenId" element={<BilesenNotGirisi />} />
        <Route path="/islem-gecmisi" element={<IslemGecmisi />} />
      </Route>
      <Route element={<KorumaliRota roller={birimRolleri} bolumIzleme />}>
        <Route path="/birim" element={<BirimPanosu />} />
        <Route path="/birim/rapor" element={<BirimRaporu />} />
        <Route path="/birim/bologna" element={<BolognaAktarim />} />
      </Route>
      {/* Yönetim paneli: her kademe yalnızca bir altının hesaplarını yönetir. Dönemler ve KVKK dekanlığa; notlandırma kuralları ve optik form bölüm başkanına;
          fakülteler ve teknik modüller bilgi işleme; işlem ve hata kayıtları ikisine açıktır */}
      <Route element={<KorumaliRota hesapYonetimi />}>
        <Route path="/yonetim" element={<YonetimDuzeni />}>
          <Route index element={<Navigate to="kullanicilar" replace />} />
          <Route path="sifre-sifirlama" element={<SifreSifirlama />} />
          <Route path="kullanicilar" element={<KullaniciIslemleri />} />
          <Route element={<KorumaliRota roller={['Admin', 'Dekanlik']} />}>
          <Route path="kurum" element={<KurumVeDonemler />} />
          <Route path="islem-kayitlari" element={<IslemKayitlari />} />
          <Route path="hata-kayitlari" element={<HataKayitlari />} />
          </Route>
          <Route element={<KorumaliRota roller={['BolumBaskani']} />}>
          <Route path="notlandirma" element={<NotlandirmaYonetmeligi />} />
          <Route path="optik-form" element={<OptikFormAyarlari />} />
          </Route>
          <Route element={<KorumaliRota dekanlikYonetimi />}>
          <Route path="kvkk" element={<KvkkAraclari />} />
          <Route path="ekran-tercihi" element={<EkranTercihi />} />
          </Route>
          <Route element={<KorumaliRota yonetici />}>
          <Route path="yapay-zeka" element={<YapayZekaAyarlari />} />
          <Route path="yedekleme" element={<Yedekleme />} />
          </Route>
        </Route>
      </Route>

      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  )
}
