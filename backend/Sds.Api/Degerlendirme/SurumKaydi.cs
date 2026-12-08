using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Degerlendirme;

/// <summary>Cevap anahtarının bir sürümdeki hâli (yalnızca test soruları; klasik soruların puanı not dosyasından gelir).</summary>
public record AnahtarGoruntusu(int SoruSayisi, decimal MaksimumPuan, int KitapcikSayisi, bool PuanlariDinamikDagit, bool BirdenFazlaDogruKabul,
    List<SoruPuani> Sorular, List<KitapcikCevaplari> Kitapciklar);

public record CevapAnahtariSurumBilgisi(int SurumNo, DateTime Tarih, string KaydedenAdi, string? Gerekce, string Ozet, AnahtarGoruntusu? Anahtar);
public record OptikSablonSurumBilgisi(int SurumNo, DateTime Tarih, string DegistirenAdi, string SablonAdi, string Ozet);

/// <summary>Cevap anahtarı ve optik şablon sürümlerinin yazılması. Yalnızca içerik değiştiyse yeni sürüm eklenir; SaveChanges çağırana aittir.</summary>
public static class SurumKaydi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static AnahtarGoruntusu? AnahtarCoz(string json) => JsonSerializer.Deserialize<AnahtarGoruntusu>(json, Json);

    /// <summary>Kayıttan sonraki cevap anahtarının görüntüsü (veritabanında izlenen kayıtlardan değil, verilen listelerden).</summary>
    public static AnahtarGoruntusu Goruntu(Sinav sinav, IEnumerable<SinavSorusu> sorular, IEnumerable<KitapcikSorusu> anahtar)
    {
        var test = sorular.Where(q => !q.Klasik).OrderBy(q => q.SoruNo).ToList();
        return new AnahtarGoruntusu(test.Count, test.Sum(q => q.Puan), sinav.KitapcikSayisi, sinav.PuanlariDinamikDagit, sinav.BirdenFazlaDogruKabul,
            test.Select(q => new SoruPuani(q.SoruNo, q.Puan, q.Iptal)).ToList(),
            anahtar.GroupBy(k => k.Kitapcik).OrderBy(g => g.Key)
                .Select(g => new KitapcikCevaplari(g.Key, g.OrderBy(k => k.SoruNo).Select(k => k.DogruCevap).ToList())).ToList());
    }

    /// <summary>Anahtar önceki sürümden farklıysa yeni sürüm ekler; eklenmişse sürüm numarasını döner.</summary>
    public static async Task<int?> CevapAnahtariAsync(SdsDbContext db, Sinav sinav, AnahtarGoruntusu yeni, int? kullaniciId, string kullaniciAdi, string? gerekce)
    {
        var son = await db.CevapAnahtariSurumleri.AsNoTracking().Where(s => s.SinavId == sinav.Id).OrderByDescending(s => s.SurumNo).FirstOrDefaultAsync();
        var json = JsonSerializer.Serialize(yeni, Json);
        if (son?.AnahtarJson == json) return null;
        var onceki = son is null ? null : JsonSerializer.Deserialize<AnahtarGoruntusu>(son.AnahtarJson, Json);
        var surum = new CevapAnahtariSurumu
        {
            SinavId = sinav.Id, SurumNo = (son?.SurumNo ?? 0) + 1, KaydedenId = kullaniciId, KaydedenAdi = kullaniciAdi,
            Gerekce = string.IsNullOrWhiteSpace(gerekce) ? null : gerekce.Trim(), Ozet = AnahtarFarki(onceki, yeni), AnahtarJson = json,
        };
        db.CevapAnahtariSurumleri.Add(surum);
        return surum.SurumNo;
    }

    /// <summary>İki anahtar arasındaki farkın okunabilir özeti.</summary>
    public static string AnahtarFarki(AnahtarGoruntusu? once, AnahtarGoruntusu sonra)
    {
        if (once is null) return $"İlk sürüm: {sonra.SoruSayisi} soru, {sonra.KitapcikSayisi} kitapçık";
        var farklar = new List<string>();
        if (once.SoruSayisi != sonra.SoruSayisi) farklar.Add($"Soru sayısı {once.SoruSayisi} → {sonra.SoruSayisi}");
        if (once.KitapcikSayisi != sonra.KitapcikSayisi) farklar.Add($"Kitapçık sayısı {once.KitapcikSayisi} → {sonra.KitapcikSayisi}");
        if (once.BirdenFazlaDogruKabul != sonra.BirdenFazlaDogruKabul) farklar.Add(sonra.BirdenFazlaDogruKabul ? "Birden fazla doğru kabul edildi" : "Birden fazla doğru kaldırıldı");
        foreach (var q in sonra.Sorular)
        {
            var e = once.Sorular.FirstOrDefault(x => x.SoruNo == q.SoruNo);
            if (e is null) continue;
            if (e.Iptal != q.Iptal) farklar.Add($"S{q.SoruNo} {(q.Iptal ? "iptal edildi" : "iptali kaldırıldı")}");
            if (e.Puan != q.Puan) farklar.Add($"S{q.SoruNo} puanı {e.Puan:0.##} → {q.Puan:0.##}");
        }
        foreach (var k in sonra.Kitapciklar)
        {
            var e = once.Kitapciklar.FirstOrDefault(x => x.Kitapcik == k.Kitapcik);
            if (e is null) { farklar.Add($"{k.Kitapcik} kitapçığı eklendi"); continue; }
            for (var i = 0; i < Math.Min(e.Cevaplar.Count, k.Cevaplar.Count); i++)
                if (e.Cevaplar[i] != k.Cevaplar[i])
                    farklar.Add($"S{i + 1} ({k.Kitapcik}): {(e.Cevaplar[i] is { Length: > 0 } a ? a : "boş")} → {(k.Cevaplar[i] is { Length: > 0 } b ? b : "boş")}");
        }
        if (farklar.Count == 0) return "Değişiklik (ayar)";
        return farklar.Count <= 12 ? string.Join("; ", farklar) : $"{string.Join("; ", farklar.Take(12))}; ve {farklar.Count - 12} değişiklik daha";
    }

    /// <summary>Şablonun güncel alanları son sürümden farklıysa (veya hiç sürüm yoksa) yeni sürüm ekler; güncel sürümü döner.</summary>
    public static async Task<OptikSablonSurumu> OptikSablonAsync(SdsDbContext db, OptikSablon sablon, string kullaniciAdi)
    {
        var alanlar = sablon.Alanlar.OrderBy(a => a.Alan).Select(a => new { alan = a.Alan.ToString(), baslangic = a.Baslangic, bitis = a.Bitis }).ToList();
        var json = JsonSerializer.Serialize(alanlar, Json);
        var son = await db.OptikSablonSurumleri.Where(s => s.SablonId == sablon.Id).OrderByDescending(s => s.SurumNo).FirstOrDefaultAsync();
        if (son is not null && son.AlanlarJson == json && son.SablonAdi == sablon.Ad) return son;
        var yeni = new OptikSablonSurumu
        {
            SablonId = sablon.Id, SablonAdi = sablon.Ad, SurumNo = (son?.SurumNo ?? 0) + 1, DegistirenAdi = kullaniciAdi,
            AlanlarJson = json, Ozet = AlanOzeti(sablon.Alanlar),
        };
        db.OptikSablonSurumleri.Add(yeni);
        return yeni;
    }

    private static string AlanOzeti(IEnumerable<OptikFormAlani> alanlar) => string.Join(" · ", alanlar.OrderBy(a => a.Baslangic).Select(a =>
        $"{a.Alan switch { OptikAlan.OgrenciNo => "No", OptikAlan.AdSoyad => "Ad", OptikAlan.KitapcikTuru => "Kitapçık", OptikAlan.SinavTuru => "Tür", _ => "Cevaplar" }} " +
        (a.Bitis is { } b ? (b == a.Baslangic ? $"{a.Baslangic + 1}" : $"{a.Baslangic + 1}–{b + 1}") : $"{a.Baslangic + 1}→")));
}
