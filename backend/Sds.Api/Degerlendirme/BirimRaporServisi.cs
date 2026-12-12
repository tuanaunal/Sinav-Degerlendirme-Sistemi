using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Degerlendirme;

/// <summary>Bir dersin değerlendirme sürecindeki bir adım (ör. "Vize sınavı", "Ödev notları").</summary>
public record TamamlanmaKalemi(string Ad, bool Tamam, string? Ayrinti = null);

/// <summary>Bir dersin tamamlanma durumu ve dönem sonuçları (dönem değerlendirmesi açık değilse sonuçlar boştur).</summary>
public record DersTamamlanma(
    int DersId, string Kod, string Ad, string Donem, int Sinif, string OgretimTuru, int BolumId, string Bolum, List<string> Egitmenler,
    List<TamamlanmaKalemi> Kalemler, int TamamlanmaYuzdesi, bool Tamamlandi,
    int? OgrenciSayisi, decimal? Ortalama, decimal? BasariOrani, int OlculenCikti, int HedefAltiCikti);

/// <summary>Bölüm özeti. Ortalama ve başarı oranı, değerlendirmesi açık derslerin öğrenci sayısıyla ağırlıklı ortalamasıdır.</summary>
public record BolumRaporOzeti(
    int BolumId, string Bolum, string? Baskan, int DersSayisi, int TamamlananDers, int TamamlanmaYuzdesi,
    int OgrenciSayisi, decimal? Ortalama, decimal? BasariOrani, int OlculenCikti, int HedefAltiCikti);

/// <summary>Bölüm program çıktısının, katkı veren derslerdeki başarılarının ortalaması.</summary>
public record BirimProgramCiktisi(int BolumId, string Bolum, int SiraNo, string Aciklama, int DersSayisi, decimal? Ortalama, decimal Esik, bool HedefAltinda,
    List<string> Dersler);

public record BirimRaporu(
    string Kapsam, string Rol, string Fakulte, int? BolumId, string AkademikYil, string? Donem, List<string> Yillar,
    List<SecenekBolum> TumBolumler, BolumRaporOzeti Genel, List<BolumRaporOzeti> Bolumler, List<DersTamamlanma> Dersler,
    List<BirimProgramCiktisi> ProgramCiktilari);

public record SecenekBolum(int Id, string Ad);

/// <summary>
/// Bölüm ve fakülte raporu. Yönerge: bölüm başkanı "bölüm raporlarını ve değerlendirmelerin tamamlanmasını izler"; dekanlık
/// "fakülte/bölüm raporlarını izler". Öğrenci kimliği içermez; sayılar her dersin dönem değerlendirmesinden (ekrandakiyle aynı)
/// alınır.
/// </summary>
public static class BirimRaporServisi
{
    public const string KapsamHatasi = "Hesabınız bir bölüme veya fakülteye bağlı değil. Bilgi işleme başvurun.";

    /// <summary>Kullanıcının görebildiği bölümler: bölüm başkanı kendi bölümü, dekanlık fakültesinin tüm bölümleri.</summary>
    public static async Task<(Kullanici Kullanici, List<Bolum> Bolumler)> KapsamAsync(SdsDbContext db, int kullaniciId)
    {
        var k = await db.Kullanicilar.AsNoTracking().Include(x => x.Bolum).ThenInclude(b => b!.Fakulte).Include(x => x.Fakulte)
            .FirstAsync(x => x.Id == kullaniciId);
        var sorgu = k.Rol == KullaniciRolu.Dekanlik ? db.Bolumler.Where(b => b.FakulteId == k.FakulteId) : db.Bolumler.Where(b => b.Id == k.BolumId);
        return (k, await sorgu.AsNoTracking().Include(b => b.Fakulte).OrderBy(b => b.Ad).ToListAsync());
    }

    /// <summary>Dersin değerlendirme adımları: eğitmen, plan bileşenleri (sınav veya not girişi), soru–çıktı eşleştirmesi, dönem değerlendirmesi.</summary>
    public static List<TamamlanmaKalemi> Kalemler(Ders d, ISet<int> eslesmeliSinavlar)
    {
        var kalemler = new List<TamamlanmaKalemi> { new("Öğretim elemanı", d.Egitmenler.Count > 0, d.Egitmenler.Count > 0 ? null : "Atanmadı") };
        var tamam = d.Sinavlar.Where(s => s.Durum == SinavDurumu.Tamamlandi).ToList();
        string GirisDurumu(SinavTuru tur) =>
            d.Sinavlar.FirstOrDefault(s => s.Tur == tur && s.BilesenId == null) is { } s ? (s.Durum == SinavDurumu.Tamamlandi ? "" : $"giriş {s.TamamlananAdim}/5 adımda") : "girilmedi";

        var plan = d.Bilesenler.OrderBy(b => b.SiraNo).ToList();
        if (plan.Count == 0) plan = [new DegerlendirmeBileseni { Tur = BilesenTuru.Vize, Ad = "Vize" }, new DegerlendirmeBileseni { Tur = BilesenTuru.Final, Ad = "Final" }];
        foreach (var b in plan)
            switch (b.Tur)
            {
                case BilesenTuru.Vize:
                    kalemler.Add(new($"{b.Ad} sınavı", tamam.Any(s => s.Tur == SinavTuru.Vize), NullIfEmpty(GirisDurumu(SinavTuru.Vize))));
                    break;
                case BilesenTuru.Final:
                    var finalTamam = tamam.Any(s => s.Tur is SinavTuru.Final or SinavTuru.Butunleme);
                    kalemler.Add(new($"{b.Ad} sınavı", finalTamam, finalTamam ? null : GirisDurumu(SinavTuru.Final)));
                    break;
                default:
                    // Bileşenin sınavı varsa sınavın tamamlanması, yoksa Excel'den not girilmesi beklenir
                    if (d.Sinavlar.FirstOrDefault(s => s.BilesenId == b.Id && b.Id != 0) is { } bs)
                        kalemler.Add(new($"{b.Ad} sınavı", bs.Durum == SinavDurumu.Tamamlandi,
                            bs.Durum == SinavDurumu.Tamamlandi ? null : $"giriş {bs.TamamlananAdim}/5 adımda"));
                    else
                        kalemler.Add(new($"{b.Ad} notları", b.Notlar.Count > 0, b.Notlar.Count > 0 ? null : "girilmedi"));
                    break;
            }

        var eslesmesiz = tamam.Where(s => !eslesmeliSinavlar.Contains(s.Id)).Select(s => DonemAnalizServisi.SinavAdi(s)).ToList();
        kalemler.Add(new("Soru–çıktı eşleştirmesi", tamam.Count > 0 && eslesmesiz.Count == 0,
            tamam.Count == 0 ? "tamamlanan sınav yok" : eslesmesiz.Count > 0 ? $"eksik: {string.Join(", ", eslesmesiz)}" : null));
        var acik = DerslerController.DonemDegerlendirmeAcikMi(d.Sinavlar, d.Bilesenler);
        kalemler.Add(new("Dönem değerlendirmesi", acik, acik ? null : "harf notları oluşmadı"));
        // Rapor oluşturulduğu anda resmî sayılmaz: öğretim elemanı bölüm başkanlığına gönderir, bölüm başkanı onaylar
        kalemler.Add(new("Rapor bölüm başkanlığına gönderildi", RaporDurumlari.BirimeAcik(d.DonemRaporDurumu),
            d.DonemRaporDurumu switch { RaporDurumu.Onaylandi => "onaylandı", RaporDurumu.Gonderildi => "onay bekliyor",
                RaporDurumu.RevizyonIstendi => "revizyon istendi", _ => "taslak" }));
        return kalemler;
    }

    private static string? NullIfEmpty(string s) => s.Length == 0 ? null : s;

    public static async Task<BirimRaporu> HesaplaAsync(SdsDbContext db, Kullanici k, List<Bolum> kapsam, string? akademikYil, Donem? donem, int? bolumId)
    {
        var bolumler = bolumId is { } bid ? kapsam.Where(b => b.Id == bid).ToList() : kapsam;
        var bolumIdleri = bolumler.Select(b => b.Id).ToList();
        var kapsamIdleri = kapsam.Select(b => b.Id).ToList();

        var guncel = await db.AkademikDonemler.Where(d => d.Guncel).Select(d => d.AkademikYil).FirstOrDefaultAsync() ?? AkademikTakvim.AkademikYil(DateTime.Now);
        var yil = akademikYil ?? guncel;
        var yillar = await db.Dersler.Where(d => kapsamIdleri.Contains(d.BolumId)).Select(d => d.AkademikYil)
            .Union(db.AkademikDonemler.Select(d => d.AkademikYil)).Distinct().ToListAsync();
        if (!yillar.Contains(guncel)) yillar.Add(guncel);

        var dersler = await db.Dersler.AsNoTracking()
            .Where(d => bolumIdleri.Contains(d.BolumId) && d.AkademikYil == yil && (donem == null || d.Donem == donem))
            .Include(d => d.Egitmenler).ThenInclude(e => e.Kullanici).Include(d => d.Sinavlar).Include(d => d.Bilesenler).ThenInclude(b => b.Notlar)
            .OrderBy(d => d.Donem).ThenBy(d => d.Sinif).ThenBy(d => d.Kod).AsSplitQuery().ToListAsync();
        var dersIdleri = dersler.Select(d => d.Id).ToList();
        var eslesmeli = (await db.SoruOgrenmeCiktilari.Where(e => dersIdleri.Contains(e.Sinav.DersId)).Select(e => e.SinavId).Distinct().ToListAsync()).ToHashSet();
        var baskanlar = await db.Kullanicilar.AsNoTracking()
            .Where(x => x.Rol == KullaniciRolu.BolumBaskani && x.Aktif && x.BolumId != null && bolumIdleri.Contains(x.BolumId.Value)).ToListAsync();

        var satirlar = new List<DersTamamlanma>();
        var pcToplama = new Dictionary<(int Bolum, int SiraNo), (string Aciklama, decimal Esik, List<(string Ders, decimal? Basari)> Basarilar)>();
        foreach (var d in dersler)
        {
            var kalemler = Kalemler(d, eslesmeli);
            int? ogrenci = null; decimal? ortalama = null, basari = null; int olculen = 0, hedefAlti = 0;
            // Sonuçlar yalnızca bölüm başkanlığına gönderilmiş dönem raporlarından alınır (taslak resmî rapor sayılmaz). Rapora bakan
            // kişinin kendi taslakları da sayılmaz; aynı dönemin bölüm ve fakülte raporları herkeste aynı toplamı gösterir.
            if (DerslerController.DonemDegerlendirmeAcikMi(d.Sinavlar, d.Bilesenler) && RaporDurumlari.BirimeAcik(d.DonemRaporDurumu))
            {
                try
                {
                    var a = await DonemAnalizServisi.HesaplaAsync(db, d);
                    var esik = (await KuralServisi.DersIcinAsync(db, d)).CiktiBasariEsigi;
                    (ogrenci, ortalama, basari) = (a.Ozet.Toplam, a.Ozet.AgirlikliOrtalama, a.Ozet.BasariOrani);
                    olculen = a.Ciktilar.Count(c => c.DonemBasarisi.HasValue);
                    hedefAlti = a.Ciktilar.Count(c => c.DonemBasarisi < esik);
                    foreach (var p in a.ProgramCiktilari ?? [])
                    {
                        var anahtar = (d.BolumId, p.SiraNo);
                        if (!pcToplama.TryGetValue(anahtar, out var t)) pcToplama[anahtar] = t = (p.Aciklama, p.Esik, []);
                        t.Basarilar.Add(($"{d.Kod} {d.Ad}", p.BasariOrani));
                    }
                }
                catch (InvalidOperationException) { }
            }
            var yapilan = kalemler.Count(x => x.Tamam);
            satirlar.Add(new DersTamamlanma(d.Id, d.Kod, d.Ad, d.Donem.ToString(), d.Sinif, d.OgretimTuru.ToString(), d.BolumId,
                bolumler.First(b => b.Id == d.BolumId).Ad, d.Egitmenler.OrderBy(e => e.Gorev).Select(e => e.Kullanici.TamAd).ToList(),
                kalemler, (int)Math.Round(100m * yapilan / kalemler.Count), yapilan == kalemler.Count, ogrenci, ortalama, basari, olculen, hedefAlti));
        }

        BolumRaporOzeti Ozet(int id, string ad, string? baskan, List<DersTamamlanma> l)
        {
            var sonuclu = l.Where(x => x.OgrenciSayisi > 0).ToList();
            var n = sonuclu.Sum(x => x.OgrenciSayisi!.Value);
            decimal? Agirlikli(Func<DersTamamlanma, decimal?> f)
            {
                var v = sonuclu.Where(x => f(x).HasValue).ToList();
                var m = v.Sum(x => x.OgrenciSayisi!.Value);
                return m == 0 ? null : Math.Round(v.Sum(x => f(x)!.Value * x.OgrenciSayisi!.Value) / m, 2);
            }
            var kalemSayisi = l.Sum(x => x.Kalemler.Count);
            return new BolumRaporOzeti(id, ad, baskan, l.Count, l.Count(x => x.Tamamlandi),
                kalemSayisi == 0 ? 0 : (int)Math.Round(100m * l.Sum(x => x.Kalemler.Count(c => c.Tamam)) / kalemSayisi),
                n, Agirlikli(x => x.Ortalama), Agirlikli(x => x.BasariOrani), l.Sum(x => x.OlculenCikti), l.Sum(x => x.HedefAltiCikti));
        }

        var bolumOzetleri = bolumler.Select(b => Ozet(b.Id, b.Ad, baskanlar.FirstOrDefault(x => x.BolumId == b.Id)?.TamAd,
            satirlar.Where(x => x.BolumId == b.Id).ToList())).ToList();
        var fakulte = kapsam.FirstOrDefault()?.Fakulte.Ad ?? "";
        var kapsamAdi = bolumler.Count == 1 && (k.Rol != KullaniciRolu.Dekanlik || bolumId is not null) ? $"{bolumler[0].Ad} Bölümü" : fakulte;
        var genel = Ozet(0, kapsamAdi, bolumler.Count == 1 ? bolumOzetleri[0].Baskan : null, satirlar);

        var pcler = pcToplama.OrderBy(x => bolumler.FindIndex(b => b.Id == x.Key.Bolum)).ThenBy(x => x.Key.SiraNo).Select(x =>
        {
            var olculen = x.Value.Basarilar.Where(b => b.Basari.HasValue).ToList();
            decimal? ort = olculen.Count == 0 ? null : Math.Round(olculen.Average(b => b.Basari!.Value), 1);
            return new BirimProgramCiktisi(x.Key.Bolum, bolumler.First(b => b.Id == x.Key.Bolum).Ad, x.Key.SiraNo, x.Value.Aciklama, x.Value.Basarilar.Count,
                ort, x.Value.Esik, ort < x.Value.Esik, x.Value.Basarilar.Select(b => b.Ders).ToList());
        }).ToList();

        return new BirimRaporu(kapsamAdi, k.Rol.ToString(), fakulte, bolumId, yil, donem?.ToString(), yillar.OrderDescending().ToList(),
            kapsam.Select(b => new SecenekBolum(b.Id, b.Ad)).ToList(), genel, bolumOzetleri, satirlar, pcler);
    }
}
