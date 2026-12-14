using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Controllers.Yonetim;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;
using Sds.Api.Dosyalar;

namespace Sds.Api.Controllers;

public record SinavBilgisi(
    int Id, int DersId, string Tur, string Format, string Durum, int TamamlananAdim,
    int SoruSayisi, decimal MaksimumPuan, int KitapcikSayisi, bool PuanlariDinamikDagit, bool BirdenFazlaDogruKabul,
    string? OptikDosyaAdi, string? SinifListesiDosyaAdi, int SinifMevcudu, int OptikKagitSayisi, List<string> Uyarilar,
    int? OptikSablonId = null, string? OptikSablonAdi = null, int KlasikSoruSayisi = 0, bool KlasikNotlarYuklendi = false,
    string Yol = "", string Ad = "", int? BilesenId = null, int? OptikSablonSurumNo = null, DateOnly? Tarih = null);

public record SinavTarihiKaydi(DateOnly? Tarih);

/// <summary>Iptal: soru iptal edildi, herkese tam puan verilir (SoruNo A kitapçığına göredir).</summary>
public record SoruPuani(int SoruNo, decimal Puan, bool Iptal = false);
public record KitapcikCevaplari(char Kitapcik, List<string> Cevaplar);
public record OptikSecenegi(int Id, string Etiket, char? Kitapcik, string Cevaplar, bool CevapAnahtariMi);

/// <summary>Onaylanmış soru metni ve seçenekleri (A kitapçığı numarasıyla).</summary>
public record SoruMetniKaydi(int SoruNo, string Metin, List<SecenekOnerisi>? Secenekler);

public record CevapAnahtari(
    int SoruSayisi, decimal MaksimumPuan, int KitapcikSayisi, bool PuanlariDinamikDagit, bool BirdenFazlaDogruKabul,
    List<SoruPuani> Sorular, List<KitapcikCevaplari> Kitapciklar, List<OptikSecenegi> OptikSecenekleri,
    List<SoruMetniKaydi>? SoruMetinleri = null);

/// <summary>
/// SoruMetinleri verilirse test sorularının metinleri bununla değiştirilir (null: mevcutlar korunur). YzOneriCagriId, anahtarın
/// yapay zekâ önerisinden aktarıldığını belirtir; işlem kaydına önerinin kaç soruda değiştirildiği yazılır.
/// Eslestirme: B, C… kitapçıklarının A ile soru ve şık eşleştirmesi (null: mevcut korunur; eksik numaralar sonra tamamlanabilir).
/// EslestirmeCagrilari: eşleştirmenin dayandığı yapay zekâ önerileri.
/// </summary>
public record CevapAnahtariKaydi(
    int SoruSayisi, decimal MaksimumPuan, int KitapcikSayisi, bool PuanlariDinamikDagit, bool BirdenFazlaDogruKabul,
    List<SoruPuani> Sorular, List<KitapcikCevaplari> Kitapciklar,
    List<SoruMetniKaydi>? SoruMetinleri = null, long? YzOneriCagriId = null, string? Gerekce = null,
    List<KitapcikSiralamasi>? Eslestirme = null, List<long>? EslestirmeCagrilari = null);

/// <summary>
/// Sınav girişi sihirbazı: 1. adım dosya yükleme, 2. adım cevap anahtarı. Sınav bilgisini bölüm başkanı ve dekanlık da
/// okur (analiz sayfası için); giriş işlemleri yalnızca dersin eğitmenine aittir.
/// </summary>
[ApiController]
[Authorize(Policy = Yetki.Okuyucu)]
public class SinavlarController(SdsDbContext db) : ControllerBase
{
    private const string Siklar = "ABCDE";

    /// <summary>tur: "vize", "final", "butunleme" veya bileşen sınavı için "bilesen-{bileşen no}" (<see cref="SinavAnahtari"/>).</summary>
    [HttpGet("api/dersler/{dersId:int}/sinavlar/{tur}")]
    public async Task<ActionResult<SinavBilgisi>> Getir(int dersId, string tur)
    {
        if (SinavAnahtari.Coz(tur) is not { } anahtar) return NotFound(new { mesaj = "Geçersiz sınav türü." });
        var gorulebilir = await db.GorulebilirDerslerAsync(User.KullaniciId());
        if (!await gorulebilir.AnyAsync(d => d.Id == dersId)) return NotFound(new { mesaj = "Ders bulunamadı veya bu derse erişim yetkiniz yok." });

        var sinav = await SinavBul(dersId, anahtar);
        return sinav is null ? NotFound(new { mesaj = "Bu sınav için henüz giriş yapılmamış." }) : await Bilgi(sinav, []);
    }

    private Task<Sinav?> SinavBul(int dersId, (SinavTuru Tur, int? BilesenId) anahtar) => anahtar.BilesenId is { } bid
        ? db.Sinavlar.FirstOrDefaultAsync(s => s.DersId == dersId && s.BilesenId == bid)
        : db.Sinavlar.FirstOrDefaultAsync(s => s.DersId == dersId && s.Tur == anahtar.Tur && s.BilesenId == null);

    /// <summary>
    /// 1. adım: optik dosyası ve sınıf listesi (en fazla iki şube listesi) yüklenir. Sınav yoksa oluşturulur,
    /// taslak hâldeyse dosyalar değiştirilir (girilmiş cevap anahtarı korunur).
    /// </summary>
    [HttpPost("api/dersler/{dersId:int}/sinavlar/{tur}/dosyalar")]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    [RequestSizeLimit(3 * DosyalarController.EnBuyukBoyut)]
    [Islem(IslemKategorisi.Sinav, "Sınav dosyaları yüklendi", IslemHedefi.DersSinavi)]
    public async Task<ActionResult<SinavBilgisi>> DosyalariYukle(
        int dersId, string tur, [FromForm] SinavFormati format, IFormFile? optik, [FromForm] List<IFormFile>? sinifListeleri,
        [FromForm] int? optikSablonId, [FromForm] DateOnly? tarih = null)
    {
        if (SinavAnahtari.Coz(tur) is not { } anahtar) return NotFound(new { mesaj = "Geçersiz sınav türü." });
        var sinavTuru = anahtar.Tur;
        if (!await DersErisimiVar(dersId)) return NotFound(new { mesaj = "Ders bulunamadı veya bu derse erişim yetkiniz yok." });
        // Bileşen sınavı: bileşen bu dersin planında, notu sınav dışından gelen bir bileşen olmalı ve Excel'den notu girilmemiş olmalı
        DegerlendirmeBileseni? bilesen = null;
        if (anahtar.BilesenId is { } bid)
        {
            bilesen = await db.DegerlendirmeBilesenleri.FirstOrDefaultAsync(b => b.Id == bid && b.DersId == dersId);
            if (bilesen is null) return NotFound(new { mesaj = "Değerlendirme planında bu bileşen bulunamadı." });
            if (bilesen.SinavBileseni) return BadRequest(new { mesaj = "Vize ve final için sınav girişi kendi kartından yapılır." });
            if (bilesen.Tur == BilesenTuru.Bonus) return BadRequest(new { mesaj = "Bonus (ek puan) için sınav girişi yapılmaz; ek puanlar not ekranından girilir." });
            var notSayisi = await db.BilesenNotlari.CountAsync(n => n.BilesenId == bid);
            if (notSayisi > 0 && !await db.Sinavlar.AnyAsync(s => s.BilesenId == bid))
                return Conflict(new { mesaj = $"{bilesen.Ad} için Excel'den {notSayisi} not girilmiş. Sınav girişi yapmak için önce bu notları silin; ikisi birlikte kullanılamaz." });
        }
        if (!Enum.IsDefined(format)) return BadRequest(new { mesaj = "Geçersiz sınav formatı." });
        if (tarih is { } gun && await TarihHatasiAsync(dersId, gun) is { } tarihHatasi) return BadRequest(new { mesaj = tarihHatasi });
        // Çoktan seçmeli ve karma sınavda optik dosyası okunur; açık uçluda yalnızca sınıf listesi
        var coktanSecmeli = format != SinavFormati.AcikUclu;
        // Açık uçlu sınavda yalnızca sınıf listesi yüklenir
        if (coktanSecmeli && (optik is null || optik.Length == 0)) return BadRequest(new { mesaj = "Optik okuyucu dosyası (.txt) yüklenmedi." });
        if (sinifListeleri is null || sinifListeleri.Count == 0) return BadRequest(new { mesaj = "Sınıf listesi (.xlsx) yüklenmedi." });
        if (sinifListeleri.Count > 2) return BadRequest(new { mesaj = "En fazla iki sınıf listesi yüklenebilir." });

        var sinav = await SinavBul(dersId, anahtar);
        if (sinav is not null && sinav.Format != format)
            return Conflict(new { mesaj = $"Bu sınav için {(sinav.Format switch { SinavFormati.AcikUclu => "açık uçlu", SinavFormati.Karma => "karma", _ => "çoktan seçmeli" })} bir giriş başlatılmış." });

        // Optik dosya, öğretim üyesinin seçtiği şablonla (seçmediyse varsayılanla) okunur
        var birim = await db.Dersler.Where(d => d.Id == dersId).Select(d => new { d.BolumId, d.Bolum.FakulteId }).FirstAsync();
        var sablon = coktanSecmeli ? await OptikSablonlarController.SablonGetir(db, optikSablonId, birim.BolumId, birim.FakulteId) : null;
        if (coktanSecmeli && sablon is null) return BadRequest(new { mesaj = "Seçilen optik şablon bulunamadı." });

        // Dosyaları oku
        OptikOkumaSonucu? optikSonuc = null;
        var ogrenciler = new Dictionary<string, SinifListesiOgrencisi>();
        var uyarilar = new List<string>();
        try
        {
            if (coktanSecmeli)
            {
                using var ms = new MemoryStream();
                await optik!.CopyToAsync(ms);
                optikSonuc = OptikOkuyucu.Oku(ms.ToArray(), sablon!.Alanlar);
                uyarilar.AddRange(optikSonuc.Uyarilar);
            }

            foreach (var liste in sinifListeleri)
            {
                using var akis = liste.OpenReadStream();
                var s = ExcelOkuyucu.SinifListesiOku(akis);
                uyarilar.AddRange(s.Uyarilar);
                foreach (var o in s.Ogrenciler)
                    if (!ogrenciler.TryAdd(o.OgrenciNo, o))
                        uyarilar.Add($"{o.OgrenciNo} numaralı öğrenci birden fazla listede geçiyor; bir kez alındı.");
            }
        }
        catch (DosyaOkumaHatasi e)
        {
            return BadRequest(new { mesaj = e.Message });
        }

        // Optik formdaki sınav türü kodu (1 vize, 2 final, 3 bütünleme) bileşen sınavlarında denetlenmez
        var beklenenTurKodu = sinavTuru switch { SinavTuru.Vize => '1', SinavTuru.Final => '2', _ => '3' };
        var farkliTur = optikSonuc?.Ogrenciler.Count(o => o.SinavTuru is { } t && t != beklenenTurKodu) ?? 0;
        if (bilesen is null && optikSonuc is not null && farkliTur > optikSonuc.Ogrenciler.Count() / 2)
            uyarilar.Add($"Optik dosyasındaki kâğıtların çoğunda sınav türü {beklenenTurKodu} değil; doğru dosyayı yüklediğinizden emin olun.");

        // Tüm değişiklikler tek SaveChanges ile atomik olarak kaydedilir
        if (sinav is null)
        {
            sinav = new Sinav
            {
                DersId = dersId, Tur = sinavTuru, Format = format, OlusturanKullaniciId = User.KullaniciId(),
                BilesenId = bilesen?.Id, BilesenAdi = bilesen?.Ad,
            };
            db.Sinavlar.Add(sinav);
        }
        else
        {
            // Eski yükleme: sonuçlar ve optik kayıtları silinir, cevap anahtarı korunur
            db.OptikKayitlari.RemoveRange(await db.OptikKayitlari.Where(o => o.SinavId == sinav.Id).ToListAsync());
            db.SinavSonuclari.RemoveRange(await db.SinavSonuclari.Where(c => c.SinavId == sinav.Id)
                .Include(c => c.SoruCevaplari).Include(c => c.Eklemeler).ToListAsync());
        }

        if (tarih is not null) sinav.Tarih = tarih;
        sinav.OptikDosyaAdi = optik?.FileName;
        sinav.OptikSablonId = sablon?.Id;
        sinav.OptikSablonAdi = sablon?.Ad;
        // Şablonun okunduğu sürüm saklanır (şablon sonradan değişse de hangi konumlarla okunduğu bilinir)
        sinav.OptikSablonSurumNo = sablon is null ? null
            : (await SurumKaydi.OptikSablonAsync(db, sablon, (await db.Kullanicilar.FindAsync(User.KullaniciId()))?.TamAd ?? "")).SurumNo;
        sinav.SinifListesiDosyaAdi = string.Join("; ", sinifListeleri.Select(l => l.FileName));
        // Yeni dosyalar eşleştirmeyi ve notları sıfırlar; tamamlanmış sınav yeniden taslağa döner
        sinav.TamamlananAdim = 1;
        sinav.Durum = SinavDurumu.Taslak;
        sinav.KlasikNotlarYuklendi = false; // sonuçlar yeniden oluşturulduğu için klasik notlar da yeniden yüklenir
        sinav.PuanlamaGoruntusu = null;      // yeni dosyalar yeni bir giriştir; eski puanlarla karşılaştırılmaz
        sinav.GuncellemeTarihi = DateTime.UtcNow;
        if (sinav.SoruSayisi == 0 && optikSonuc is not null) sinav.SoruSayisi = optikSonuc.TahminiSoruSayisi;
        if (optikSonuc is not null && (sinav.Id == 0 || !await db.KitapcikSorulari.AnyAsync(k => k.SinavId == sinav.Id)))
        {
            var enBuyuk = optikSonuc.Ogrenciler.Where(o => o.Kitapcik is >= 'A' and <= 'E').Select(o => o.Kitapcik!.Value).DefaultIfEmpty('A').Max();
            sinav.KitapcikSayisi = enBuyuk - 'A' + 1;
        }

        // Öğrenciler: numara ortak anahtardır, ad soyad son listeye göre güncellenir
        var numaralar = ogrenciler.Keys.ToList();
        var mevcut = await db.Ogrenciler.Where(o => numaralar.Contains(o.OgrenciNo)).ToDictionaryAsync(o => o.OgrenciNo);
        foreach (var o in ogrenciler.Values)
        {
            if (!mevcut.TryGetValue(o.OgrenciNo, out var ogr))
            {
                ogr = new Ogrenci { OgrenciNo = o.OgrenciNo };
                db.Ogrenciler.Add(ogr);
                mevcut[o.OgrenciNo] = ogr;
            }
            if (o.AdSoyad.Length > 0) ogr.AdSoyad = o.AdSoyad;
            sinav.Sonuclar.Add(new SinavSonucu { Ogrenci = ogr, Eslesme = EslesmeDurumu.Bekliyor });
        }

        foreach (var s in optikSonuc?.Satirlar ?? [])
        {
            sinav.OptikKayitlari.Add(new OptikKaydi
            {
                SatirNo = s.SatirNo, OgrenciNo = s.OgrenciNo, AdSoyad = s.AdSoyad, Kitapcik = s.Kitapcik,
                SinavTuruKodu = s.SinavTuru, Cevaplar = s.Cevaplar, CevapAnahtariMi = s.CevapAnahtariMi,
            });
        }

        await db.SaveChangesAsync();
        return await Bilgi(sinav, uyarilar);
    }

    /// <summary>Sınavın yapıldığı gün sonradan düzeltilir (notlara dokunmaz). Raporlarda bu tarih yer alır.</summary>
    [HttpPut("api/sinavlar/{id:int}/tarih")]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    [Islem(IslemKategorisi.Sinav, "Sınav tarihi kaydedildi", IslemHedefi.Sinav)]
    public async Task<ActionResult<SinavBilgisi>> TarihKaydet(int id, SinavTarihiKaydi istek)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı veya erişim yetkiniz yok." });
        if (istek.Tarih is not { } tarih) return BadRequest(new { mesaj = "Sınav tarihini girin." });
        if (await TarihHatasiAsync(sinav.DersId, tarih) is { } hata) return BadRequest(new { mesaj = hata });
        var eski = sinav.Tarih;
        sinav.Tarih = tarih;
        sinav.GuncellemeTarihi = DateTime.UtcNow;
        await db.SaveChangesAsync();
        HttpContext.IslemAyrintisi($"{eski?.ToString("dd.MM.yyyy") ?? "girilmemiş"} → {tarih:dd.MM.yyyy}");
        return await Bilgi(sinav, []);
    }

    private async Task<string?> TarihHatasiAsync(int dersId, DateOnly tarih) =>
        SinavTarihi.Hata(await db.Dersler.Where(d => d.Id == dersId).Select(d => d.AkademikYil).FirstAsync(), tarih, DateOnly.FromDateTime(DateTime.Now));

    /// <summary>2. adım verileri: mevcut cevap anahtarı ve "Optikten seç" seçenekleri.</summary>
    [HttpGet("api/sinavlar/{id:int}/cevap-anahtari")]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    public async Task<ActionResult<CevapAnahtari>> CevapAnahtariGetir(int id)
    {
        var sinav = await ErisilebilirSinav(id);
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });

        // Karma sınavda cevap anahtarı yalnızca test sorularını kapsar; klasik sorular ayrı ayarlanır
        var sorular = await db.SinavSorulari.Where(s => s.SinavId == id && !s.Klasik).OrderBy(s => s.SoruNo).ToListAsync();
        var kitapcikSorulari = await db.KitapcikSorulari.Where(k => k.SinavId == id).ToListAsync();
        var n = sinav.TestSoruSayisi;
        var testMaksimum = sinav.KlasikSoruSayisi > 0 ? sorular.Sum(s => s.Puan) : sinav.MaksimumPuan;

        var puanlar = sorular.Count == n
            ? sorular.Select(s => new SoruPuani(s.SoruNo, s.Puan, s.Iptal)).ToList()
            : PuanDagitimi.EsitDagit(testMaksimum, n).Select((p, i) => new SoruPuani(i + 1, p)).ToList();

        var kitapciklar = Enumerable.Range(0, sinav.KitapcikSayisi).Select(i =>
        {
            var harf = (char)('A' + i);
            var cevaplar = Enumerable.Range(1, n)
                .Select(no => kitapcikSorulari.FirstOrDefault(k => k.Kitapcik == harf && k.SoruNo == no)?.DogruCevap ?? "")
                .ToList();
            return new KitapcikCevaplari(harf, cevaplar);
        }).ToList();

        var kayitlar = await db.OptikKayitlari.Where(o => o.SinavId == id)
            .OrderByDescending(o => o.CevapAnahtariMi).ThenBy(o => o.SatirNo).ToListAsync();
        var turAdi = SinavAnahtari.Ad(sinav);
        var secenekler = kayitlar.Select(o => new OptikSecenegi(
            o.Id,
            o.CevapAnahtariMi
                ? $"({o.Kitapcik} Kitapçık) {o.AdSoyad}"
                : $"{(o.OgrenciNo.Length > 0 ? o.OgrenciNo : "Numarasız")} - {o.AdSoyad} ({(o.Kitapcik is null ? "Kitapçık boş" : $"{o.Kitapcik} Kitapçık")} - {turAdi})",
            o.Kitapcik, o.Cevaplar, o.CevapAnahtariMi)).ToList();

        var metinler = (await db.SoruMetinleri.AsNoTracking().Where(m => m.SinavId == id).OrderBy(m => m.SoruNo).ToListAsync())
            .Select(m => new SoruMetniKaydi(m.SoruNo, m.Metin, m.SeceneklerJson is null ? null : JsonSerializer.Deserialize<List<SecenekOnerisi>>(m.SeceneklerJson, JsonAyari)))
            .ToList();
        return new CevapAnahtari(n, testMaksimum, sinav.KitapcikSayisi, sinav.PuanlariDinamikDagit,
            sinav.BirdenFazlaDogruKabul, puanlar, kitapciklar, secenekler, metinler);
    }

    [HttpPut("api/sinavlar/{id:int}/cevap-anahtari")]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    [Islem(IslemKategorisi.Sinav, "Cevap anahtarı kaydedildi", IslemHedefi.Sinav)]
    public async Task<ActionResult<SinavBilgisi>> CevapAnahtariKaydet(int id, CevapAnahtariKaydi istek)
    {
        var sinav = await ErisilebilirSinav(id);
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        if (sinav.TamamlananAdim < 1) return BadRequest(new { mesaj = "Önce dosyaları yükleyin." });
        if (CevapAnahtariniDogrula(istek) is { } hata) return BadRequest(new { mesaj = hata });

        var n = istek.SoruSayisi;
        var puanlar = istek.PuanlariDinamikDagit
            ? PuanDagitimi.EsitDagit(istek.MaksimumPuan, n)
            : istek.Sorular.OrderBy(s => s.SoruNo).Select(s => s.Puan).ToArray();
        var iptaller = IptalSorular(istek);
        if (EslestirmeHatasi(istek, iptaller, sinav.TamamlananAdim) is { } eslestirmeHatasi) return BadRequest(new { mesaj = eslestirmeHatasi });

        var oncekiAnahtar = AnahtarOzeti(await db.SinavSorulari.AsNoTracking().Where(s => s.SinavId == id).ToListAsync(),
            await db.KitapcikSorulari.AsNoTracking().Where(k => k.SinavId == id).ToListAsync());
        var eskiEslestirme = await db.KitapcikSorulari.Where(k => k.SinavId == id && k.Kitapcik != 'A')
            .ToDictionaryAsync(k => (k.Kitapcik, k.SoruNo), k => (k.AnaSoruNo, k.SikEslemesi));
        var soruSayisiDegisti = sinav.TestSoruSayisi != n;

        // Karma sınav: klasik sorular korunur; test soru sayısı değişirse T+1… olarak yeniden numaralanır ve notları sıfırlanır
        var klasikler = await db.SinavSorulari.Where(s => s.SinavId == id && s.Klasik).OrderBy(s => s.SoruNo).ToListAsync();
        if (klasikler.Count > 0 && soruSayisiDegisti)
        {
            var eskiNolar = klasikler.Select(k => k.SoruNo).ToList();
            db.SoruCevaplari.RemoveRange(await db.SoruCevaplari.Where(c => c.SinavSonucu.SinavId == id && eskiNolar.Contains(c.SoruNo)).ToListAsync());
            db.SoruOgrenmeCiktilari.RemoveRange(await db.SoruOgrenmeCiktilari.Where(c => c.SinavId == id && eskiNolar.Contains(c.SoruNo)).ToListAsync());
            sinav.KlasikNotlarYuklendi = false;
        }
        db.SinavSorulari.RemoveRange(await db.SinavSorulari.Where(s => s.SinavId == id).ToListAsync());
        db.KitapcikSorulari.RemoveRange(await db.KitapcikSorulari.Where(k => k.SinavId == id).ToListAsync());

        var yeniSorular = new List<SinavSorusu>();
        var yeniAnahtar = new List<KitapcikSorusu>();
        for (var i = 0; i < n; i++)
            yeniSorular.Add(new SinavSorusu { SinavId = id, SoruNo = i + 1, Puan = puanlar[i], Iptal = iptaller.Contains(i + 1) });
        for (var i = 0; i < klasikler.Count; i++)
            yeniSorular.Add(new SinavSorusu { SinavId = id, SoruNo = n + i + 1, Puan = klasikler[i].Puan, Klasik = true });

        foreach (var k in istek.Kitapciklar)
        {
            var gelen = k.Kitapcik == 'A' ? null : istek.Eslestirme?.FirstOrDefault(e => e.Kitapcik == k.Kitapcik);
            for (var i = 0; i < n; i++)
            {
                var no = i + 1;
                yeniAnahtar.Add(new KitapcikSorusu
                {
                    SinavId = id, Kitapcik = k.Kitapcik, SoruNo = no,
                    DogruCevap = new string(k.Cevaplar[i].ToUpperInvariant().Distinct().Order().ToArray()),
                    // A kitapçığı esastır; eşleştirme gönderilmediyse mevcut olan korunur (soru sayısı değişmediyse)
                    AnaSoruNo = k.Kitapcik == 'A' ? no : gelen is not null ? gelen.AnaSoruNolari[i] : soruSayisiDegisti ? null : eskiEslestirme.GetValueOrDefault((k.Kitapcik, no)).AnaSoruNo,
                    SikEslemesi = gelen is not null ? OgrenmeCiktilariController.SikEslemesiNormal(gelen.SikEslemeleri?.ElementAtOrDefault(i))
                        : k.Kitapcik == 'A' || soruSayisiDegisti ? null : eskiEslestirme.GetValueOrDefault((k.Kitapcik, no)).SikEslemesi,
                });
            }
        }

        // Notlar hesaplanmışsa (eşleştirme tamamlandıysa) yeni anahtarın notları nasıl değiştireceği kaydetmeden hesaplanır.
        // Notu değişen öğrenci varsa gerekçe zorunludur (yönerge: her değişiklikte eski/yeni değer, kullanıcı, tarih ve gerekçe saklanır).
        List<SoruPuanFarkiSatiri> notFarklari = [];
        if (sinav.TamamlananAdim >= 3 && sinav.Format != SinavFormati.AcikUclu)
        {
            var mevcutSonuclar = await db.SinavSonuclari.AsNoTracking().Include(s => s.Ogrenci).Include(s => s.SoruCevaplari)
                .Where(s => s.SinavId == id).ToListAsync();
            var onizleme = PuanlamaOnizlemesi.Hesapla(istek.KitapcikSayisi, yeniAnahtar, yeniSorular, mevcutSonuclar, klasikler.Count > 0 && soruSayisiDegisti);
            notFarklari = SoruPuanDegisikligi.ToplamFarklari(mevcutSonuclar.Where(s => onizleme.ContainsKey(s.Id)).Select(s =>
                (s, s.SinavaGirdi ? s.HamPuan : (decimal?)null, onizleme[s.Id].YeniHam, onizleme[s.Id].DegisenSorular.Select(q => $"S{q}").ToList())));
            if (notFarklari.Count > 0 && NotGecmisi.GerekceHatasi(istek.Gerekce) is not null)
                return Conflict(new NotDosyasiOnayi(
                    $"Cevap anahtarındaki değişiklik {notFarklari.Count} öğrencinin ham puanını değiştiriyor. Değişikliğin gerekçesini yazın; " +
                    "her öğrencinin eski ve yeni puanı not geçmişine kaydedilir.", true, notFarklari));
        }
        db.SinavSorulari.AddRange(yeniSorular);
        db.KitapcikSorulari.AddRange(yeniAnahtar);

        await SoruMetinleriniYazAsync(id, n, istek);

        sinav.SoruSayisi = n + klasikler.Count;
        sinav.MaksimumPuan = istek.MaksimumPuan + klasikler.Sum(k => k.Puan);
        sinav.KitapcikSayisi = istek.KitapcikSayisi;
        sinav.PuanlariDinamikDagit = istek.PuanlariDinamikDagit;
        sinav.BirdenFazlaDogruKabul = istek.BirdenFazlaDogruKabul;
        sinav.KitapcikEslestirmeKaydedildi = istek.KitapcikSayisi == 1 ||
            (yeniAnahtar.All(k => k.AnaSoruNo is not null) && (istek.Eslestirme is not null || sinav.KitapcikEslestirmeKaydedildi));
        await EslestirmeIziAsync(id, istek, yeniAnahtar);
        sinav.TamamlananAdim = Math.Max(sinav.TamamlananAdim, 2);
        sinav.GuncellemeTarihi = DateTime.UtcNow;
        await db.SaveChangesAsync();

        // Eşleştirme yapılmışsa anahtar değişikliği puanlara hemen yansır
        if (sinav.TamamlananAdim >= 3)
        {
            await SinavPuanlama.YenidenHesaplaAsync(db, sinav);
            if (notFarklari.Count > 0)
            {
                var gecmis = await NotGecmisi.SinavIcinAsync(db, User, sinav, istek.Gerekce!);
                var sonuclar = await db.SinavSonuclari.Include(s => s.Ogrenci).Where(s => s.SinavId == id).ToListAsync();
                foreach (var f in notFarklari)
                    if (sonuclar.FirstOrDefault(s => s.Id == f.SonucId) is { } s)
                        gecmis.Ekle(s.Ogrenci, NotDegisiklikTuru.CevapAnahtari, f.EskiToplam, s.SinavaGirdi ? s.HamPuan : null);
                HttpContext.IslemAyrintisiEkle($"{notFarklari.Count} öğrencinin ham puanı değişti; Gerekçe: {istek.Gerekce!.Trim()}");
            }
            await db.SaveChangesAsync();
        }

        // Cevap anahtarı sürümü: içerik değiştiyse tamamı saklanır (yönerge: cevap anahtarları sürümlenir)
        var kaydeden = await db.Kullanicilar.FindAsync(User.KullaniciId());
        if (await SurumKaydi.CevapAnahtariAsync(db, sinav, SurumKaydi.Goruntu(sinav, yeniSorular, yeniAnahtar), kaydeden?.Id, kaydeden?.TamAd ?? "", istek.Gerekce) is { } surumNo)
        {
            await db.SaveChangesAsync();
            HttpContext.IslemAyrintisiEkle($"Anahtar sürümü {surumNo}");
        }
        HttpContext.IslemDegisimi(oncekiAnahtar, AnahtarOzeti(yeniSorular, yeniAnahtar));

        return await Bilgi(sinav, []);
    }

    /// <summary>
    /// İşlem kaydı için cevap anahtarının özeti: kitapçık başına doğru cevaplar, soru puanları ve iptaller
    /// (ör. "A: CDBAE…; Puan: her soru 4; İptal: S3"). Anahtar yoksa null.
    /// </summary>
    public static string? AnahtarOzeti(IReadOnlyCollection<SinavSorusu> sorular, IReadOnlyCollection<KitapcikSorusu> anahtar)
    {
        var test = sorular.Where(s => !s.Klasik).OrderBy(s => s.SoruNo).ToList();
        if (test.Count == 0 && anahtar.Count == 0) return null;
        var parcalar = anahtar.GroupBy(k => k.Kitapcik).OrderBy(g => g.Key)
            .Select(g => $"{g.Key}: " + string.Join(" ", g.OrderBy(k => k.SoruNo).Select(k => k.DogruCevap == "" ? "-" : k.DogruCevap)))
            .ToList();
        var puanlar = test.Select(s => s.Puan).Distinct().ToList();
        if (test.Count > 0)
            parcalar.Add(puanlar.Count == 1 ? $"Puan: her soru {puanlar[0]:0.##}" : "Puan: " + string.Join(" ", test.Select(s => $"S{s.SoruNo}={s.Puan:0.##}")));
        var iptal = test.Where(s => s.Iptal).Select(s => $"S{s.SoruNo}").ToList();
        if (iptal.Count > 0) parcalar.Add("İptal: " + string.Join(", ", iptal));
        return string.Join("; ", parcalar);
    }

    /// <summary>Cevap anahtarının sürüm geçmişi (en yeni önce); her sürümde önceki sürüme göre değişenler ve anahtarın tamamı.</summary>
    [HttpGet("api/sinavlar/{id:int}/cevap-anahtari/surumler")]
    public async Task<ActionResult<List<CevapAnahtariSurumBilgisi>>> AnahtarSurumleri(int id)
    {
        if (await db.GorulebilirSinavAsync(id, User.KullaniciId()) is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        var surumler = await db.CevapAnahtariSurumleri.AsNoTracking().Where(s => s.SinavId == id).OrderByDescending(s => s.SurumNo).ToListAsync();
        return surumler.Select(s => new CevapAnahtariSurumBilgisi(s.SurumNo, DateTime.SpecifyKind(s.Tarih, DateTimeKind.Utc), s.KaydedenAdi, s.Gerekce, s.Ozet,
            SurumKaydi.AnahtarCoz(s.AnahtarJson))).ToList();
    }

    /// <summary>
    /// Soru metinleri: istekte varsa test soruları için baştan yazılır; yoksa yalnızca soru sayısının dışında kalanlar silinir.
    /// Anahtar yapay zekâ önerisinden geldiyse önerinin kaç cevabının değiştirildiği işlem kaydına yazılır.
    /// </summary>
    private async Task SoruMetinleriniYazAsync(int id, int n, CevapAnahtariKaydi istek)
    {
        var mevcut = await db.SoruMetinleri.Where(m => m.SinavId == id).ToListAsync();
        if (istek.SoruMetinleri is { } metinler)
        {
            db.SoruMetinleri.RemoveRange(mevcut);
            foreach (var m in metinler.Where(m => m.SoruNo >= 1 && m.SoruNo <= n && !string.IsNullOrWhiteSpace(m.Metin)).DistinctBy(m => m.SoruNo))
                db.SoruMetinleri.Add(new SoruMetni
                {
                    SinavId = id, SoruNo = m.SoruNo, Metin = m.Metin.Trim()[..Math.Min(m.Metin.Trim().Length, 4000)],
                    SeceneklerJson = m.Secenekler is { Count: > 0 } s ? JsonSerializer.Serialize(s, JsonAyari)[..Math.Min(JsonSerializer.Serialize(s, JsonAyari).Length, 4000)] : null,
                });
        }
        else db.SoruMetinleri.RemoveRange(mevcut.Where(m => m.SoruNo > n));

        if (istek.YzOneriCagriId is { } cagri
            && await db.SoruDosyalari.AsNoTracking().FirstOrDefaultAsync(d => d.SinavId == id && d.Kitapcik == 'A' && d.OneriCagriId == cagri) is { OneriJson: { } json })
        {
            var oneri = JsonSerializer.Deserialize<AnahtarOnerisi>(json, JsonAyari)!;
            var a = istek.Kitapciklar.FirstOrDefault(k => k.Kitapcik == 'A')?.Cevaplar ?? [];
            var degisen = oneri.Sorular.Count(o => o.SoruNo <= n && o.SoruNo <= a.Count
                && !string.Equals(o.Cevap, new string(a[o.SoruNo - 1].ToUpperInvariant().Distinct().Order().ToArray()), StringComparison.Ordinal));
            HttpContext.IslemAyrintisi($"Anahtar yapay zekâ önerisinden aktarıldı (çağrı #{cagri}, model {oneri.Model}); " +
                                       $"{degisen} soruda öğretim elemanı öneriden farklı cevap kaydetti.");
        }
    }

    private static readonly JsonSerializerOptions JsonAyari = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// "Sınavı Sil": sınavı çöp kutusuna taşır (dersin ekibi: sorumlu ve yardımcılar). Saklama süresi içinde geri alınabilir; süre dolunca
    /// tüm verileriyle (dosyalar, anahtar, sonuçlar, eklemeler, çıktı eşleştirmesi) kalıcı olarak silinir.
    /// </summary>
    [HttpDelete("api/sinavlar/{id:int}")]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    [Islem(IslemKategorisi.Sinav, "Sınav çöp kutusuna taşındı", IslemHedefi.Sinav)]
    public async Task<IActionResult> Sil(int id, [FromServices] IConfiguration ayar)
    {
        var sinav = await ErisilebilirSinav(id);
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        var izlenen = await db.Sinavlar.FirstAsync(s => s.Id == id);
        izlenen.SilinmeTarihi = DateTime.UtcNow;
        izlenen.SilenAdi = (await db.Kullanicilar.FindAsync(User.KullaniciId()))?.TamAd;
        await db.SaveChangesAsync();
        return Ok(new { mesaj = $"Sınav çöp kutusuna taşındı; {CopKutusu.SaklamaGun(ayar)} gün içinde geri alabilirsiniz." });
    }

    public static string? CevapAnahtariniDogrula(CevapAnahtariKaydi k)
    {
        if (k.SoruSayisi is < 1 or > 200) return "Soru sayısı 1 ile 200 arasında olmalıdır.";
        if (k.MaksimumPuan is <= 0 or > 1000) return "Maksimum puan 0'dan büyük ve en fazla 1000 olmalıdır.";
        if (k.KitapcikSayisi is < 1 or > 5) return "Kitapçık sayısı 1 ile 5 arasında olmalıdır.";

        if (!k.PuanlariDinamikDagit)
        {
            if (k.Sorular is null || k.Sorular.Count != k.SoruSayisi ||
                !k.Sorular.Select(s => s.SoruNo).Order().SequenceEqual(Enumerable.Range(1, k.SoruSayisi)))
                return "Her soru için bir puan girilmelidir.";
            if (k.Sorular.Any(s => s.Puan < 0)) return "Soru puanları negatif olamaz.";
            var toplam = k.Sorular.Sum(s => s.Puan);
            if (Math.Abs(toplam - k.MaksimumPuan) > 0.01m)
                return $"Soru puanlarının toplamı ({toplam:0.##}) maksimum puana ({k.MaksimumPuan:0.##}) eşit olmalıdır.";
        }

        var beklenen = Enumerable.Range(0, k.KitapcikSayisi).Select(i => (char)('A' + i)).ToList();
        if (k.Kitapciklar is null || !k.Kitapciklar.Select(x => x.Kitapcik).Order().SequenceEqual(beklenen))
            return $"{string.Join(", ", beklenen)} kitapçıklarının her biri için cevap anahtarı girilmelidir.";

        var iptaller = IptalSorular(k);
        if (iptaller.Count == k.SoruSayisi) return "Tüm sorular iptal edilemez.";
        foreach (var kit in k.Kitapciklar.OrderBy(x => x.Kitapcik))
        {
            if (kit.Cevaplar is null || kit.Cevaplar.Count != k.SoruSayisi)
                return $"{kit.Kitapcik} kitapçığında {k.SoruSayisi} sorunun cevabı olmalıdır.";
            for (var i = 0; i < kit.Cevaplar.Count; i++)
            {
                var c = (kit.Cevaplar[i] ?? "").Trim().ToUpperInvariant();
                // İptal A kitapçığına göre işaretlenir; iptal sorunun (diğer kitapçıklardaki karşılığının da) cevabı boş bırakılabilir
                var anaNo = kit.Kitapcik == 'A' ? i + 1 : k.Eslestirme?.FirstOrDefault(e => e.Kitapcik == kit.Kitapcik)?.AnaSoruNolari?.ElementAtOrDefault(i) ?? 0;
                if (c.Length == 0 && !iptaller.Contains(anaNo))
                    return $"{kit.Kitapcik} kitapçığının {i + 1}. sorusunun cevabı girilmemiş.";
                if (c.Any(h => !Siklar.Contains(h))) return $"{kit.Kitapcik} kitapçığının {i + 1}. sorusunda geçersiz şık var (yalnızca A-E).";
                if (c.Distinct().Count() > 1 && !k.BirdenFazlaDogruKabul)
                    return $"{kit.Kitapcik} kitapçığının {i + 1}. sorusunda birden fazla doğru şık seçilmiş. " +
                           "İki şık da doğru sayılacaksa \"Birden fazla şıkkı doğru kabul et\" seçeneğini işaretleyin; soru tamamen iptal edildiyse İptal düğmesini kullanın.";
            }
        }
        return null;
    }

    /// <summary>
    /// Gönderilen kitapçık eşleştirmesinin hatası; geçerliyse null. Eşleştirme eksik bırakılabilir (5. adımdan önce tamamlanır); tamamsa
    /// eşlenen soruların doğru cevapları uyuşmalıdır. Tamamlanmış sınavda eşleştirme eksiltilemez.
    /// </summary>
    private static string? EslestirmeHatasi(CevapAnahtariKaydi k, HashSet<int> iptaller, int tamamlananAdim)
    {
        if (k.Eslestirme is not { } liste || k.KitapcikSayisi < 2) return null;
        var beklenen = Enumerable.Range(1, k.KitapcikSayisi - 1).Select(i => (char)('A' + i)).ToList();
        if (!liste.Select(e => e.Kitapcik).Order().SequenceEqual(beklenen))
            return $"{string.Join(", ", beklenen)} kitapçıklarının her biri için eşleştirme gönderilmelidir.";
        if (liste.Any(e => e.AnaSoruNolari is null || e.AnaSoruNolari.Count != k.SoruSayisi))
            return $"Kitapçık eşleştirmesi {k.SoruSayisi} soru için gönderilmelidir.";
        if (liste.Any(e => e.AnaSoruNolari.Contains(null)))
        {
            if (tamamlananAdim >= 5) return "Sınav tamamlandığı için kitapçık eşleştirmesi eksik bırakılamaz; her sorunun A kitapçığındaki karşılığını seçin.";
            foreach (var e in liste)
            {
                if (e.AnaSoruNolari.Any(x => x < 1 || x > k.SoruSayisi)) return "Geçersiz soru numarası.";
                if (e.AnaSoruNolari.Where(x => x is not null).GroupBy(x => x).FirstOrDefault(g => g.Count() > 1) is { } t)
                    return $"A kitapçığının {t.Key}. sorusu {e.Kitapcik} kitapçığında birden fazla soruyla eşleştirilmiş.";
            }
            return null;
        }
        static string Sade(string? c) => new((c ?? "").Trim().ToUpperInvariant().Distinct().Order().ToArray());
        return OgrenmeCiktilariController.KitapcikEslestirmesiniDogrula(k.SoruSayisi, k.KitapcikSayisi,
            k.Kitapciklar.Single(x => x.Kitapcik == 'A').Cevaplar.Select((c, i) => (c, No: i + 1)).ToDictionary(x => x.No, x => Sade(x.c)),
            k.Kitapciklar.Where(x => x.Kitapcik != 'A').SelectMany(x => x.Cevaplar.Select((c, i) => (x.Kitapcik, No: i + 1, c)))
                .ToDictionary(x => (x.Kitapcik, x.No), x => Sade(x.c)),
            liste, iptaller);
    }

    /// <summary>Eşleştirme yapay zekâ önerisine dayanıyorsa öğretim elemanının kaç soruda değişiklik yaptığı işlem kaydına yazılır.</summary>
    private async Task EslestirmeIziAsync(int id, CevapAnahtariKaydi istek, List<KitapcikSorusu> yeniAnahtar)
    {
        if (istek.Eslestirme is null || istek.EslestirmeCagrilari is not { Count: > 0 } cagrilar) return;
        var dosyalar = await db.SoruDosyalari.AsNoTracking()
            .Where(d => d.SinavId == id && d.Kitapcik != 'A' && d.OneriCagriId != null && cagrilar.Contains(d.OneriCagriId.Value))
            .Select(d => new { d.Kitapcik, d.OneriJson }).ToListAsync();
        foreach (var d in dosyalar.Where(d => d.OneriJson is not null).OrderBy(d => d.Kitapcik))
        {
            var oneri = JsonSerializer.Deserialize<KitapcikOnerisi>(d.OneriJson!, JsonAyari)!;
            var onerilen = oneri.Sorular.ToDictionary(o => o.SoruNo, o => (o.AnaSoruNo, o.SikEslemesi));
            var degisen = yeniAnahtar.Count(k => k.Kitapcik == d.Kitapcik && onerilen.GetValueOrDefault(k.SoruNo) != (k.AnaSoruNo, k.SikEslemesi));
            HttpContext.IslemAyrintisiEkle($"{d.Kitapcik} kitapçığı eşleştirmesi yapay zekâ önerisinden onaylandı (çağrı #{oneri.CagriId}, model {oneri.Model}); " +
                                           $"{degisen} soruda öğretim elemanı öneriyi değiştirdi.");
        }
    }

    /// <summary>İptal işaretlenen soru numaraları (A kitapçığına göre, geçerli aralıkta olanlar).</summary>
    private static HashSet<int> IptalSorular(CevapAnahtariKaydi k) =>
        (k.Sorular ?? []).Where(s => s.Iptal && s.SoruNo >= 1 && s.SoruNo <= k.SoruSayisi).Select(s => s.SoruNo).ToHashSet();

    private async Task<bool> DersErisimiVar(int dersId)
    {
        var kullaniciId = User.KullaniciId();
        return await db.DersEgitmenleri.AnyAsync(e => e.DersId == dersId && e.KullaniciId == kullaniciId);
    }

    /// <summary>Kullanıcının eğitmeni olduğu derse ait sınav; değilse null.</summary>
    private async Task<Sinav?> ErisilebilirSinav(int id)
    {
        var kullaniciId = User.KullaniciId();
        return await db.Sinavlar.FirstOrDefaultAsync(s => s.Id == id && s.Ders.Egitmenler.Any(e => e.KullaniciId == kullaniciId));
    }

    private async Task<SinavBilgisi> Bilgi(Sinav s, List<string> uyarilar)
    {
        var mevcut = await db.SinavSonuclari.CountAsync(x => x.SinavId == s.Id);
        var kagit = await db.OptikKayitlari.CountAsync(x => x.SinavId == s.Id && !x.CevapAnahtariMi);
        return new SinavBilgisi(s.Id, s.DersId, s.Tur.ToString(), s.Format.ToString(), s.Durum.ToString(), s.TamamlananAdim,
            s.SoruSayisi, s.MaksimumPuan, s.KitapcikSayisi, s.PuanlariDinamikDagit, s.BirdenFazlaDogruKabul,
            s.OptikDosyaAdi, s.SinifListesiDosyaAdi, mevcut, kagit, uyarilar, s.OptikSablonId, s.OptikSablonAdi,
            s.KlasikSoruSayisi, s.KlasikNotlarYuklendi, SinavAnahtari.Yol(s), SinavAnahtari.Ad(s), s.BilesenId, s.OptikSablonSurumNo, s.Tarih);
    }
}
