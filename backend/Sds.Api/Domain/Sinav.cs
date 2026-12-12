namespace Sds.Api.Domain;

/// <summary>Bir dersin vize, final veya bütünleme sınavı. Her ders için her türden en fazla bir sınav vardır.</summary>
public class Sinav
{
    public int Id { get; set; }
    public int DersId { get; set; }
    public Ders Ders { get; set; } = null!;
    public SinavTuru Tur { get; set; }
    /// <summary>
    /// Bileşen sınavında (<see cref="SinavTuru.Bilesen"/>) değerlendirme planındaki bileşen; sınavın notu bu bileşenin notu olur.
    /// Ad, bileşen adının anlık görüntüsüdür (bileşen yeniden adlandırılınca güncellenir, silinse de sınavda kalır).
    /// </summary>
    public int? BilesenId { get; set; }
    public DegerlendirmeBileseni? Bilesen { get; set; }
    public string? BilesenAdi { get; set; }
    public SinavFormati Format { get; set; }
    public SinavDurumu Durum { get; set; } = SinavDurumu.Taslak;
    /// <summary>Sihirbazda en son tamamlanan adım (0-5)</summary>
    public int TamamlananAdim { get; set; }
    /// <summary>Sınav analiz raporunun bölüm başkanlığına gönderim durumu</summary>
    public RaporDurumu RaporDurumu { get; set; } = RaporDurumu.Taslak;
    public DateTime? RaporDurumTarihi { get; set; }
    public DateOnly? Tarih { get; set; }
    /// <summary>Toplam soru sayısı (karma sınavda test + klasik)</summary>
    public int SoruSayisi { get; set; }
    /// <summary>Karma sınavda klasik (açık uçlu) soru sayısı; klasik sorular test sorularından sonra numaralanır</summary>
    public int KlasikSoruSayisi { get; set; }
    /// <summary>Karma sınavda klasik soru notları yüklendi mi</summary>
    public bool KlasikNotlarYuklendi { get; set; }
    /// <summary>Optikten okunan (cevap anahtarlı) soru sayısı</summary>
    public int TestSoruSayisi => SoruSayisi - KlasikSoruSayisi;
    public decimal MaksimumPuan { get; set; } = 100;
    /// <summary>A, B, ... kitapçık sayısı (açık uçluda 1)</summary>
    public int KitapcikSayisi { get; set; } = 1;
    /// <summary>"Puanları dinamik dağıt": maksimum puan sorulara eşit bölünür</summary>
    public bool PuanlariDinamikDagit { get; set; } = true;
    /// <summary>İptal edilen sorularda birden fazla şık doğru kabul edilebilir</summary>
    public bool BirdenFazlaDogruKabul { get; set; }
    /// <summary>B, C... kitapçıklarının A kitapçığına göre soru eşleştirmesi kaydedildi mi (5. adım)</summary>
    public bool KitapcikEslestirmeKaydedildi { get; set; }
    /// <summary>Öğretim elemanının seçtiği, yüksek/orta/düşük başarı grubu başına örnek kâğıt sayısı (raporlarda kullanılır)</summary>
    public int OrnekKagitSayisi { get; set; } = 1;
    /// <summary>Resmi formdaki "Sınavın Değerlendirmesi" metni (dersin sorumlu veya yardımcı öğretim elemanı yazar / düzenler)</summary>
    public string? DegerlendirmeMetni { get; set; }
    /// <summary>Değerlendirme metnini son kaydeden (ad anlık görüntüsü) ve zamanı</summary>
    public string? DegerlendirmeYazan { get; set; }
    public DateTime? DegerlendirmeTarihi { get; set; }
    /// <summary>
    /// Kayıtlı metin yapay zekâ taslağından yazıldıysa taslağı üreten model ve çağrı kaydı (yönerge: kullanılan model ve sürümü
    /// kaydedilir). Öğretim elemanı taslağı düzenleyip kendisi kaydeder; metin elle yeniden yazılınca bu alanlar temizlenir.
    /// </summary>
    public string? DegerlendirmeYzModeli { get; set; }
    public long? DegerlendirmeYzCagriId { get; set; }
    public string? OptikDosyaAdi { get; set; }
    /// <summary>Optik dosyanın okunduğu şablon. Şablon sonradan silinse de adı <see cref="OptikSablonAdi"/>'nda kalır.</summary>
    public int? OptikSablonId { get; set; }
    public OptikSablon? OptikSablon { get; set; }
    public string? OptikSablonAdi { get; set; }
    /// <summary>Optik dosyanın okunduğu şablon sürümü (<see cref="OptikSablonSurumu"/>)</summary>
    public int? OptikSablonSurumNo { get; set; }
    /// <summary>
    /// Notlar hesaplandıktan sonra eşleştirme değiştirilmeye başlanınca o anki ham puanların anlık görüntüsü (JSON: sonuç no → ham puan,
    /// girmediyse null). Eşleştirme yeniden tamamlanırken karşılaştırılır; değişen notlar gerekçeyle geçmişe yazılır, görüntü silinir.
    /// </summary>
    public string? PuanlamaGoruntusu { get; set; }
    public string? SinifListesiDosyaAdi { get; set; }
    public int OlusturanKullaniciId { get; set; }
    public DateTime OlusturmaTarihi { get; set; } = DateTime.UtcNow;
    public DateTime GuncellemeTarihi { get; set; } = DateTime.UtcNow;
    /// <summary>Çöp kutusu: silinen sınav bu tarihten itibaren gizlenir, süre dolana kadar geri alınabilir</summary>
    public DateTime? SilinmeTarihi { get; set; }
    public string? SilenAdi { get; set; }

    public List<SinavSorusu> Sorular { get; set; } = [];
    public List<KitapcikSorusu> KitapcikSorulari { get; set; } = [];
    public List<SinavSonucu> Sonuclar { get; set; } = [];
    public List<OptikKaydi> OptikKayitlari { get; set; } = [];
    public List<SoruOgrenmeCiktisi> SoruOgrenmeCiktilari { get; set; } = [];
}

/// <summary>Sınavın soruları A kitapçığı sırasıyla tutulur; analizler bu sıraya göre yapılır.</summary>
public class SinavSorusu
{
    public int Id { get; set; }
    public int SinavId { get; set; }
    public Sinav Sinav { get; set; } = null!;
    /// <summary>A kitapçığındaki soru numarası (1'den başlar)</summary>
    public int SoruNo { get; set; }
    public decimal Puan { get; set; }
    /// <summary>İptal edilen soru: herkese tam puan verilir</summary>
    public bool Iptal { get; set; }
    /// <summary>Karma sınavda klasik (açık uçlu) soru: puanı not dosyasından gelir</summary>
    public bool Klasik { get; set; }
}

/// <summary>
/// Cevap anahtarı ve kitapçık soru eşleştirmesi. Her kitapçıktaki her soru için doğru şık(lar)
/// ve o sorunun A kitapçığındaki karşılığı tutulur.
/// </summary>
public class KitapcikSorusu
{
    public int Id { get; set; }
    public int SinavId { get; set; }
    public Sinav Sinav { get; set; } = null!;
    /// <summary>'A', 'B', ...</summary>
    public char Kitapcik { get; set; }
    /// <summary>Bu kitapçıktaki soru numarası</summary>
    public int SoruNo { get; set; }
    /// <summary>A kitapçığındaki karşılığı (A kitapçığı için SoruNo ile aynıdır)</summary>
    public int? AnaSoruNo { get; set; }
    /// <summary>Doğru şık(lar): "C" veya birden fazla doğru kabulünde "AC"</summary>
    public string DogruCevap { get; set; } = "";
    /// <summary>
    /// Şık eşlemesi (kitapçıklarda şıklar karıştırıldıysa): j. karakter, bu kitapçığın (A+j) şıkkının A kitapçığındaki karşılığıdır;
    /// ör. "CABDE": bu kitapçığın A şıkkı A kitapçığında C'dir. Boşsa şıklar A kitapçığıyla aynı sıradadır.
    /// Öğrenci cevapları analiz için A kitapçığı şıklarına çevrilir; puanlama kendi kitapçığının anahtarıyla yapılır.
    /// </summary>
    public string? SikEslemesi { get; set; }

    /// <summary>Bu kitapçıktaki şıkkın A kitapçığındaki karşılığı ('*' çoklu işaretleme ve eşlemesiz şık olduğu gibi kalır)</summary>
    public char AyaCevir(char sik) => SikEslemesi is { Length: 5 } e && sik is >= 'A' and <= 'E' ? e[sik - 'A'] : sik;
}

/// <summary>Sınıf listesindeki bir öğrencinin bu sınavdaki sonucu.</summary>
public class SinavSonucu
{
    public int Id { get; set; }
    public int SinavId { get; set; }
    public Sinav Sinav { get; set; } = null!;
    public int OgrenciId { get; set; }
    public Ogrenci Ogrenci { get; set; } = null!;
    public EslesmeDurumu Eslesme { get; set; }
    public char? Kitapcik { get; set; }
    /// <summary>Optik dosyadaki ham satır bilgileri (eşleştirme ve inceleme için)</summary>
    public string? OptikOgrenciNo { get; set; }
    public string? OptikAdSoyad { get; set; }
    /// <summary>Kitapçık sırasıyla işaretlenen şıklar, boşlar ' ' olarak</summary>
    public string? OptikCevaplar { get; set; }
    public int DogruSayisi { get; set; }
    public int YanlisSayisi { get; set; }
    public int BosSayisi { get; set; }
    /// <summary>Cevap anahtarından hesaplanan puan (açık uçluda soru puanları toplamı)</summary>
    public decimal HamPuan { get; set; }
    /// <summary>İtiraz vb. nedenle öğretim üyesinin elle girdiği puan; doluysa ham puanın yerine geçer</summary>
    public decimal? ManuelPuan { get; set; }

    public List<SoruCevabi> SoruCevaplari { get; set; } = [];
    public List<PuanEklemesi> Eklemeler { get; set; } = [];

    public bool SinavaGirdi => Eslesme is EslesmeDurumu.Otomatik or EslesmeDurumu.Manuel or EslesmeDurumu.NotDosyasindan;

    /// <summary>Düzeltilmiş puan = (manuel veya ham puan) + eklemeler, 0-100 aralığında</summary>
    public decimal DuzeltilmisPuan(decimal maksimum = 100) =>
        Math.Clamp((ManuelPuan ?? HamPuan) + Eklemeler.Sum(e => e.Puan), 0, maksimum);
}

/// <summary>Öğrencinin bir soruya verdiği cevap, A kitapçığı soru numarasına çevrilmiş olarak.</summary>
public class SoruCevabi
{
    public int Id { get; set; }
    public int SinavSonucuId { get; set; }
    public SinavSonucu SinavSonucu { get; set; } = null!;
    public int SoruNo { get; set; }
    /// <summary>İşaretlenen şık; boş bırakıldıysa null. Açık uçluda kullanılmaz.</summary>
    public char? VerilenCevap { get; set; }
    public bool? DogruMu { get; set; }
    public decimal Puan { get; set; }
}

public class PuanEklemesi
{
    public int Id { get; set; }
    public int SinavSonucuId { get; set; }
    public SinavSonucu SinavSonucu { get; set; } = null!;
    public PuanEklemeTuru Tur { get; set; }
    public decimal Puan { get; set; }
    public string? Aciklama { get; set; }
    public DateTime Tarih { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Yüklenen optik dosyanın bir satırı (öğrenci kağıdı veya cevap anahtarı kağıdı).
/// 2. adımda "Optikten seç", 3. adımda sınıf listesiyle eşleştirme bu kayıtlar üzerinden yapılır.
/// </summary>
public class OptikKaydi
{
    public int Id { get; set; }
    public int SinavId { get; set; }
    public Sinav Sinav { get; set; } = null!;
    public int SatirNo { get; set; }
    public string OgrenciNo { get; set; } = "";
    public string AdSoyad { get; set; } = "";
    public char? Kitapcik { get; set; }
    public char? SinavTuruKodu { get; set; }
    /// <summary>Kitapçık sırasıyla işaretlenen şıklar; boş ' ', çoklu işaretleme '*'</summary>
    public string Cevaplar { get; set; } = "";
    public bool CevapAnahtariMi { get; set; }
    public OptikKayitDurumu Durum { get; set; } = OptikKayitDurumu.Bekliyor;
    /// <summary>Eşleştiği sınıf listesi öğrencisinin sonucu</summary>
    public int? SinavSonucuId { get; set; }
}

/// <summary>Öğrenme çıktısı - soru ilişkilendirmesi (5. adımdaki işaretleme matrisi).</summary>
public class SoruOgrenmeCiktisi
{
    public int SinavId { get; set; }
    public Sinav Sinav { get; set; } = null!;
    public int OgrenmeCiktisiId { get; set; }
    public OgrenmeCiktisi OgrenmeCiktisi { get; set; } = null!;
    /// <summary>A kitapçığı soru numarası</summary>
    public int SoruNo { get; set; }
    /// <summary>Birincil: sorunun asıl ölçtüğü çıktı (her soruda bir tane); ikincil: dolaylı ölçtüğü çıktılar</summary>
    public CiktiDuzeyi Duzey { get; set; } = CiktiDuzeyi.Birincil;
    /// <summary>Soru puanının bu çıktıya düşen payı (%). Bir sorunun payları toplamı 100'dür; böylece çift sayım olmaz.</summary>
    public decimal Pay { get; set; } = 100;
    /// <summary>İlişkinin kısa gerekçesi (yapay zekâ önerisinden geldiyse onun gerekçesi; öğretim elemanı düzenleyebilir)</summary>
    public string? Gerekce { get; set; }
    /// <summary>İlişki yapay zekâ önerisinden kabul edildi mi</summary>
    public bool YzOnerisi { get; set; }
}

public enum CiktiDuzeyi
{
    Birincil = 1,
    Ikincil = 2,
}
