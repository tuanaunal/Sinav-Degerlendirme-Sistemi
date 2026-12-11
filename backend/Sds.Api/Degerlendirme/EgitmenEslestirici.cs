using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Degerlendirme;

/// <summary>Bologna'daki öğretim elemanı adının sistemdeki hesapla eşleşmesi.</summary>
/// <param name="Durum">Bulundu, Bulunamadi (sistemde bu adda öğretim elemanı yok) veya Belirsiz (aynı adda birden çok hesap)</param>
public record EgitmenEslesmesi(string Durum, int? KullaniciId, string? Ad);

/// <summary>
/// Bologna ders bilgi paketindeki koordinatör/öğretim elemanı adını sistemdeki öğretim elemanı hesabıyla eşleştirir. Unvanlar
/// ("Prof. Dr.", "Dr. Öğr. Üyesi", "Öğr. Gör."…), büyük/küçük harf ve Türkçe karakter farkları yok sayılır. Önce ad ve soyadın
/// tamamı, bulunamazsa ilk ad ve son soyad karşılaştırılır; aynı adda birden çok hesap varsa bölümdeki hesap tercih edilir, yine de
/// birden çoksa öneri yapılmaz (yanlış kişiyi atamamak için).
/// </summary>
public static class EgitmenEslestirici
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly HashSet<string> UnvanKelimeleri = ["uyesi", "gorevlisi", "prof", "doc", "dr", "ogr", "gor", "ars", "aras", "okt", "uzm"];

    /// <summary>"Dr. Öğr. Üyesi Züleyha YILMAZ ACAR" → "zuleyha yilmaz acar"</summary>
    public static string Anahtar(string ad)
    {
        var kucuk = ad.ToLower(Tr)
            .Replace('ç', 'c').Replace('ğ', 'g').Replace('ı', 'i').Replace('ö', 'o').Replace('ş', 's').Replace('ü', 'u')
            .Replace('â', 'a').Replace('î', 'i').Replace('û', 'u');
        var temiz = new StringBuilder();
        foreach (var c in kucuk) temiz.Append(char.IsLetter(c) ? c : ' ');
        return string.Join(' ', temiz.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(k => !UnvanKelimeleri.Contains(k)));
    }

    /// <summary>Ders verebilen etkin hesaplar (ad anahtarı, kimlik, görünen ad, bölüm)</summary>
    public static async Task<List<(string Anahtar, int Id, string Ad, int? BolumId)>> AdaylarAsync(SdsDbContext db) =>
        (await db.Kullanicilar.AsNoTracking()
            .Where(k => k.Aktif && (k.Rol == KullaniciRolu.OgretimUyesi || k.Rol == KullaniciRolu.BolumBaskani || k.Rol == KullaniciRolu.Dekanlik))
            .Select(k => new { k.Id, k.Unvan, k.Ad, k.Soyad, k.BolumId }).ToListAsync())
        .Select(k => (Anahtar(k.Ad + " " + k.Soyad), k.Id, $"{k.Unvan} {k.Ad} {k.Soyad}".Trim(), k.BolumId)).ToList();

    public static EgitmenEslesmesi? Bul(string? bolognaAdi, IReadOnlyList<(string Anahtar, int Id, string Ad, int? BolumId)> adaylar, int bolumId)
    {
        if (string.IsNullOrWhiteSpace(bolognaAdi)) return null;
        var a = Anahtar(bolognaAdi);
        if (a.Length == 0) return null;
        var esler = adaylar.Where(x => x.Anahtar == a).ToList();
        if (esler.Count == 0)
        {
            var k = a.Split(' ');
            if (k.Length >= 2)
                esler = adaylar.Where(x => x.Anahtar.Split(' ') is { Length: >= 2 } y && y[0] == k[0] && y[^1] == k[^1]).ToList();
        }
        if (esler.Count > 1 && esler.Count(x => x.BolumId == bolumId) == 1) esler = esler.Where(x => x.BolumId == bolumId).ToList();
        return esler.Count switch
        {
            0 => new EgitmenEslesmesi("Bulunamadi", null, null),
            1 => new EgitmenEslesmesi("Bulundu", esler[0].Id, esler[0].Ad),
            _ => new EgitmenEslesmesi("Belirsiz", null, null),
        };
    }
}
