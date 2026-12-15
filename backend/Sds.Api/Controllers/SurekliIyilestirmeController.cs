using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Degerlendirme;
using Sds.Api.Degerlendirme.Raporlama;
using Sds.Api.Domain;
using static Sds.Api.Degerlendirme.ResmiFormUretici;

namespace Sds.Api.Controllers;

/// <summary>
/// Bir önlem ve etkisi. SonrakiBasari: uygulama dönemindeki aynı kodlu dersin dönem analizinden (o dönem henüz değerlendirilmediyse
/// boş). TanimDegisti: hedef öğrenme çıktısının açıklaması uygulama döneminde farklı (yönerge: değişen çıktı tanımları belirtilir).
/// </summary>
public record OnlemBilgisi(
    int Id, int KaynakDersId, string KaynakDonem, string HedefTuru, int? HedefNo, string? HedefAciklamasi, string Sorun, string Aciklama,
    string? Sorumlu, string UygulamaAkademikYil, string UygulamaDonemi, string UygulamaDonemAdi, decimal? OncekiBasari, bool OncekiBasariElle,
    decimal? SonrakiBasari, decimal? Fark, bool UygulamaDersiVar, bool TanimDegisti, string? YeniHedefAciklamasi,
    string Durum, string? Etki, string? DegerlendirmeNotu, int? KaynakOneriId, string OlusturanAdi, DateTime OlusturmaTarihi, bool Duzenleyebilir);

public record OnlemKaydi(string HedefTuru, int? HedefNo, string? Sorun, string? Aciklama, string? Sorumlu = null,
    string? UygulamaAkademikYil = null, string? UygulamaDonemi = null, decimal? OncekiBasari = null, int? OneriId = null, long? YzCagriId = null);

public record OnlemGuncelleme(string Durum, string? Etki = null, string? DegerlendirmeNotu = null, string? Aciklama = null, string? Sorumlu = null);

/// <summary>
/// Sürekli iyileştirme (MÜDEK) kayıtları. Yönerge: kararlaştırılan önlemler ve sonraki dönemlerdeki etkileri kaydedilir. Bir ders
/// sayfasında o ders koduna ait tüm dönemlerin önlemleri görünür; böylece geçen yıl alınan önlemin bu yılki etkisi izlenir.
/// </summary>
[ApiController]
[Route("api/dersler/{id:int}/onlemler")]
[Authorize(Policy = Yetki.Okuyucu)]
public class SurekliIyilestirmeController(SdsDbContext db) : ControllerBase
{
    private readonly Dictionary<int, DonemAnaliziYaniti?> analizler = [];

    [HttpGet]
    public async Task<ActionResult<List<OnlemBilgisi>>> Listele(int id)
    {
        var ders = await GorulebilirDers(id);
        if (ders is null) return NotFound(new { mesaj = "Ders bulunamadı." });
        // Normal ve ikinci öğretim ayrı sınıflardır: dönem karşılaştırmasındaki gibi yalnızca aynı öğretim türünün kayıtları gösterilir
        var onlemler = await db.Onlemler.AsNoTracking().Include(o => o.KaynakDers).Where(o => o.DersKodu == ders.Kod && o.KaynakDers.OgretimTuru == ders.OgretimTuru)
            .OrderByDescending(o => o.KaynakDers.AkademikYil).ThenBy(o => o.Id).ToListAsync();
        var sonuc = new List<OnlemBilgisi>();
        // Önlemler dönem analizinin sonuçlarını (başarı yüzdeleri) içerir: bölüm başkanlığı ve dekanlık, kaynak dönemin raporu
        // gönderilmeden önlemi, uygulama döneminin raporu gönderilmeden sonraki başarıyı görmez
        var acik = await AcikDersler(id, ders.Kod);
        foreach (var o in onlemler.Where(o => acik is null || acik.Contains(o.KaynakDersId))) sonuc.Add(await Bilgi(o, acik));
        return sonuc;
    }

    /// <summary>
    /// Yeni önlem. Uygulama dönemi verilmezse bir sonraki yılın aynı dönemidir; önceki başarı verilmezse kaynak dersin dönem
    /// analizinden okunur. OneriId verilirse kabul edilmiş iyileştirme önerisinden sorun ve önlem metni alınır.
    /// </summary>
    [HttpPost]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    [Islem(IslemKategorisi.Ders, "Sürekli iyileştirme önlemi eklendi", IslemHedefi.Ders)]
    public async Task<ActionResult<OnlemBilgisi>> Ekle(int id, OnlemKaydi istek)
    {
        if (!await db.EgitmenMiAsync(id, User.KullaniciId())) return NotFound(new { mesaj = "Ders bulunamadı veya bu derse erişim yetkiniz yok." });
        var ders = await db.Dersler.AsNoTracking().Include(d => d.OgrenmeCiktilari).FirstAsync(d => d.Id == id);
        if (!Enum.TryParse<OnlemHedefi>(istek.HedefTuru, out var hedef)) return BadRequest(new { mesaj = "Hedef türü OgrenmeCiktisi, ProgramCiktisi veya Genel olmalıdır." });

        string? sorun = istek.Sorun?.Trim(), aciklama = istek.Aciklama?.Trim();
        var hedefNo = hedef == OnlemHedefi.Genel ? null : istek.HedefNo;
        if (istek.OneriId is { } oid)
        {
            var oneri = await db.IyilestirmeOnerileri.AsNoTracking().Include(o => o.Sinav)
                .FirstOrDefaultAsync(o => o.Id == oid && o.Sinav.DersId == id && (o.Durum == OneriDurumu.Kabul || o.Durum == OneriDurumu.Duzenlendi));
            if (oneri is null) return BadRequest(new { mesaj = "Önleme yalnızca bu dersin kabul edilmiş önerileri dönüştürülebilir." });
            if (await db.Onlemler.AnyAsync(o => o.KaynakOneriId == oid)) return BadRequest(new { mesaj = "Bu öneri zaten önleme dönüştürülmüş." });
            if (string.IsNullOrWhiteSpace(sorun)) sorun = oneri.Baslik;
            if (string.IsNullOrWhiteSpace(aciklama)) aciklama = oneri.DuzenlenmisMetin ?? oneri.Metin;
            if (hedef == OnlemHedefi.OgrenmeCiktisi && hedefNo is null)
                hedefNo = OneriUretici.Dayanaklar(oneri.DayanaklarJson).FirstOrDefault(d => d.CiktiNo is not null)?.CiktiNo;
        }
        if (sorun is not { Length: >= 5 } || aciklama is not { Length: >= 5 })
            return BadRequest(new { mesaj = "Sorunu ve alınacak önlemi yazın (her biri en az 5 karakter)." });
        if (sorun.Length > 1000 || aciklama.Length > 2000) return BadRequest(new { mesaj = "Sorun en fazla 1000, önlem en fazla 2000 karakter olabilir." });

        // Yapay zekâ dönem önerisinden: çağrı bu dersin başarılı dönem yorumu olmalı; aynı öneri iki kez önleme dönüştürülmez
        YzCagrisi? yzCagri = null;
        if (istek.YzCagriId is { } cid)
        {
            yzCagri = await db.YzCagrilari.AsNoTracking().FirstOrDefaultAsync(c => c.Id == cid && c.DersId == id && c.Basarili && c.Amac == DonemYorumu.Amac);
            if (yzCagri is null) return BadRequest(new { mesaj = "Yapay zekâ dönem önerisi bu derse ait değil." });
            if (await db.Onlemler.AnyAsync(o => o.KaynakDersId == id && o.Sorun == sorun)) return BadRequest(new { mesaj = "Bu öneri zaten önleme dönüştürülmüş." });
        }

        string? hedefAciklamasi = null;
        if (hedef == OnlemHedefi.OgrenmeCiktisi)
        {
            hedefAciklamasi = ders.OgrenmeCiktilari.FirstOrDefault(c => c.SiraNo == hedefNo)?.Aciklama;
            if (hedefAciklamasi is null) return BadRequest(new { mesaj = "Hedef öğrenme çıktısı bu derste tanımlı değil." });
        }
        else if (hedef == OnlemHedefi.ProgramCiktisi)
        {
            hedefAciklamasi = await db.ProgramCiktilari.Where(p => p.BolumId == ders.BolumId && p.SiraNo == hedefNo).Select(p => p.Aciklama).FirstOrDefaultAsync();
            if (hedefAciklamasi is null) return BadRequest(new { mesaj = "Hedef program çıktısı bölümde tanımlı değil." });
        }

        var yil = istek.UygulamaAkademikYil?.Trim() ?? $"{int.Parse(ders.AkademikYil[..4]) + 1}-{int.Parse(ders.AkademikYil[..4]) + 2}";
        var donem = Enum.TryParse<Donem>(istek.UygulamaDonemi, out var d) ? d : ders.Donem;
        if (!AkademikTakvim.GecerliMi(yil)) return BadRequest(new { mesaj = "Uygulama akademik yılı 2027-2028 biçiminde olmalıdır." });
        if (KuralServisi.DonemAnahtari(yil, donem) <= KuralServisi.DonemAnahtari(ders.AkademikYil, ders.Donem))
            return BadRequest(new { mesaj = "Önlem, sorunun görüldüğü dönemden sonraki bir dönemde uygulanmalıdır." });
        if (istek.OncekiBasari is < 0 or > 100) return BadRequest(new { mesaj = "Önceki başarı %0 ile %100 arasında olmalıdır." });

        var oncekiOtomatik = await HedefBasarisi(ders.Id, hedef, hedefNo);
        var kullanici = await db.Kullanicilar.AsNoTracking().FirstOrDefaultAsync(k => k.Id == User.KullaniciId());
        var onlem = new Onlem
        {
            KaynakDersId = ders.Id, DersKodu = ders.Kod, KaynakOneriId = istek.OneriId, HedefTuru = hedef, HedefNo = hedefNo, HedefAciklamasi = hedefAciklamasi,
            Sorun = sorun, Aciklama = aciklama, Sorumlu = string.IsNullOrWhiteSpace(istek.Sorumlu) ? kullanici?.TamAd : istek.Sorumlu.Trim(),
            UygulamaAkademikYil = yil, UygulamaDonemi = donem,
            OncekiBasari = istek.OncekiBasari ?? oncekiOtomatik, OncekiBasariElle = istek.OncekiBasari is not null,
            OlusturanAdi = kullanici?.TamAd ?? "",
        };
        db.Onlemler.Add(onlem);
        await db.SaveChangesAsync();
        HttpContext.IslemAyrintisi($"{HedefMetni(onlem)}: {sorun} → {KuralServisi.DonemAdi(yil, donem)} döneminde uygulanacak"
                                   + (yzCagri is null ? "" : $"; yapay zekâ dönem önerisinden ({yzCagri.YanitModeli ?? yzCagri.IstenenModel}, çağrı #{yzCagri.Id})"));
        onlem.KaynakDers = ders;
        return await Bilgi(onlem);
    }

    /// <summary>Durum, etki değerlendirmesi ve not. "Değerlendirildi" için etki seçilmelidir.</summary>
    [HttpPut("{onlemId:int}")]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    [Islem(IslemKategorisi.Ders, "Sürekli iyileştirme önlemi güncellendi", IslemHedefi.Ders)]
    public async Task<ActionResult<OnlemBilgisi>> Guncelle(int id, int onlemId, OnlemGuncelleme istek)
    {
        var ders = await GorulebilirDers(id);
        if (ders is null) return NotFound(new { mesaj = "Ders bulunamadı." });
        var o = await db.Onlemler.Include(x => x.KaynakDers).FirstOrDefaultAsync(x => x.Id == onlemId && x.DersKodu == ders.Kod && x.KaynakDers.OgretimTuru == ders.OgretimTuru);
        if (o is null) return NotFound(new { mesaj = "Önlem bulunamadı." });
        if (!await DuzenleyebilirMi(o)) return StatusCode(403, new { mesaj = "Önlemi yalnızca dersin (kaynak veya uygulama dönemindeki) öğretim elemanları güncelleyebilir." });
        if (!Enum.TryParse<OnlemDurumu>(istek.Durum, out var durum)) return BadRequest(new { mesaj = "Durum Planlandi, Uygulandi veya Degerlendirildi olmalıdır." });
        OnlemEtkisi? etki = Enum.TryParse<OnlemEtkisi>(istek.Etki, out var e) ? e : null;
        if (durum == OnlemDurumu.Degerlendirildi && etki is null) return BadRequest(new { mesaj = "Değerlendirme için önlemin etkisini seçin (Etkili, KismenEtkili, Etkisiz)." });
        if (istek.DegerlendirmeNotu is { Length: > 2000 } || istek.Aciklama is { Length: > 2000 }) return BadRequest(new { mesaj = "Metinler en fazla 2000 karakter olabilir." });

        HttpContext.IslemAyrintisi($"{HedefMetni(o)}: {o.Durum} → {durum}" + (etki is { } x ? $", etki {x}" : ""));
        HttpContext.IslemDegisimi(o.Durum.ToString(), durum.ToString());
        o.Durum = durum;
        o.Etki = durum == OnlemDurumu.Degerlendirildi ? etki : null;
        if (istek.DegerlendirmeNotu is not null) o.DegerlendirmeNotu = string.IsNullOrWhiteSpace(istek.DegerlendirmeNotu) ? null : istek.DegerlendirmeNotu.Trim();
        if (istek.Aciklama is { Length: >= 5 } a) o.Aciklama = a.Trim();
        if (istek.Sorumlu is not null) o.Sorumlu = string.IsNullOrWhiteSpace(istek.Sorumlu) ? null : istek.Sorumlu.Trim();
        o.GuncellemeTarihi = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return await Bilgi(o);
    }

    [HttpDelete("{onlemId:int}")]
    [Authorize(Policy = Yetki.OgretimUyesi)]
    [Islem(IslemKategorisi.Ders, "Sürekli iyileştirme önlemi silindi", IslemHedefi.Ders)]
    public async Task<IActionResult> Sil(int id, int onlemId)
    {
        if (!await db.EgitmenMiAsync(id, User.KullaniciId())) return NotFound(new { mesaj = "Ders bulunamadı veya bu derse erişim yetkiniz yok." });
        var o = await db.Onlemler.FirstOrDefaultAsync(x => x.Id == onlemId && x.KaynakDersId == id);
        if (o is null) return NotFound(new { mesaj = "Önlem bulunamadı." });
        if (o.Durum != OnlemDurumu.Planlandi) return BadRequest(new { mesaj = "Uygulanmış veya değerlendirilmiş önlem silinemez; MÜDEK kaydı olarak korunur." });
        HttpContext.IslemAyrintisi($"{HedefMetni(o)}: {o.Sorun}");
        db.Onlemler.Remove(o);
        await db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>MÜDEK sürekli iyileştirme kaydı (Excel): ders kodunun tüm dönemlerindeki önlemler ve etkileri.</summary>
    [HttpGet("excel")]
    public async Task<IActionResult> Excel(int id)
    {
        var liste = await Listele(id);
        if (liste.Value is not { } onlemler) return liste.Result!;
        return await ExcelAsync(id, onlemler, null);
    }

    /// <summary>
    /// Excel çıktısı: ilk sayfa bölümün çok sütunlu MÜDEK kayıt formu; öneriler verilirse ikinci sayfada kabul edilmiş iyileştirme önerileri.
    /// </summary>
    private async Task<IActionResult> ExcelAsync(int id, List<OnlemBilgisi> onlemler, List<IyilestirmeOnerisi>? oneriler)
    {
        var ders = await db.Dersler.AsNoTracking().Include(d => d.Bolum).FirstAsync(d => d.Id == id);

        using var wb = new XLWorkbook();
        wb.Style.Font.FontName = "Cambria";
        wb.Style.Font.FontSize = 10;
        var ws = wb.AddWorksheet("Sürekli İyileştirme");
        UstBilgi(ws, ders.Bolum.Ad, $"{ders.Kod} {ders.Ad.ToUpper(Tr)} DERSİ", "1/1", 12, "SÜREKLİ İYİLEŞTİRME KAYDI (MÜDEK)");
        Basliklar(ws, 8, 1, ["NO", "SORUNUN GÖRÜLDÜĞÜ DÖNEM", "HEDEF", "SORUN", "ALINAN ÖNLEM", "SORUMLU", "UYGULAMA DÖNEMİ",
            "ÖNCEKİ BAŞARI", "SONRAKİ BAŞARI", "FARK", "DURUM / ETKİ", "DEĞERLENDİRME"]);
        var r = 9;
        foreach (var o in onlemler)
        {
            ws.Cell(r, 1).Value = r - 8;
            ws.Cell(r, 2).Value = o.KaynakDonem;
            ws.Cell(r, 3).Value = o.HedefTuru switch { "OgrenmeCiktisi" => $"ÖÇ{o.HedefNo}", "ProgramCiktisi" => $"PÇ{o.HedefNo}", _ => "Genel" } +
                                  (o.TanimDegisti ? " (tanım değişti)" : "");
            ws.Cell(r, 4).Value = o.Sorun;
            ws.Cell(r, 5).Value = o.Aciklama;
            ws.Cell(r, 6).Value = o.Sorumlu ?? "";
            ws.Cell(r, 7).Value = o.UygulamaDonemAdi;
            ws.Cell(r, 8).Value = o.OncekiBasari is { } ob ? $"%{Sayi(ob)}{(o.OncekiBasariElle ? " (elle)" : "")}" : "-";
            ws.Cell(r, 9).Value = o.SonrakiBasari is { } sb ? $"%{Sayi(sb)}" : o.UygulamaDersiVar ? "Henüz ölçülmedi" : "Dönem açılmadı";
            ws.Cell(r, 10).Value = o.Fark is { } f ? $"{(f > 0 ? "+" : "")}{Sayi(f)}" : "-";
            if (o.Fark is { } ff) ws.Cell(r, 10).Style.Font.SetFontColor(ff >= 0 ? XLColor.FromHtml("#047857") : XLColor.FromHtml("#B91C1C"));
            ws.Cell(r, 11).Value = o.Durum switch { "Planlandi" => "Planlandı", "Uygulandi" => "Uygulandı", _ => "Değerlendirildi" } +
                                   (o.Etki is { } e ? $" — {e switch { "Etkili" => "Etkili", "KismenEtkili" => "Kısmen etkili", _ => "Etkisiz" }}" : "");
            ws.Cell(r, 12).Value = o.DegerlendirmeNotu ?? "";
            ws.Range(r, 1, r, 12).Style.Alignment.SetWrapText().Alignment.SetVertical(XLAlignmentVerticalValues.Top);
            ws.Row(r).Height = Math.Max(30, 14 * Math.Ceiling(Math.Max(o.Aciklama.Length, o.Sorun.Length) / 40.0));
            r++;
        }
        if (onlemler.Count == 0) ws.Range(r, 1, r++, 12).Merge().Value = RaporIcerikleri.OnlemYok;
        Cerceve(ws.Range(8, 1, r - 1, 12));
        ws.Range(8, 1, 8, 12).Style.Alignment.SetWrapText();
        ws.Row(8).Height = 30;
        ws.Cell(r + 1, 1).Value = "Sonraki başarı, uygulama dönemindeki aynı kodlu dersin dönem analizinden alınmıştır; fark yüzde puanıdır.";
        ws.Cell(r + 1, 1).Style.Font.SetItalic().Font.SetFontSize(9);
        int[] genislik = [5, 14, 12, 30, 40, 18, 14, 12, 14, 8, 18, 30];
        for (var i = 0; i < genislik.Length; i++) ws.Column(i + 1).Width = genislik[i];
        Sayfa(ws, XLPageOrientation.Landscape);

        if (oneriler is not null)
        {
            var os = wb.AddWorksheet("Kabul Edilmiş Öneriler");
            // Üst bilgi bloğu en az 6 sütun ister; gerekçe 4-6. sütunlara birleştirilir
            UstBilgi(os, ders.Bolum.Ad, $"{ders.Kod} {ders.Ad.ToUpper(Tr)} DERSİ", "1/1", 6, "KABUL EDİLMİŞ İYİLEŞTİRME ÖNERİLERİ");
            Basliklar(os, 8, 1, ["NO", "SINAV", "ÖNERİ", "GEREKÇE (ANALİZ VERİSİ)"]);
            os.Range(8, 4, 8, 6).Merge();
            var tablo = RaporIcerikleri.OneriTablosu(oneriler, true);
            var s = 9;
            foreach (var satir in tablo.Satirlar)
            {
                os.Cell(s, 1).Value = s - 8;
                os.Cell(s, 2).Value = satir[0];
                os.Cell(s, 3).Value = satir[1];
                os.Range(s, 4, s, 6).Merge().Value = satir[2];
                os.Range(s, 1, s, 6).Style.Alignment.SetWrapText().Alignment.SetVertical(XLAlignmentVerticalValues.Top);
                os.Row(s).Height = Math.Max(30, 14 * Math.Ceiling(Math.Max(satir[1].Length / 55.0, satir[2].Length / 50.0)));
                s++;
            }
            if (oneriler.Count == 0) os.Range(s, 1, s++, 6).Merge().Value = RaporIcerikleri.OneriYok;
            Cerceve(os.Range(8, 1, s - 1, 6));
            int[] og = [5, 16, 60, 20, 15, 15];
            for (var i = 0; i < og.Length; i++) os.Column(i + 1).Width = og[i];
            Sayfa(os, XLPageOrientation.Landscape);
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return File(ms.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            oneriler is null ? $"{ders.Kod}_Surekli_Iyilestirme_Kaydi.xlsx" : $"{ders.Kod}_{ders.AkademikYil}_Surekli_Iyilestirme_Raporu.xlsx");
    }

    /// <summary>Eski "MÜDEK Kaydı" adresi: aynı içerik artık Sürekli İyileştirme Raporu'ndadır (eski bağlantılar çalışsın diye korunur).</summary>
    [HttpGet("mudek-kaydi")]
    public Task<IActionResult> MudekKaydi(int id, string? bicim = null) => Rapor(id, bicim);

    /// <summary>
    /// Sürekli İyileştirme Raporu (PDF, Word veya Excel; varsayılan PDF): dersin sınavlarında kabul edilmiş iyileştirme önerileri ve ders
    /// kodunun tüm dönemlerindeki MÜDEK sürekli iyileştirme önlemleri ile etkileri. Excel'de ilk sayfa bölümün çok sütunlu MÜDEK kayıt formudur.
    /// </summary>
    [HttpGet("rapor")]
    public async Task<IActionResult> Rapor(int id, string? bicim = null)
    {
        if (RaporBicimleri.Coz(bicim) is not { } b) return BadRequest(new { mesaj = RaporBicimleri.Hata });
        var liste = await Listele(id);
        if (liste.Value is not { } onlemler) return liste.Result!;
        var ders = await db.Dersler.AsNoTracking().Include(d => d.Bolum).ThenInclude(x => x.Fakulte)
            .Include(d => d.Egitmenler).ThenInclude(e => e.Kullanici).FirstAsync(d => d.Id == id);
        var ekip = await db.EgitmenMiAsync(id, User.KullaniciId());
        var oneriler = await db.IyilestirmeOnerileri.AsNoTracking().Include(o => o.Sinav)
            .Where(o => o.Sinav.DersId == id && (o.Durum == OneriDurumu.Kabul || o.Durum == OneriDurumu.Duzenlendi)
                        && (ekip || o.Sinav.RaporDurumu == RaporDurumu.Gonderildi || o.Sinav.RaporDurumu == RaporDurumu.Onaylandi))
            .OrderBy(o => o.Sinav.Tur).ThenBy(o => o.Sira).ToListAsync();
        if (b == RaporBicimi.Excel) return await ExcelAsync(id, onlemler, oneriler);
        var (icerik, mime, ad) = RaporCizici.Ciz(RaporIcerikleri.Iyilestirme(ders, oneriler, onlemler) with { Imzalar = await RaporImzalari.DersAsync(db, ders) }, b);
        return File(icerik, mime, ad);
    }

    private async Task<Ders?> GorulebilirDers(int id) =>
        await (await db.GorulebilirDerslerAsync(User.KullaniciId())).AsNoTracking().FirstOrDefaultAsync(d => d.Id == id);

    /// <summary>Dersin ekibi için null (sınırsız); birim yöneticileri için dönem raporu kendilerine açık olan aynı kodlu dersler</summary>
    private async Task<HashSet<int>?> AcikDersler(int id, string kod)
    {
        if (await db.EgitmenMiAsync(id, User.KullaniciId())) return null;
        var gorulebilir = (await db.GorulebilirDerslerAsync(User.KullaniciId())).Where(d => d.Kod == kod);
        return (await BirimErisimi.RaporuAcikDersler(gorulebilir, User.KullaniciId()).Select(d => d.Id).ToListAsync()).ToHashSet();
    }

    private async Task<bool> DuzenleyebilirMi(Onlem o)
    {
        var kullanici = User.KullaniciId();
        if (await db.EgitmenMiAsync(o.KaynakDersId, kullanici)) return true;
        var uygulama = await db.Dersler.Where(d => d.Kod == o.DersKodu && d.AkademikYil == o.UygulamaAkademikYil && d.Donem == o.UygulamaDonemi
                                                  && d.OgretimTuru == o.KaynakDers.OgretimTuru)
            .Select(d => d.Id).ToListAsync();
        foreach (var d in uygulama) if (await db.EgitmenMiAsync(d, kullanici)) return true;
        return false;
    }

    private async Task<OnlemBilgisi> Bilgi(Onlem o, HashSet<int>? acik = null)
    {
        var uygulamaDersi = await db.Dersler.AsNoTracking().Include(d => d.OgrenmeCiktilari)
            .Where(d => d.Kod == o.DersKodu && d.AkademikYil == o.UygulamaAkademikYil && d.Donem == o.UygulamaDonemi
                        && d.OgretimTuru == o.KaynakDers.OgretimTuru).FirstOrDefaultAsync();
        // Etki ve değerlendirme notu da uygulama döneminin sonucunu anlatır; o dönemin raporu gönderilmediyse birlikte gizlenir
        var sonucGizli = uygulamaDersi is not null && acik?.Contains(uygulamaDersi.Id) == false;
        decimal? sonraki = uygulamaDersi is null || sonucGizli ? null : await HedefBasarisi(uygulamaDersi.Id, o.HedefTuru, o.HedefNo);
        string? yeniAciklama = o.HedefTuru == OnlemHedefi.OgrenmeCiktisi ? uygulamaDersi?.OgrenmeCiktilari.FirstOrDefault(c => c.SiraNo == o.HedefNo)?.Aciklama : null;
        var tanimDegisti = yeniAciklama is not null && o.HedefAciklamasi is not null
                           && !string.Equals(yeniAciklama.Trim(), o.HedefAciklamasi.Trim(), StringComparison.OrdinalIgnoreCase);
        return new OnlemBilgisi(o.Id, o.KaynakDersId, KuralServisi.DonemAdi(o.KaynakDers.AkademikYil, o.KaynakDers.Donem), o.HedefTuru.ToString(), o.HedefNo,
            o.HedefAciklamasi, o.Sorun, o.Aciklama, o.Sorumlu, o.UygulamaAkademikYil, o.UygulamaDonemi.ToString(),
            KuralServisi.DonemAdi(o.UygulamaAkademikYil, o.UygulamaDonemi), o.OncekiBasari, o.OncekiBasariElle, sonraki,
            sonraki is { } s && o.OncekiBasari is { } p ? Math.Round(s - p, 1) : null, uygulamaDersi is not null, tanimDegisti,
            tanimDegisti ? yeniAciklama : null, o.Durum.ToString(), sonucGizli ? null : o.Etki?.ToString(), sonucGizli ? null : o.DegerlendirmeNotu, o.KaynakOneriId, o.OlusturanAdi,
            o.OlusturmaTarihi, await DuzenleyebilirMi(o));
    }

    /// <summary>Dersin dönem analizinden hedefin başarısı; dönem değerlendirmesi açık değilse veya hedef ölçülmediyse boş.</summary>
    private async Task<decimal?> HedefBasarisi(int dersId, OnlemHedefi hedef, int? no)
    {
        if (hedef == OnlemHedefi.Genel || no is null) return null;
        if (!analizler.TryGetValue(dersId, out var analiz))
        {
            var ders = await db.Dersler.AsNoTracking().Include(d => d.Sinavlar).Include(d => d.Bilesenler).FirstAsync(d => d.Id == dersId);
            analiz = null;
            if (DerslerController.DonemDegerlendirmeAcikMi(ders.Sinavlar, ders.Bilesenler))
            {
                try { analiz = await DonemAnalizServisi.HesaplaAsync(db, ders); }
                catch (InvalidOperationException) { }
            }
            analizler[dersId] = analiz;
        }
        return hedef == OnlemHedefi.OgrenmeCiktisi
            ? analiz?.Ciktilar.FirstOrDefault(c => c.SiraNo == no)?.DonemBasarisi
            : analiz?.ProgramCiktilari?.FirstOrDefault(p => p.SiraNo == no)?.BasariOrani;
    }

    private static string HedefMetni(Onlem o) => o.HedefTuru switch
    {
        OnlemHedefi.OgrenmeCiktisi => $"ÖÇ{o.HedefNo}",
        OnlemHedefi.ProgramCiktisi => $"PÇ{o.HedefNo}",
        _ => "Genel",
    };
}
