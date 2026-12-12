using System.Globalization;
using System.Net;
using System.Text;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace Sds.Api.Degerlendirme.Raporlama;

/// <summary>
/// Rapor grafiklerini (sütun grafiği) tek bir SVG olarak çizer. PDF SVG'yi doğrudan, Word ve Excel aynı SVG'den üretilen resmi
/// kullanır; böylece grafik üç biçimde de aynıdır. Siyah-beyaz baskıda da okunsun diye tek renk ve sütun üstü değer kullanılır.
/// </summary>
internal static class RaporGrafikCizici
{
    public const float Yukseklik = 138;
    private const string Renk = "#1F3864";
    private const string Metin = "#222222";
    private const string Izgara = "#D0D0D0";

    /// <summary>Grafikleri verilen genişlikte (punto) yan yana çizer.</summary>
    public static string Svg(RaporGrafikleri g, float genislik)
    {
        var sb = new StringBuilder();
        sb.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{N(genislik)}\" height=\"{N(Yukseklik)}\" viewBox=\"0 0 {N(genislik)} {N(Yukseklik)}\" font-family=\"{RaporCizici.YaziTipi}\">");
        const float bosluk = 14;
        var en = (genislik - bosluk * (g.Grafikler.Length - 1)) / g.Grafikler.Length;
        for (var i = 0; i < g.Grafikler.Length; i++) Tek(sb, g.Grafikler[i], i * (en + bosluk), en);
        return sb.Append("</svg>").ToString();
    }

    public static byte[] Png(RaporGrafikleri g, float genislik)
    {
        var svg = Svg(g, genislik);
        return Document.Create(d => d.Page(p =>
        {
            p.Size(genislik, Yukseklik);
            p.Content().Svg(svg);
        })).GenerateImages(new ImageGenerationSettings { RasterDpi = 220, ImageFormat = ImageFormat.Png }).First();
    }

    private static void Tek(StringBuilder sb, RaporGrafigi g, float x0, float en)
    {
        const float ust = 28, alt = Yukseklik - 18;
        var sol = x0 + 24;
        var sag = x0 + en - 4;
        var enBuyuk = g.Yuzde ? 100m : Tavan(g.Veri.Select(v => v.Deger).DefaultIfEmpty(0).Max());
        float Y(decimal d) => alt - (float)(Math.Clamp(d, 0, enBuyuk) / enBuyuk) * (alt - ust);

        Yaz(sb, x0 + en / 2, 10, g.Baslik, 9, "middle", true);
        foreach (var d in new[] { 0m, enBuyuk / 2, enBuyuk })
        {
            Cizgi(sb, sol, Y(d), sag, d == 0 ? Metin : Izgara, d == 0 ? 0.8f : 0.5f);
            Yaz(sb, sol - 4, Y(d) + 2.5f, d.ToString("0.#", ResmiFormUretici.Tr), 7, "end");
        }

        var n = g.Veri.Count;
        if (n == 0) return;
        var aralik = (sag - sol) / n;
        var sutun = Math.Min(26, aralik * 0.62f);
        // Çok sütunda (ör. 60 soru) yazılar üst üste binmesin diye etiketler seyreltilir
        var adim = Math.Max(1, (int)Math.Ceiling(15 / aralik));
        var boyut = aralik < 24 ? 6.5f : 7.5f;
        for (var i = 0; i < n; i++)
        {
            var (etiket, deger) = g.Veri[i];
            var orta = sol + aralik * (i + 0.5f);
            var y = Y(deger);
            if (alt - y > 0) sb.Append($"<rect x=\"{N(orta - sutun / 2)}\" y=\"{N(y)}\" width=\"{N(sutun)}\" height=\"{N(alt - y)}\" fill=\"{Renk}\"/>");
            if (i % adim != 0) continue;
            Yaz(sb, orta, y - 2.5f, deger.ToString(g.Yuzde ? "0" : "0.#", ResmiFormUretici.Tr), boyut, "middle");
            Yaz(sb, orta, alt + 9, etiket, boyut, "middle");
        }
        if (g.Esik is { } esik) Cizgi(sb, sol, Y(esik), sag, "#A61C1C", 1, "4 3");
    }

    /// <summary>Öğrenci sayısı ekseninin üst sınırı: en büyük değeri aşan ilk yuvarlak sayı.</summary>
    private static decimal Tavan(decimal enBuyuk)
    {
        if (enBuyuk <= 2) return 2;
        var us = (decimal)Math.Pow(10, Math.Floor(Math.Log10((double)enBuyuk)));
        return new[] { 1m, 2, 4, 6, 8, 10 }.Select(k => k * us).First(k => k >= enBuyuk);
    }

    private static void Cizgi(StringBuilder sb, float x1, float y, float x2, string renk, float kalinlik, string? kesik = null) =>
        sb.Append($"<line x1=\"{N(x1)}\" y1=\"{N(y)}\" x2=\"{N(x2)}\" y2=\"{N(y)}\" stroke=\"{renk}\" stroke-width=\"{N(kalinlik)}\"{(kesik is null ? "" : $" stroke-dasharray=\"{kesik}\"")}/>");

    private static void Yaz(StringBuilder sb, float x, float y, string metin, float boyut, string hiza, bool kalin = false) =>
        sb.Append($"<text x=\"{N(x)}\" y=\"{N(y)}\" font-size=\"{N(boyut)}\" text-anchor=\"{hiza}\" fill=\"{Metin}\"{(kalin ? " font-weight=\"bold\"" : "")}>{WebUtility.HtmlEncode(metin)}</text>");

    private static string N(float f) => f.ToString("0.##", CultureInfo.InvariantCulture);
}
