using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Degerlendirme.Raporlama;
using Sds.Api.Domain;

namespace Sds.Api.Controllers;

public record BirimSinavi(int Id, string Tur, string Format, string Durum, int? Giren, int? Toplam, decimal? Ortalama, decimal? BasariOrani,
    string RaporDurumu = "Taslak", bool RaporAcik = false);

public record BirimDersi(
    int Id, string Kod, string Ad, string Donem, int Sinif, string OgretimTuru, List<string> Egitmenler,
    List<BirimSinavi> Sinavlar, bool DonemDegerlendirmeAcik, string DonemRaporDurumu = "Taslak", bool DonemRaporuAcik = false);

public record EkipUyesi(int Id, string TamAd, string Gorev);
public record EgitmenAdayi(int Id, string TamAd, string? Bolum, bool KendiBolumu);
public record DersEkibi(int DersId, string Kod, string Ad, string Donem, bool Duzenleyebilir, string? Engel, List<EkipUyesi> Ekip, List<EgitmenAdayi> Adaylar);

/// <summary>Bölümün öğretim elemanı (dekanlık salt okunur görür; hesabı bölüm başkanı yönetir)</summary>
public record BolumHocasi(int Id, string TamAd, string Eposta, bool Baskan, List<string> Dersler);

public record BirimBolumu(int Id, string Ad, string Fakulte, string? Baskan, List<BirimDersi> Dersler);

public record BirimOzeti(
    string Kapsam, string Rol, string AkademikYil, List<string> Yillar,
    int DersSayisi, int TamamlananSinav, int DevamEdenSinav, List<BirimBolumu> Bolumler, int OnayBekleyenRapor = 0);

/// <summary>
/// Birim panosu: bölüm başkanı kendi bölümünün, dekanlık fakültesindeki tüm bölümlerin derslerini ve sınav sonuçlarını
/// salt okunur görür. Not girme ve değiştirme yalnızca dersin eğitmenine aittir.
/// </summary>
[ApiController]
[Route("api/birim")]
[Authorize(Policy = Yetki.Birim)]
public class BirimController(SdsDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<BirimOzeti>> Getir([FromQuery] string? akademikYil)
    {
        var k = await db.Kullanicilar.AsNoTracking().Include(x => x.Bolum).ThenInclude(b => b!.Fakulte).Include(x => x.Fakulte)
            .FirstAsync(x => x.Id == User.KullaniciId());

        // Kapsamdaki bölümler: bölüm başkanı için kendi bölümü, dekanlık için fakültenin tüm bölümleri
        var bolumSorgusu = k.Rol == KullaniciRolu.Dekanlik
            ? db.Bolumler.Where(b => b.FakulteId == k.FakulteId)
            : db.Bolumler.Where(b => b.Id == k.BolumId);
        var bolumler = await bolumSorgusu.AsNoTracking().Include(b => b.Fakulte).OrderBy(b => b.Ad).ToListAsync();
        if (bolumler.Count == 0)
            return BadRequest(new { mesaj = "Hesabınız bir bölüme veya fakülteye bağlı değil. Bilgi işleme başvurun." });
        var bolumIdleri = bolumler.Select(b => b.Id).ToList();

        var guncel = await db.AkademikDonemler.Where(d => d.Guncel).Select(d => d.AkademikYil).FirstOrDefaultAsync()
                     ?? AkademikTakvim.AkademikYil(DateTime.Now);
        var yil = akademikYil ?? guncel;
        var yillar = await db.Dersler.Where(d => bolumIdleri.Contains(d.BolumId)).Select(d => d.AkademikYil)
            .Union(db.AkademikDonemler.Select(d => d.AkademikYil)).Distinct().ToListAsync();
        if (!yillar.Contains(guncel)) yillar.Add(guncel);

        var dersler = await db.Dersler.AsNoTracking()
            .Where(d => bolumIdleri.Contains(d.BolumId) && d.AkademikYil == yil)
            .Include(d => d.Egitmenler).ThenInclude(e => e.Kullanici)
            .Include(d => d.Sinavlar)
            .Include(d => d.Bilesenler)
            .OrderBy(d => d.Donem).ThenBy(d => d.Sinif).ThenBy(d => d.Kod)
            .ToListAsync();
        var baskanlar = await db.Kullanicilar.AsNoTracking()
            .Where(x => x.Rol == KullaniciRolu.BolumBaskani && x.Aktif && x.BolumId != null && bolumIdleri.Contains(x.BolumId.Value))
            .ToListAsync();

        var satirlar = new Dictionary<int, BirimDersi>();
        foreach (var d in dersler)
        {
            var sinavlar = new List<BirimSinavi>();
            var ekipte = d.Egitmenler.Any(e => e.KullaniciId == k.Id);
            foreach (var s in d.Sinavlar.OrderBy(x => x.Tur))
            {
                // Özet istatistik yalnızca tamamlanmış ve raporu bölüm başkanlığına gönderilmiş sınavlarda gösterilir
                // (dersin ekibindeyse kendi taslağını da görür)
                var acik = ekipte && s.Durum == SinavDurumu.Tamamlandi || RaporDurumlari.BirimeAcik(s.RaporDurumu);
                SinavAnaliziYaniti? a = s.Durum == SinavDurumu.Tamamlandi && acik ? await SinavAnalizServisi.HesaplaAsync(db, s) : null;
                sinavlar.Add(new BirimSinavi(s.Id, s.Tur.ToString(), s.Format.ToString(), s.Durum.ToString(),
                    a?.Ozet.Giren, a?.Ozet.Toplam, a?.Ozet.Ortalama, a?.BasariOrani, s.RaporDurumu.ToString(), acik));
            }
            satirlar[d.Id] = new BirimDersi(d.Id, d.Kod, d.Ad, d.Donem.ToString(), d.Sinif, d.OgretimTuru.ToString(),
                d.Egitmenler.Select(e => e.Kullanici.TamAd).OrderBy(x => x).ToList(), sinavlar,
                DerslerController.DonemDegerlendirmeAcikMi(d.Sinavlar, d.Bilesenler), d.DonemRaporDurumu.ToString(),
                ekipte || RaporDurumlari.BirimeAcik(d.DonemRaporDurumu));
        }

        var kapsam = k.Rol == KullaniciRolu.Dekanlik ? k.Fakulte!.Ad : $"{k.Bolum!.Ad} Bölümü";
        var tumSinavlar = dersler.SelectMany(d => d.Sinavlar).ToList();
        return new BirimOzeti(kapsam, k.Rol.ToString(), yil, yillar.OrderDescending().ToList(), dersler.Count,
            tumSinavlar.Count(s => s.Durum == SinavDurumu.Tamamlandi), tumSinavlar.Count(s => s.Durum != SinavDurumu.Tamamlandi),
            bolumler.Select(b => new BirimBolumu(b.Id, b.Ad, b.Fakulte.Ad, baskanlar.FirstOrDefault(x => x.BolumId == b.Id)?.TamAd,
                dersler.Where(d => d.BolumId == b.Id).Select(d => satirlar[d.Id]).ToList())).ToList(),
            tumSinavlar.Count(s => s.RaporDurumu == RaporDurumu.Gonderildi) + dersler.Count(d => d.DonemRaporDurumu == RaporDurumu.Gonderildi));
    }
    /// <summary>Bölümün aktif öğretim elemanları ve bu bölümde verilen akademik yıldaki dersleri (salt okunur).</summary>
    [HttpGet("bolumler/{id:int}/ogretim-elemanlari")]
    public async Task<ActionResult<List<BolumHocasi>>> OgretimElemanlari(int id, [FromQuery] string? akademikYil)
    {
        var (_, kapsam) = await BirimRaporServisi.KapsamAsync(db, User.KullaniciId());
        if (kapsam.All(b => b.Id != id)) return NotFound(new { mesaj = "Bölüm bulunamadı." });
        var hocalar = await db.Kullanicilar.AsNoTracking()
            .Where(k => k.BolumId == id && k.Aktif && (k.Rol == KullaniciRolu.OgretimUyesi || k.Rol == KullaniciRolu.BolumBaskani))
            .Include(k => k.Dersleri).ThenInclude(e => e.Ders).ToListAsync();
        return hocalar.OrderByDescending(k => k.Rol == KullaniciRolu.BolumBaskani).ThenBy(k => k.Ad).ThenBy(k => k.Soyad)
            .Select(k => new BolumHocasi(k.Id, k.TamAd, k.Eposta, k.Rol == KullaniciRolu.BolumBaskani,
                k.Dersleri.Where(e => e.Ders.BolumId == id && (akademikYil == null || e.Ders.AkademikYil == akademikYil)).Select(e => e.Ders.Kod + " " + e.Ders.Ad).Distinct().Order().ToList()))
            .ToList();
    }

    /// <summary>
    /// Dersin öğretim elemanı ekibi ve atanabilecek öğretim elemanları. Yönerge (bölüm başkanlığı): "Derslere bir veya birden fazla
    /// öğretim elemanı atar." Bölüm başkanı kendi bölümünün derslerinde düzenleyebilir; dekanlık salt okunur görür.
    /// </summary>
    [HttpGet("dersler/{id:int}/ekip")]
    public async Task<ActionResult<DersEkibi>> Ekip(int id)
    {
        var (ders, k, hata) = await BirimDersiAsync(id);
        if (hata is not null) return hata;
        var adaylar = await db.Kullanicilar.AsNoTracking().Include(x => x.Bolum)
            .Where(x => x.Aktif && (x.Rol == KullaniciRolu.OgretimUyesi || x.Rol == KullaniciRolu.BolumBaskani || x.Rol == KullaniciRolu.Dekanlik))
            .ToListAsync();
        return new DersEkibi(ders!.Id, ders.Kod, ders.Ad, KuralServisi.DonemAdi(ders.AkademikYil, ders.Donem),
            k!.Rol == KullaniciRolu.BolumBaskani && ders.BolumId == k.BolumId, ders.AkademikDonem?.Durum == DonemDurumu.Arsiv ? "Dersin dönemi arşivlendi; ekip değiştirilemez." : null,
            ders.Egitmenler.OrderBy(e => e.Gorev).ThenBy(e => e.Kullanici.Ad).Select(e => new EkipUyesi(e.KullaniciId, e.Kullanici.TamAd, e.Gorev.ToString())).ToList(),
            adaylar.OrderByDescending(a => a.BolumId == ders.BolumId).ThenBy(a => a.Ad).ThenBy(a => a.Soyad)
                .Select(a => new EgitmenAdayi(a.Id, a.TamAd, a.Bolum?.Ad, a.BolumId == ders.BolumId)).ToList());
    }

    /// <summary>Bölüm başkanı kendi bölümünün dersine öğretim elemanı atar veya çıkarır ve sorumluyu seçer.</summary>
    [HttpPut("dersler/{id:int}/ekip")]
    [Islem(IslemKategorisi.Ders, "Eğitmen ataması değiştirildi (bölüm başkanı)", IslemHedefi.Ders)]
    public async Task<IActionResult> EkipAta(int id, Yonetim.EgitmenAtama istek)
    {
        var (ders, k, hata) = await BirimDersiAsync(id);
        if (hata is not null) return hata;
        if (k!.Rol != KullaniciRolu.BolumBaskani || ders!.BolumId != k.BolumId)
            return StatusCode(403, new { mesaj = "Derslere öğretim elemanını yalnızca dersin bölüm başkanı atayabilir." });
        if (ders.AkademikDonem?.Durum == DonemDurumu.Arsiv) return Conflict(new { mesaj = "Dersin dönemi arşivlendi; ekip değiştirilemez." });
        var izlenen = await db.Dersler.Include(d => d.Egitmenler).FirstAsync(d => d.Id == id);
        var (atamaHatasi, ayrinti) = await EgitmenAtamaServisi.UygulaAsync(db, izlenen, istek.KullaniciIdleri, istek.SorumluId);
        if (atamaHatasi is not null) return BadRequest(new { mesaj = atamaHatasi });
        HttpContext.IslemAyrintisi(ayrinti!);
        return Ok(new { mesaj = "Eğitmen ataması kaydedildi." });
    }

    // -------------------------------------------------------------------------------- Bologna'dan Dersleri Getir

    /// <summary>Bölümün ders kodlarının en son dönemdeki Bologna bilgileriyle doldurulmuş toplu aktarım şablonu.</summary>
    [HttpGet("bologna/sablon")]
    public async Task<IActionResult> BolognaSablonu()
    {
        if (await BaskanBolumuAsync() is not { } bolum) return StatusCode(403, new { mesaj = BolognaYetkiHatasi });
        var icerik = await BolognaAktarimServisi.SablonAsync(db, bolum);
        return File(icerik, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Bologna_Ders_Listesi_{bolum.Ad.Replace(' ', '_')}.xlsx");
    }

    /// <summary>
    /// Bologna ders listesini önizler (kaydetmez): her ders seçilen dönemdeki kayıtla, yoksa önceki dönemdeki kayıtla karşılaştırılır.
    /// </summary>
    [HttpPost("bologna/onizle")]
    [RequestSizeLimit(DosyalarController.EnBuyukBoyut)]
    public async Task<ActionResult<AktarimOnizleme>> BolognaOnizle([FromForm] IFormFile dosya, [FromForm] string akademikYil, [FromForm] string donem,
        [FromForm] string? ogretimTuru)
    {
        var (bolum, d, t, veri, hata) = await BolognaHazirlaAsync(dosya, akademikYil, donem, ogretimTuru);
        if (hata is not null) return hata;
        return await BolognaAktarimServisi.OnizleAsync(db, bolum!, akademikYil, d, t, veri!.Value.Dersler, veri.Value.Hatalar, veri.Value.Uyarilar);
    }

    /// <summary>Önizlemede seçilen dersleri (virgülle ayrılmış kodlar) açar veya günceller.</summary>
    [HttpPost("bologna/uygula")]
    [RequestSizeLimit(DosyalarController.EnBuyukBoyut)]
    [Islem(IslemKategorisi.Ders, "Bologna'dan dersler aktarıldı")]
    public async Task<ActionResult<AktarimSonucu>> BolognaUygula([FromForm] IFormFile dosya, [FromForm] string akademikYil, [FromForm] string donem,
        [FromForm] string? ogretimTuru, [FromForm] string? secilenler, [FromForm] bool ekipAta = false)
    {
        var (bolum, d, t, veri, hata) = await BolognaHazirlaAsync(dosya, akademikYil, donem, ogretimTuru);
        if (hata is not null) return hata;
        var kodlar = (secilenler ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(k => k.ToUpperInvariant()).ToHashSet();
        if (kodlar.Count == 0) return BadRequest(new { mesaj = "Aktarılacak ders seçilmedi." });
        var sonuc = await BolognaAktarimServisi.UygulaAsync(db, bolum!, akademikYil, d, t, veri!.Value.Dersler, veri.Value.Hatalar, veri.Value.Uyarilar, kodlar, ekipAta);
        HttpContext.IslemHedefAdi($"{bolum!.Ad} — {KuralServisi.DonemAdi(akademikYil, d)} ({(t == OgretimTuru.IkinciOgretim ? "İÖ" : "NÖ")})");
        HttpContext.IslemAyrintisi($"{sonuc.Acilan} ders açıldı, {sonuc.Guncellenen} ders güncellendi" + EkipMetni(sonuc)
                                   + (sonuc.Uyarilar.Count > 0 ? "; " + string.Join(" ", sonuc.Uyarilar) : ""));
        return sonuc;
    }

    // -------------------------------------------------------------------------------- Canlı Bologna aktarımı

    /// <summary>Bölümün Bologna program kodu ve Bologna sunucusu (canlı aktarım için).</summary>
    [HttpGet("bologna/kaynak")]
    public async Task<ActionResult<BolognaKaynakBilgisi>> BolognaKaynagi([FromServices] IBolognaKaynagi kaynak)
    {
        if (await BaskanBolumuAsync() is not { } bolum) return StatusCode(403, new { mesaj = BolognaYetkiHatasi });
        return new BolognaKaynakBilgisi(kaynak.Adres, bolum.BolognaProgramKodu,
            bolum.BolognaProgramKodu is { } k ? $"{kaynak.Adres}/{k}/dersler" : null, BolognaHazirListe.Tarih(bolum.BolognaProgramKodu));
    }

    /// <summary>Bologna sitesine ulaşılamadığında kullanılan hazır ders listesi (sitenin belirli tarihteki Excel kopyası).</summary>
    [HttpGet("bologna/hazir-liste")]
    public async Task<IActionResult> BolognaHazirListesi()
    {
        if (await BaskanBolumuAsync() is not { } bolum) return StatusCode(403, new { mesaj = BolognaYetkiHatasi });
        if (BolognaHazirListe.Tarih(bolum.BolognaProgramKodu) is null) return NotFound(new { mesaj = "Bu programın hazır ders listesi yok; Excel şablonunu doldurup yükleyin." });
        return File(BolognaHazirListe.Icerik(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Bologna_Hazir_Ders_Listesi.xlsx");
    }

    /// <summary>
    /// Bölümün Bologna program kodunu kaydeder. Program sayfasının adresi (ör. https://bolognayeni.selcuk.edu.tr/…/dersler) veya
    /// yalnızca kodu verilebilir; başka sunucunun adresi kabul edilmez.
    /// </summary>
    [HttpPut("bologna/kaynak")]
    [Islem(IslemKategorisi.Ders, "Bologna program kodu kaydedildi")]
    public async Task<ActionResult<BolognaKaynakBilgisi>> BolognaKaynagiKaydet(BolognaKaynakKaydi istek, [FromServices] IBolognaKaynagi kaynak)
    {
        if (await BaskanBolumuAsync() is not { } b) return StatusCode(403, new { mesaj = BolognaYetkiHatasi });
        var kod = BolognaSayfasi.ProgramKodunuCoz(istek.ProgramKodu, kaynak.Adres);
        if (kod is null) return BadRequest(new { mesaj = $"Bologna program adresi veya kodu geçersiz. Örnek: {kaynak.Adres}/teknoloji_fakultesi-bilgisayar_muhendisligi/dersler" });
        var bolum = await db.Bolumler.FirstAsync(x => x.Id == b.Id);
        bolum.BolognaProgramKodu = kod;
        await db.SaveChangesAsync();
        HttpContext.IslemHedefAdi(bolum.Ad);
        HttpContext.IslemAyrintisi(kod);
        return new BolognaKaynakBilgisi(kaynak.Adres, kod, $"{kaynak.Adres}/{kod}/dersler", BolognaHazirListe.Tarih(kod));
    }

    /// <summary>
    /// "Bologna'dan Dersleri Getir": seçilen döneme ait dersler Bologna sisteminden canlı okunur ve Excel aktarımıyla aynı biçimde
    /// önizlenir (kaydetmez). Bologna'ya ulaşılamazsa 502 ve Excel şablonuyla aktarma önerisi döner.
    /// </summary>
    [HttpPost("bologna/canli/onizle")]
    public async Task<ActionResult<AktarimOnizleme>> BolognaCanliOnizle(BolognaCanliIstek istek, [FromServices] IBolognaKaynagi kaynak, CancellationToken iptal)
    {
        var (bolum, d, t, veri, hata) = await BolognaCanliHazirlaAsync(istek, kaynak, iptal);
        if (hata is not null) return hata;
        return await BolognaAktarimServisi.OnizleAsync(db, bolum!, istek.AkademikYil, d, t, veri!, [], []);
    }

    /// <summary>Canlı önizlemede seçilen dersleri açar veya günceller (önizlemedeki kurallar yeniden uygulanır).</summary>
    [HttpPost("bologna/canli/uygula")]
    [Islem(IslemKategorisi.Ders, "Bologna'dan dersler aktarıldı")]
    public async Task<ActionResult<AktarimSonucu>> BolognaCanliUygula(BolognaCanliIstek istek, [FromServices] IBolognaKaynagi kaynak, CancellationToken iptal)
    {
        var kodlar = (istek.Secilenler ?? []).Select(k => k.Trim().ToUpperInvariant()).Where(k => k.Length > 0).ToHashSet();
        if (kodlar.Count == 0) return BadRequest(new { mesaj = "Aktarılacak ders seçilmedi." });
        var (bolum, d, t, veri, hata) = await BolognaCanliHazirlaAsync(istek, kaynak, iptal);
        if (hata is not null) return hata;
        var sonuc = await BolognaAktarimServisi.UygulaAsync(db, bolum!, istek.AkademikYil, d, t, veri!, [], [], kodlar, istek.EkipAta == true);
        HttpContext.IslemHedefAdi($"{bolum!.Ad} — {KuralServisi.DonemAdi(istek.AkademikYil, d)} ({(t == OgretimTuru.IkinciOgretim ? "İÖ" : "NÖ")})");
        HttpContext.IslemAyrintisi($"Bologna sisteminden (canlı, {bolum.BolognaProgramKodu}): {sonuc.Acilan} ders açıldı, {sonuc.Guncellenen} ders güncellendi"
                                   + EkipMetni(sonuc) + (sonuc.Uyarilar.Count > 0 ? "; " + string.Join(" ", sonuc.Uyarilar) : ""));
        return sonuc;
    }

    private static string EkipMetni(AktarimSonucu s) => s.EkipAtanan > 0 ? $", {s.EkipAtanan} derse Bologna'daki öğretim elemanı sorumlu olarak atandı" : "";

    private async Task<(Bolum?, Donem, OgretimTuru, List<BolognaDersVerisi>?, ActionResult?)> BolognaCanliHazirlaAsync(
        BolognaCanliIstek istek, IBolognaKaynagi kaynak, CancellationToken iptal)
    {
        var (bolum, d, t, hata) = await BolognaDonemiAsync(istek.AkademikYil, istek.Donem, istek.OgretimTuru);
        if (hata is not null) return (null, default, default, null, hata);
        if (bolum!.BolognaProgramKodu is not { } kod)
            return (null, default, default, null, BadRequest(new { mesaj = "Önce bölümün Bologna program adresini kaydedin." }));
        var pcler = await db.ProgramCiktilari.Where(p => p.BolumId == bolum.Id).Select(p => p.SiraNo).ToListAsync(iptal);
        try
        {
            return (bolum, d, t, await kaynak.DersleriGetirAsync(kod, d, pcler, iptal), null);
        }
        catch (BolognaErisimHatasi e) { return (null, default, default, null, StatusCode(502, new { mesaj = e.Message })); }
    }

    /// <summary>Aktarım yapılacak dönem: bölüm başkanı, tanımlı ve açık dönem.</summary>
    private async Task<(Bolum?, Donem, OgretimTuru, ActionResult?)> BolognaDonemiAsync(string akademikYil, string donem, string? ogretimTuru)
    {
        ActionResult Hata(string m) => BadRequest(new { mesaj = m });
        if (await BaskanBolumuAsync() is not { } bolum) return (null, default, default, StatusCode(403, new { mesaj = BolognaYetkiHatasi }));
        if (!Enum.TryParse<Donem>(donem, true, out var d)) return (null, default, default, Hata("Dönem Guz veya Bahar olmalıdır."));
        var t = OgretimTuru.NormalOgretim;
        if (!string.IsNullOrEmpty(ogretimTuru) && !Enum.TryParse(ogretimTuru, true, out t)) return (null, default, default, Hata("Öğretim türü geçersiz."));
        var ad = await db.AkademikDonemler.AsNoTracking().FirstOrDefaultAsync(x => x.AkademikYil == akademikYil && x.Donem == d);
        if (ad is null) return (null, default, default, Hata($"{KuralServisi.DonemAdi(akademikYil, d)} dönemi tanımlı değil."));
        if (ad.Durum != DonemDurumu.Acik) return (null, default, default, Hata($"{KuralServisi.DonemAdi(akademikYil, d)} dönemi açık değil; aktarım yalnızca açık döneme yapılır."));
        return (bolum, d, t, null);
    }

    private const string BolognaYetkiHatasi = "Bologna'dan ders aktarımını bölüm başkanı yapar.";

    private async Task<Bolum?> BaskanBolumuAsync()
    {
        var k = await db.Kullanicilar.AsNoTracking().Include(x => x.Bolum).FirstAsync(x => x.Id == User.KullaniciId());
        return k.Rol == KullaniciRolu.BolumBaskani ? k.Bolum : null;
    }

    private async Task<(Bolum?, Donem, OgretimTuru, (List<BolognaDersVerisi> Dersler, Dictionary<string, List<string>> Hatalar, List<string> Uyarilar)?, ActionResult?)>
        BolognaHazirlaAsync(IFormFile? dosya, string akademikYil, string donem, string? ogretimTuru)
    {
        ActionResult Hata(string m) => BadRequest(new { mesaj = m });
        if (await BaskanBolumuAsync() is not { } bolum) return (null, default, default, null, StatusCode(403, new { mesaj = BolognaYetkiHatasi }));
        if (!Enum.TryParse<Donem>(donem, true, out var d)) return (null, default, default, null, Hata("Dönem Guz veya Bahar olmalıdır."));
        var t = OgretimTuru.NormalOgretim;
        if (!string.IsNullOrEmpty(ogretimTuru) && !Enum.TryParse(ogretimTuru, true, out t)) return (null, default, default, null, Hata("Öğretim türü geçersiz."));
        var ad = await db.AkademikDonemler.AsNoTracking().FirstOrDefaultAsync(x => x.AkademikYil == akademikYil && x.Donem == d);
        if (ad is null) return (null, default, default, null, Hata($"{KuralServisi.DonemAdi(akademikYil, d)} dönemi tanımlı değil."));
        if (ad.Durum != DonemDurumu.Acik) return (null, default, default, null, Hata($"{KuralServisi.DonemAdi(akademikYil, d)} dönemi açık değil; aktarım yalnızca açık döneme yapılır."));
        if (dosya is null || dosya.Length == 0 || !dosya.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            return (null, default, default, null, Hata("Bologna ders listesini .xlsx olarak yükleyin."));
        var pcler = await db.ProgramCiktilari.Where(p => p.BolumId == bolum.Id).Select(p => p.SiraNo).ToListAsync();
        try
        {
            using var akis = dosya.OpenReadStream();
            return (bolum, d, t, BolognaAktarimServisi.Oku(akis, pcler), null);
        }
        catch (InvalidOperationException e) { return (null, default, default, null, Hata(e.Message)); }
        catch (Exception e) when (e is not OperationCanceledException) { return (null, default, default, null, Hata("Excel dosyası okunamadı. Aktarım ekranından indirdiğiniz şablonu kullanın.")); }
    }

    /// <summary>Kullanıcının biriminde (bölüm başkanı: bölümü, dekanlık: fakültesi) olan ders; değilse 404.</summary>
    private async Task<(Ders?, Kullanici?, ActionResult?)> BirimDersiAsync(int id)
    {
        var (k, kapsam) = await BirimRaporServisi.KapsamAsync(db, User.KullaniciId());
        var bolumler = kapsam.Select(b => b.Id).ToList();
        var ders = await db.Dersler.AsNoTracking().Include(d => d.AkademikDonem).Include(d => d.Egitmenler).ThenInclude(e => e.Kullanici)
            .FirstOrDefaultAsync(d => d.Id == id && bolumler.Contains(d.BolumId));
        return ders is null ? (null, null, NotFound(new { mesaj = "Ders bulunamadı veya biriminizde değil." })) : (ders, k, null);
    }

    /// <summary>
    /// Bölüm / fakülte raporu ve değerlendirmelerin tamamlanma takibi. Dekanlık bolumId ile tek bölümü seçebilir; bölüm başkanı
    /// yalnızca kendi bölümünü görür. donem: Guz, Bahar veya boş (ikisi).
    /// </summary>
    [HttpGet("rapor")]
    public async Task<ActionResult<BirimRaporu>> Rapor([FromQuery] string? akademikYil, [FromQuery] string? donem, [FromQuery] int? bolumId)
    {
        var (k, kapsam) = await BirimRaporServisi.KapsamAsync(db, User.KullaniciId());
        if (kapsam.Count == 0) return BadRequest(new { mesaj = BirimRaporServisi.KapsamHatasi });
        if (bolumId is not null && kapsam.All(b => b.Id != bolumId)) return NotFound(new { mesaj = "Bölüm bulunamadı veya bu bölüme erişim yetkiniz yok." });
        Donem? d = null;
        if (!string.IsNullOrEmpty(donem))
        {
            if (!Enum.TryParse<Donem>(donem, true, out var dd)) return BadRequest(new { mesaj = "Dönem Guz veya Bahar olmalıdır." });
            d = dd;
        }
        return await BirimRaporServisi.HesaplaAsync(db, k, kapsam, akademikYil, d, bolumId);
    }

    /// <summary>Bölüm / fakülte raporu (PDF, Word veya Excel; varsayılan PDF). Ekrandaki raporla aynı veriden üretilir.</summary>
    [HttpGet("rapor/indir")]
    public async Task<IActionResult> RaporIndir([FromQuery] string? akademikYil, [FromQuery] string? donem, [FromQuery] int? bolumId, [FromQuery] string? bicim,
        [FromQuery] string? kisim = null)
    {
        if (RaporBicimleri.Coz(bicim) is not { } b) return BadRequest(new { mesaj = RaporBicimleri.Hata });
        var sonuc = await Rapor(akademikYil, donem, bolumId);
        if (sonuc.Value is not { } r) return sonuc.Result!;
        if (RaporIcerikleri.Birim(r).Kisim(kisim) is not { } rapor) return BadRequest(new { mesaj = RaporBelgesi.KisimHatasi });
        var fakulteRaporu = rapor.UstBilgi.Bolum == RaporUstBilgisi.TumBolumler;
        var (icerik, mime, ad) = RaporCizici.Ciz(rapor with { Imzalar = await RaporImzalari.BirimAsync(db, r.Bolumler[0].BolumId, fakulteRaporu) }, b);
        return File(icerik, mime, ad);
    }

    /// <summary>Birim panosu belgesi (PDF, Word veya Excel): derslerin öğretim elemanları, sınav sonuçları ve rapor durumları.</summary>
    [HttpGet("pano/rapor")]
    public async Task<IActionResult> PanoRaporu([FromQuery] string? akademikYil, [FromQuery] int? bolumId, [FromQuery] string? bicim)
    {
        if (RaporBicimleri.Coz(bicim) is not { } b) return BadRequest(new { mesaj = RaporBicimleri.Hata });
        var sonuc = await Getir(akademikYil);
        if (sonuc.Value is not { } o) return sonuc.Result!;
        if (bolumId is not null) o = o with { Bolumler = o.Bolumler.Where(x => x.Id == bolumId).ToList() };
        if (o.Bolumler.Count == 0) return NotFound(new { mesaj = "Bölüm bulunamadı veya bu bölüme erişim yetkiniz yok." });
        var imzalar = await RaporImzalari.BirimAsync(db, o.Bolumler[0].Id, o.Rol == nameof(KullaniciRolu.Dekanlik) && bolumId is null);
        var (icerik, mime, ad) = RaporCizici.Ciz(RaporEkBelgeleri.BirimDersleri(o) with { Imzalar = imzalar }, b);
        return File(icerik, mime, ad);
    }
}

/// <summary>Bologna sunucusu ve bölümün program kodu; TamAdres: programın ders planı sayfası.</summary>
public record BolognaKaynakBilgisi(string Adres, string? ProgramKodu, string? TamAdres, string? HazirListeTarihi);
public record BolognaKaynakKaydi(string ProgramKodu);
/// <summary>Canlı aktarım isteği; Secilenler yalnızca uygulamada (aktarılacak ders kodları).</summary>
public record BolognaCanliIstek(string AkademikYil, string Donem, string? OgretimTuru = null, List<string>? Secilenler = null, bool? EkipAta = null);
