using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Api.Controllers;

public record EslesenKayit(
    int SonucId, string OgrenciNo, string AdSoyad, string? OptikNo, string? OptikAdSoyad, char? Kitapcik,
    bool NumaraFarkli, bool Manuel);
/// <summary>OneriNedeni: "Numara" (numara tek hane farklı) veya "Isim" (isim benzer); öneri onaylanmadan eşleşme yapılmaz.</summary>
public record BekleyenKagit(
    int Id, string OgrenciNo, string AdSoyad, char? Kitapcik, int SatirNo,
    int? OneriSonucId, string? OneriAdSoyad, string? OneriOgrenciNo, string? OneriNedeni);
public record BekleyenOgrenci(int SonucId, string OgrenciNo, string AdSoyad);

public record EslestirmeDurumu(
    int SinifMevcudu, int KagitSayisi, List<EslesenKayit> Eslesenler, List<BekleyenKagit> BekleyenKagitlar,
    List<BekleyenKagit> GozArdiEdilenler, List<BekleyenOgrenci> BekleyenOgrenciler, bool KitapcikGerekli);

public record ElleEslestir(int OptikKaydiId, int SinavSonucuId);
public record OnerileriOnayla(List<ElleEslestir> Eslesmeler);
public record KitapcikSec(int SinavSonucuId, char Kitapcik);

/// <summary>
/// 3. adım: optik kağıtlarının sınıf listesiyle eşleştirilmesi. İlk açılışta numarası birebir aynı olanlar eşleştirilir;
/// şüpheli eşleşmeler (tek hane farklı numara, benzer isim) öneri olarak sunulur ve öğretim üyesi onaylar.
/// Kalanlar elle eşleştirilir veya göz ardı edilir. Tamamlanınca eşleşmeyen öğrenciler "sınava girmedi" olur ve puanlar hesaplanır.
/// </summary>
[ApiController]
[Route("api/sinavlar/{id:int}/eslestirme")]
[Authorize(Policy = Yetki.OgretimUyesi)]
public class EslestirmeController(SdsDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<EslestirmeDurumu>> Getir(int id)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        if (sinav.TamamlananAdim < 2) return BadRequest(new { mesaj = "Önce cevap anahtarını kaydedin." });

        // Hiç eşleştirme yapılmamışsa otomatik eşleştir
        if (!await db.OptikKayitlari.AnyAsync(o => o.SinavId == id && !o.CevapAnahtariMi && o.Durum != OptikKayitDurumu.Bekliyor))
        {
            await OtomatikEslestirAsync(sinav);
            await db.SaveChangesAsync();
        }
        return await Durum(sinav);
    }

    [HttpPost("eslestir")]
    [Islem(IslemKategorisi.Sinav, "Kağıt elle eşleştirildi", IslemHedefi.Sinav)]
    public async Task<ActionResult<EslestirmeDurumu>> Eslestir(int id, ElleEslestir istek)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });

        var kagit = await db.OptikKayitlari.FirstOrDefaultAsync(o => o.Id == istek.OptikKaydiId && o.SinavId == id && !o.CevapAnahtariMi);
        var sonuc = await db.SinavSonuclari.Include(s => s.Ogrenci).FirstOrDefaultAsync(s => s.Id == istek.SinavSonucuId && s.SinavId == id);
        if (kagit is null || sonuc is null) return NotFound(new { mesaj = "Kağıt veya öğrenci bulunamadı." });
        if (kagit.Durum == OptikKayitDurumu.Eslesti) return BadRequest(new { mesaj = "Bu kağıt zaten bir öğrenciyle eşleşmiş." });
        if (sonuc.SinavaGirdi) return BadRequest(new { mesaj = $"{sonuc.Ogrenci.AdSoyad} zaten bir kağıtla eşleşmiş." });

        await PuanlamaDegisiyorAsync(sinav);
        Bagla(kagit, sonuc, EslesmeDurumu.Manuel);
        await db.SaveChangesAsync();
        return await Durum(sinav);
    }

    /// <summary>
    /// Notlar hesaplandıktan sonra eşleştirme değiştirilmeye başlanıyorsa o anki ham puanların görüntüsü saklanır ve sınav eşleştirme
    /// adımına döner; eşleştirme yeniden tamamlanınca değişen notlar gerekçeyle geçmişe yazılır.
    /// </summary>
    private async Task PuanlamaDegisiyorAsync(Sinav sinav)
    {
        if (sinav.TamamlananAdim < 3) return;
        if (sinav.PuanlamaGoruntusu is null)
        {
            var goruntu = await db.SinavSonuclari.AsNoTracking().Where(s => s.SinavId == sinav.Id)
                .Select(s => new { s.Id, s.Eslesme, s.HamPuan }).ToListAsync();
            sinav.PuanlamaGoruntusu = System.Text.Json.JsonSerializer.Serialize(goruntu.ToDictionary(x => x.Id,
                x => x.Eslesme is EslesmeDurumu.Otomatik or EslesmeDurumu.Manuel or EslesmeDurumu.NotDosyasindan ? x.HamPuan : (decimal?)null));
        }
        sinav.TamamlananAdim = 2;
    }

    /// <summary>Öğretim üyesinin onayladığı öneriler (tek tek veya "Tümünü Onayla"). Hepsi geçerliyse birlikte kaydedilir.</summary>
    [HttpPost("onayla")]
    [Islem(IslemKategorisi.Sinav, "Önerilen eşleşmeler onaylandı", IslemHedefi.Sinav)]
    public async Task<ActionResult<EslestirmeDurumu>> Onayla(int id, OnerileriOnayla istek)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        if (istek.Eslesmeler is not { Count: > 0 }) return BadRequest(new { mesaj = "Onaylanacak eşleşme seçilmedi." });
        if (istek.Eslesmeler.Select(e => e.OptikKaydiId).Distinct().Count() != istek.Eslesmeler.Count ||
            istek.Eslesmeler.Select(e => e.SinavSonucuId).Distinct().Count() != istek.Eslesmeler.Count)
            return BadRequest(new { mesaj = "Bir kağıt veya öğrenci birden fazla eşleşmede kullanılamaz." });

        var kagitIdleri = istek.Eslesmeler.Select(e => e.OptikKaydiId).ToList();
        var sonucIdleri = istek.Eslesmeler.Select(e => e.SinavSonucuId).ToList();
        var kagitlar = await db.OptikKayitlari.Where(o => o.SinavId == id && !o.CevapAnahtariMi && kagitIdleri.Contains(o.Id)).ToDictionaryAsync(o => o.Id);
        var sonuclar = await db.SinavSonuclari.Include(s => s.Ogrenci).Where(s => s.SinavId == id && sonucIdleri.Contains(s.Id)).ToDictionaryAsync(s => s.Id);

        foreach (var e in istek.Eslesmeler)
        {
            if (!kagitlar.TryGetValue(e.OptikKaydiId, out var kagit) || !sonuclar.TryGetValue(e.SinavSonucuId, out var sonuc))
                return NotFound(new { mesaj = "Kağıt veya öğrenci bulunamadı." });
            if (kagit.Durum != OptikKayitDurumu.Bekliyor) return BadRequest(new { mesaj = $"{kagit.SatirNo}. satırdaki kağıt artık eşleşme beklemiyor." });
            if (sonuc.SinavaGirdi) return BadRequest(new { mesaj = $"{sonuc.Ogrenci.AdSoyad} zaten bir kağıtla eşleşmiş." });
            Bagla(kagit, sonuc, EslesmeDurumu.Manuel);
        }
        await PuanlamaDegisiyorAsync(sinav);
        await db.SaveChangesAsync();
        return await Durum(sinav);
    }

    [HttpPost("gozardi/{kagitId:int}")]
    [Islem(IslemKategorisi.Sinav, "Kağıt göz ardı edildi", IslemHedefi.Sinav)]
    public async Task<ActionResult<EslestirmeDurumu>> GozArdi(int id, int kagitId, [FromQuery] bool geriAl = false)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        var kagit = await db.OptikKayitlari.FirstOrDefaultAsync(o => o.Id == kagitId && o.SinavId == id && !o.CevapAnahtariMi);
        if (kagit is null) return NotFound(new { mesaj = "Kağıt bulunamadı." });
        if (kagit.Durum == OptikKayitDurumu.Eslesti) return BadRequest(new { mesaj = "Eşleşmiş kağıt göz ardı edilemez; önce eşleşmeyi kaldırın." });

        kagit.Durum = geriAl ? OptikKayitDurumu.Bekliyor : OptikKayitDurumu.GozArdiEdildi;
        await db.SaveChangesAsync();
        return await Durum(sinav);
    }

    [HttpPost("kaldir/{sonucId:int}")]
    [Islem(IslemKategorisi.Sinav, "Eşleşme kaldırıldı", IslemHedefi.Sinav)]
    public async Task<ActionResult<EslestirmeDurumu>> EslesmeyiKaldir(int id, int sonucId)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        var sonuc = await db.SinavSonuclari.FirstOrDefaultAsync(s => s.Id == sonucId && s.SinavId == id);
        if (sonuc is null) return NotFound(new { mesaj = "Öğrenci bulunamadı." });

        var kagit = await db.OptikKayitlari.FirstOrDefaultAsync(o => o.SinavSonucuId == sonucId);
        if (kagit is not null)
        {
            kagit.Durum = OptikKayitDurumu.Bekliyor;
            kagit.SinavSonucuId = null;
        }
        await PuanlamaDegisiyorAsync(sinav);
        sonuc.Eslesme = EslesmeDurumu.Bekliyor;
        (sonuc.Kitapcik, sonuc.OptikOgrenciNo, sonuc.OptikAdSoyad, sonuc.OptikCevaplar) = (null, null, null, null);
        sinav.TamamlananAdim = Math.Min(sinav.TamamlananAdim, 2);
        await db.SaveChangesAsync();
        return await Durum(sinav);
    }

    /// <summary>Kitapçık türünü boş bırakan öğrenci için öğretim üyesinin seçtiği kitapçık.</summary>
    [HttpPost("kitapcik")]
    [Islem(IslemKategorisi.Sinav, "Kitapçık türü düzeltildi", IslemHedefi.Sinav)]
    public async Task<ActionResult<EslestirmeDurumu>> Kitapcik(int id, KitapcikSec istek)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        var sonuc = await db.SinavSonuclari.FirstOrDefaultAsync(s => s.Id == istek.SinavSonucuId && s.SinavId == id);
        if (sonuc is null || !sonuc.SinavaGirdi) return NotFound(new { mesaj = "Eşleşmiş öğrenci bulunamadı." });
        var harf = char.ToUpperInvariant(istek.Kitapcik);
        if (harf < 'A' || harf >= 'A' + sinav.KitapcikSayisi) return BadRequest(new { mesaj = "Geçersiz kitapçık." });

        if (sonuc.Kitapcik != harf) await PuanlamaDegisiyorAsync(sinav); // kitapçık değişince puan yeniden hesaplanır
        sonuc.Kitapcik = harf;
        await db.SaveChangesAsync();
        return await Durum(sinav);
    }

    /// <summary>Tüm eşleştirmeleri silip otomatik eşleştirmeyi yeniden çalıştırır ("Sıfırla").</summary>
    [HttpPost("sifirla")]
    [Islem(IslemKategorisi.Sinav, "Eşleştirme sıfırlandı", IslemHedefi.Sinav)]
    public async Task<ActionResult<EslestirmeDurumu>> Sifirla(int id)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });
        await PuanlamaDegisiyorAsync(sinav);

        foreach (var k in await db.OptikKayitlari.Where(o => o.SinavId == id).ToListAsync())
            (k.Durum, k.SinavSonucuId) = (OptikKayitDurumu.Bekliyor, null);
        foreach (var s in await db.SinavSonuclari.Where(s => s.SinavId == id).ToListAsync())
            (s.Eslesme, s.Kitapcik, s.OptikOgrenciNo, s.OptikAdSoyad, s.OptikCevaplar) = (EslesmeDurumu.Bekliyor, null, null, null, null);
        await db.SaveChangesAsync();

        await OtomatikEslestirAsync(sinav);
        sinav.TamamlananAdim = Math.Min(sinav.TamamlananAdim, 2);
        await db.SaveChangesAsync();
        return await Durum(sinav);
    }

    /// <summary>
    /// "İleri": bekleyen kağıt kalmamalı (eşleştirilmeli veya göz ardı edilmeli) ve her kağıdın kitapçığı belli olmalı.
    /// Eşleşmeyen öğrenciler sınava girmedi sayılır, puanlar hesaplanır.
    /// </summary>
    [HttpPost("tamamla")]
    [Islem(IslemKategorisi.Sinav, "Veri eşleştirme tamamlandı", IslemHedefi.Sinav)]
    public async Task<IActionResult> Tamamla(int id, [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] GerekceIstegi? istek)
    {
        var sinav = await db.ErisilebilirSinavAsync(id, User.KullaniciId());
        if (sinav is null) return NotFound(new { mesaj = "Sınav bulunamadı." });

        var bekleyen = await db.OptikKayitlari.CountAsync(o => o.SinavId == id && !o.CevapAnahtariMi && o.Durum == OptikKayitDurumu.Bekliyor);
        if (bekleyen > 0)
            return BadRequest(new { mesaj = $"{bekleyen} optik kağıdı henüz eşleştirilmedi. Bir öğrenciyle eşleştirin veya göz ardı edin." });

        var sonuclar = await db.SinavSonuclari.Where(s => s.SinavId == id).ToListAsync();
        if (sinav.KitapcikSayisi > 1 && sonuclar.Any(s => s.SinavaGirdi && s.Kitapcik is null))
            return BadRequest(new { mesaj = "Kitapçık türü boş olan öğrenciler için kitapçık seçin." });

        foreach (var s in sonuclar.Where(s => s.Eslesme == EslesmeDurumu.Bekliyor))
            s.Eslesme = EslesmeDurumu.SinavaGirmedi;

        // Puanlar kaydetmeden hesaplanır (izlenen kayıtlar üzerinde); notlar daha önce hesaplanmışsa değişenler karşılaştırılır
        await SinavPuanlama.YenidenHesaplaAsync(db, sinav);
        if (sinav.PuanlamaGoruntusu is { } json)
        {
            var once = System.Text.Json.JsonSerializer.Deserialize<Dictionary<int, decimal?>>(json) ?? [];
            await db.Entry(sinav).Collection(x => x.Sonuclar).Query().Include(s => s.Ogrenci).LoadAsync();
            var farklar = SoruPuanDegisikligi.ToplamFarklari(sonuclar.Where(s => once.ContainsKey(s.Id))
                .Select(s => (s, once[s.Id], s.SinavaGirdi ? s.HamPuan : (decimal?)null, new List<string> { "Eşleştirme veya kitapçık değişti" })));
            if (farklar.Count > 0)
            {
                if (NotGecmisi.GerekceHatasi(istek?.Gerekce) is not null)
                    return Conflict(new NotDosyasiOnayi(
                        $"Eşleştirmedeki değişiklik {farklar.Count} öğrencinin ham puanını veya sınava girme durumunu değiştiriyor. Değişikliğin " +
                        "gerekçesini yazın; her öğrencinin eski ve yeni puanı not geçmişine kaydedilir.", true, farklar));
                var gecmis = await NotGecmisi.SinavIcinAsync(db, User, sinav, istek!.Gerekce!);
                foreach (var f in farklar)
                    gecmis.Ekle(sonuclar.Single(s => s.Id == f.SonucId).Ogrenci, NotDegisiklikTuru.Eslestirme, f.EskiToplam, f.YeniToplam);
                HttpContext.IslemAyrintisi($"{farklar.Count} öğrencinin notu değişti; Gerekçe: {istek.Gerekce!.Trim()}");
            }
            sinav.PuanlamaGoruntusu = null;
        }
        sinav.TamamlananAdim = Math.Max(sinav.TamamlananAdim, 3);
        sinav.GuncellemeTarihi = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Ok(new { mesaj = "Eşleştirme tamamlandı.", tamamlananAdim = sinav.TamamlananAdim });
    }

    private async Task OtomatikEslestirAsync(Sinav sinav)
    {
        var sonuclar = await db.SinavSonuclari.Include(s => s.Ogrenci)
            .Where(s => s.SinavId == sinav.Id && s.Eslesme == EslesmeDurumu.Bekliyor).ToListAsync();
        var kagitlar = await db.OptikKayitlari
            .Where(o => o.SinavId == sinav.Id && !o.CevapAnahtariMi && o.Durum == OptikKayitDurumu.Bekliyor).ToListAsync();

        var eslesmeler = Eslestirici.Eslestir(
            sonuclar.Select(s => new EslestirmeOgrencisi(s.Id, s.Ogrenci.OgrenciNo, s.Ogrenci.AdSoyad)).ToList(),
            kagitlar.Select(k => new EslestirmeKagidi(k.Id, k.OgrenciNo, k.AdSoyad)).ToList());

        foreach (var e in eslesmeler)
            Bagla(kagitlar.Single(k => k.Id == e.KagitId), sonuclar.Single(s => s.Id == e.OgrenciId), EslesmeDurumu.Otomatik);
    }

    private static void Bagla(OptikKaydi kagit, SinavSonucu sonuc, EslesmeDurumu durum)
    {
        kagit.Durum = OptikKayitDurumu.Eslesti;
        kagit.SinavSonucuId = sonuc.Id;
        sonuc.Eslesme = durum;
        sonuc.Kitapcik = kagit.Kitapcik;
        sonuc.OptikOgrenciNo = kagit.OgrenciNo;
        sonuc.OptikAdSoyad = kagit.AdSoyad;
        sonuc.OptikCevaplar = kagit.Cevaplar;
    }

    private async Task<EslestirmeDurumu> Durum(Sinav sinav)
    {
        var sonuclar = await db.SinavSonuclari.Include(s => s.Ogrenci).Where(s => s.SinavId == sinav.Id)
            .OrderBy(s => s.Ogrenci.OgrenciNo).ToListAsync();
        var kagitlar = await db.OptikKayitlari.Where(o => o.SinavId == sinav.Id && !o.CevapAnahtariMi)
            .OrderBy(o => o.SatirNo).ToListAsync();

        var bosOgrenciler = sonuclar.Where(s => s.Eslesme is EslesmeDurumu.Bekliyor or EslesmeDurumu.SinavaGirmedi).ToList();
        var bosAdaylar = bosOgrenciler.Select(s => new EslestirmeOgrencisi(s.Id, s.Ogrenci.OgrenciNo, s.Ogrenci.AdSoyad)).ToList();
        var bekleyenler = kagitlar.Where(k => k.Durum == OptikKayitDurumu.Bekliyor).ToList();
        // Numara önerisi isim benzerliğinden önce gelir
        var numaraOnerileri = Eslestirici.NumaraOnerileri(bosAdaylar, bekleyenler.Select(k => new EslestirmeKagidi(k.Id, k.OgrenciNo, k.AdSoyad)).ToList())
            .ToDictionary(e => e.KagitId, e => bosAdaylar.Single(o => o.Id == e.OgrenciId));

        BekleyenKagit Kagit(OptikKaydi k, bool oneriYap)
        {
            var (oneri, neden) = !oneriYap ? (null, null)
                : numaraOnerileri.TryGetValue(k.Id, out var n) ? (n, "Numara")
                : Eslestirici.Oner(new EslestirmeKagidi(k.Id, k.OgrenciNo, k.AdSoyad), bosAdaylar) is { } i ? (i, "Isim")
                : ((EslestirmeOgrencisi?)null, (string?)null);
            return new BekleyenKagit(k.Id, k.OgrenciNo, k.AdSoyad, k.Kitapcik, k.SatirNo, oneri?.Id, oneri?.AdSoyad, oneri?.OgrenciNo, neden);
        }

        var eslesenler = sonuclar.Where(s => s.SinavaGirdi).Select(s => new EslesenKayit(
            s.Id, s.Ogrenci.OgrenciNo, s.Ogrenci.AdSoyad, s.OptikOgrenciNo, s.OptikAdSoyad, s.Kitapcik,
            s.OptikOgrenciNo != s.Ogrenci.OgrenciNo, s.Eslesme == EslesmeDurumu.Manuel)).ToList();

        return new EslestirmeDurumu(
            sonuclar.Count, kagitlar.Count, eslesenler,
            bekleyenler.Select(k => Kagit(k, true)).ToList(),
            kagitlar.Where(k => k.Durum == OptikKayitDurumu.GozArdiEdildi).Select(k => Kagit(k, false)).ToList(),
            bosOgrenciler.Select(s => new BekleyenOgrenci(s.Id, s.Ogrenci.OgrenciNo, s.Ogrenci.AdSoyad)).ToList(),
            sinav.KitapcikSayisi > 1);
    }
}
