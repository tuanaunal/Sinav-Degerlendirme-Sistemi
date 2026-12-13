using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Degerlendirme;

/// <summary>
/// KVKK işlemleri. Yönerge: "KVKK ve kurum bilgi güvenliği kurallarına uyulur." Öğrencinin kişisel verilerinin dökümü (bilgi talebi)
/// ve saklama süresi dolan veya silme talebinde bulunan öğrencinin kimliğinin anonimleştirilmesi. Anonimleştirmede numara ve ad
/// geri getirilemez biçimde değiştirilir; puanlar ders ve sınav istatistikleri bozulmasın diye kalır (kişiyle ilişkisi kopar).
/// </summary>
public static class KvkkServisi
{
    public const string AnonimAd = "Anonimleştirilmiş Öğrenci";

    public static string AnonimNo(int ogrenciId) => $"ANON-{ogrenciId:D7}";

    /// <summary>Öğrencinin kimliğini, numarası ve adının kopyalandığı tüm kayıtlarla birlikte anonimleştirir.</summary>
    public static async Task AnonimlestirAsync(SdsDbContext db, List<int> ogrenciIdleri)
    {
        var ogrenciler = await db.Ogrenciler.Where(o => ogrenciIdleri.Contains(o.Id) && o.AnonimlestirmeTarihi == null).ToListAsync();
        if (ogrenciler.Count == 0) return;
        var idler = ogrenciler.Select(o => o.Id).ToList();
        var eskiNolar = ogrenciler.ToDictionary(o => o.OgrenciNo, o => o.Id);

        var sonuclar = await db.SinavSonuclari.IgnoreQueryFilters().Where(s => idler.Contains(s.OgrenciId)).ToListAsync();
        foreach (var s in sonuclar)
        {
            if (s.OptikOgrenciNo is not null) s.OptikOgrenciNo = AnonimNo(s.OgrenciId);
            if (s.OptikAdSoyad is not null) s.OptikAdSoyad = AnonimAd;
        }
        var sonucIdleri = sonuclar.Select(s => s.Id).ToList();
        var sinavIdleri = sonuclar.Select(s => s.SinavId).Distinct().ToList();
        var nolar = eskiNolar.Keys.ToList();
        var optik = await db.OptikKayitlari.IgnoreQueryFilters()
            .Where(k => (k.SinavSonucuId != null && sonucIdleri.Contains(k.SinavSonucuId.Value)) || (sinavIdleri.Contains(k.SinavId) && nolar.Contains(k.OgrenciNo)))
            .ToListAsync();
        foreach (var k in optik)
        {
            var id = k.SinavSonucuId is { } sid ? sonuclar.First(s => s.Id == sid).OgrenciId : eskiNolar[k.OgrenciNo];
            k.OgrenciNo = AnonimNo(id);
            k.AdSoyad = AnonimAd;
        }
        // Not geçmişi değiştirilemez; veritabanı tetikleyicisi yalnızca kimlik alanlarının bu anonim değerlere çevrilmesine izin verir
        foreach (var n in await db.NotDegisiklikleri.Where(n => idler.Contains(n.OgrenciId)).ToListAsync())
        {
            n.OgrenciNo = AnonimNo(n.OgrenciId);
            n.AdSoyad = AnonimAd;
        }
        foreach (var o in ogrenciler)
        {
            o.OgrenciNo = AnonimNo(o.Id);
            o.AdSoyad = AnonimAd;
            o.AnonimlestirmeTarihi = DateTime.UtcNow;
        }
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Toplu anonimleştirmeye uygun öğrenciler: tüm kayıtları (sınav sonucu ve bileşen notu) arşivlenmiş dönemlerde olan ve en son
    /// dönemi <paramref name="yil"/> yıldan eski olan, henüz anonimleştirilmemiş öğrenciler.
    /// </summary>
    public static async Task<List<int>> UygunOgrencilerAsync(SdsDbContext db, int yil, int fakulteId)
    {
        var simdikiBaslangic = int.Parse(AkademikTakvim.AkademikYil(DateTime.Now)[..4]);
        var sinir = simdikiBaslangic - yil;
        var arsivDonemleri = await db.AkademikDonemler.Where(d => d.Durum == DonemDurumu.Arsiv).Select(d => new { d.AkademikYil, d.Donem }).ToListAsync();
        var kayitlar = await db.SinavSonuclari.IgnoreQueryFilters().Select(s => new { s.OgrenciId, s.Sinav.Ders.AkademikYil, s.Sinav.Ders.Donem, s.Sinav.Ders.Bolum.FakulteId })
            .Concat(db.BilesenNotlari.Select(n => new { n.OgrenciId, n.Bilesen.Ders.AkademikYil, n.Bilesen.Ders.Donem, n.Bilesen.Ders.Bolum.FakulteId }))
            .ToListAsync();
        var anonim = (await db.Ogrenciler.Where(o => o.AnonimlestirmeTarihi != null).Select(o => o.Id).ToListAsync()).ToHashSet();
        return kayitlar.GroupBy(k => k.OgrenciId)
            .Where(g => !anonim.Contains(g.Key)
                        && g.All(k => k.FakulteId == fakulteId && arsivDonemleri.Any(d => d.AkademikYil == k.AkademikYil && d.Donem == k.Donem) && int.Parse(k.AkademikYil[..4]) <= sinir))
            .Select(g => g.Key).ToList();
    }

    /// <summary>Öğrenci hakkında tutulan kişisel verilerin dökümü (KVKK m.11 bilgi talebi), Excel.</summary>
    public static async Task<byte[]> DokumAsync(SdsDbContext db, Ogrenci o)
    {
        var sonuclar = await db.SinavSonuclari.IgnoreQueryFilters().AsNoTracking().Include(s => s.Sinav).ThenInclude(s => s.Ders).Include(s => s.Eklemeler)
            .Where(s => s.OgrenciId == o.Id).OrderBy(s => s.Sinav.Ders.AkademikYil).ThenBy(s => s.Sinav.Ders.Kod).ThenBy(s => s.Sinav.Tur).ToListAsync();
        var bilesenler = await db.BilesenNotlari.AsNoTracking().Include(n => n.Bilesen).ThenInclude(b => b.Ders).Where(n => n.OgrenciId == o.Id).ToListAsync();
        var degisiklikler = await db.NotDegisiklikleri.AsNoTracking().Where(n => n.OgrenciId == o.Id).OrderBy(n => n.Tarih).ToListAsync();

        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet("Öğrenci");
        ws.Cell(1, 1).Value = "KİŞİSEL VERİ DÖKÜMÜ (KVKK m.11)";
        ws.Cell(1, 1).Style.Font.SetBold().Font.SetFontSize(13);
        string[][] bilgi =
        [
            ["Öğrenci No", o.OgrenciNo], ["Ad Soyad", o.AdSoyad], ["Döküm Tarihi", DateTime.Now.ToString("dd.MM.yyyy HH:mm", ResmiFormUretici.Tr)],
            ["İşlenen veriler", "Kimlik (numara, ad soyad), sınav cevapları ve puanları, bileşen notları, not değişikliği geçmişi"],
            ["İşleme amacı", "Ölçme-değerlendirme, öğrenme çıktısı ve program çıktısı analizi, akreditasyon (MÜDEK) raporlaması"],
            ["Erişim", "Yalnızca dersin öğretim elemanları kimlikli görür; toplu raporlarda kimlik gizlenir"],
        ];
        for (var i = 0; i < bilgi.Length; i++) { ws.Cell(3 + i, 1).Value = bilgi[i][0]; ws.Cell(3 + i, 2).Value = bilgi[i][1]; ws.Cell(3 + i, 1).Style.Font.SetBold(); }
        ws.Column(1).Width = 22; ws.Column(2).Width = 90;

        var s1 = wb.AddWorksheet("Sınav Sonuçları");
        string[] b1 = ["Ders Kodu", "Ders Adı", "Akademik Yıl", "Dönem", "Sınav", "Sınava Girdi", "Ham Puan", "Eklemeler", "Sınav Notu", "Maks. Puan"];
        for (var i = 0; i < b1.Length; i++) s1.Cell(1, i + 1).Value = b1[i];
        var r = 2;
        foreach (var s in sonuclar)
        {
            s1.Cell(r, 1).Value = s.Sinav.Ders.Kod; s1.Cell(r, 2).Value = s.Sinav.Ders.Ad; s1.Cell(r, 3).Value = s.Sinav.Ders.AkademikYil;
            s1.Cell(r, 4).Value = s.Sinav.Ders.Donem == Donem.Guz ? "Güz" : "Bahar"; s1.Cell(r, 5).Value = DonemAnalizServisi.SinavAdi(s.Sinav);
            s1.Cell(r, 6).Value = s.SinavaGirdi ? "Evet" : "Hayır"; s1.Cell(r, 7).Value = s.HamPuan; s1.Cell(r, 8).Value = s.Eklemeler.Sum(e => e.Puan);
            s1.Cell(r, 9).Value = s.SinavaGirdi ? s.DuzeltilmisPuan(s.Sinav.MaksimumPuan) : 0; s1.Cell(r, 10).Value = s.Sinav.MaksimumPuan;
            r++;
        }
        var s2 = wb.AddWorksheet("Bileşen Notları");
        string[] b2 = ["Ders Kodu", "Ders Adı", "Akademik Yıl", "Bileşen", "Puan"];
        for (var i = 0; i < b2.Length; i++) s2.Cell(1, i + 1).Value = b2[i];
        r = 2;
        foreach (var n in bilesenler)
        {
            s2.Cell(r, 1).Value = n.Bilesen.Ders.Kod; s2.Cell(r, 2).Value = n.Bilesen.Ders.Ad; s2.Cell(r, 3).Value = n.Bilesen.Ders.AkademikYil;
            s2.Cell(r, 4).Value = n.Bilesen.Ad; s2.Cell(r, 5).Value = n.Puan;
            r++;
        }
        var s3 = wb.AddWorksheet("Not Değişiklikleri");
        string[] b3 = ["Tarih", "Kapsam", "Eski Puan", "Yeni Puan", "Gerekçe", "Değiştiren"];
        for (var i = 0; i < b3.Length; i++) s3.Cell(1, i + 1).Value = b3[i];
        r = 2;
        foreach (var n in degisiklikler)
        {
            s3.Cell(r, 1).Value = n.Tarih.ToLocalTime().ToString("dd.MM.yyyy HH:mm", ResmiFormUretici.Tr); s3.Cell(r, 2).Value = n.Kapsam;
            s3.Cell(r, 3).Value = n.EskiPuan; s3.Cell(r, 4).Value = n.YeniPuan; s3.Cell(r, 5).Value = n.Gerekce; s3.Cell(r, 6).Value = n.KullaniciAdi;
            r++;
        }
        foreach (var w in new[] { s1, s2, s3 }) { w.Row(1).Style.Font.SetBold(); w.Columns().AdjustToContents(); }
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}
