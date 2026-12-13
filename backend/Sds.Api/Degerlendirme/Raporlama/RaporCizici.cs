using ClosedXML.Excel;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using QuestPDF.Drawing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using A = DocumentFormat.OpenXml.Drawing;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace Sds.Api.Degerlendirme.Raporlama;

/// <summary>
/// Rapor modelini PDF (QuestPDF), Word (OpenXML) ve Excel (ClosedXML) olarak resmî belge düzeninde çizer: ilk sayfada antet (logo, T.C.,
/// üniversite, fakülte, bölüm, rapor adı), sonraki sayfalarda tek satırlık kısa başlık, numaralı bölümler, siyah-gri tablolar,
/// grafikler ve sonda imza alanı. Üç biçimde de aynı içerik aynı sırayla yer alır.
/// </summary>
public static class RaporCizici
{
    private const string BaslikZemin = "E7E6E6";
    private const string Kenar = "7F7F7F";
    private const string Soluk = "555555";
    private const string YaziTipiAdi = "Times New Roman";
    private const string ImzaTarihi = "…… / …… / 20……";

    /// <summary>
    /// PDF'in yazı tipi: Times New Roman (Windows), yoksa aynı harf genişliklerine sahip Liberation Serif (Linux sunucuda
    /// fonts-liberation paketi), o da yoksa QuestPDF ile gelen Lato. Böylece yazı tipi eksik sunucuda da rapor üretilir.
    /// </summary>
    internal static readonly string YaziTipi;

    static RaporCizici()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        QuestPDF.Settings.UseSystemFonts = true;
        var yuklu = FontManager.GetSystemFonts().Select(f => f.FamilyName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        YaziTipi = new[] { YaziTipiAdi, "Liberation Serif" }.FirstOrDefault(yuklu.Contains) ?? "Lato";
    }

    public static (byte[] Icerik, string Mime, string DosyaAdi) Ciz(RaporBelgesi r, RaporBicimi bicim)
    {
        var icerik = bicim switch
        {
            RaporBicimi.Pdf => Pdf(r),
            RaporBicimi.Word => Word(r),
            _ => Excel(r),
        };
        return (icerik, RaporBicimleri.Mime(bicim), $"{r.DosyaAdi}.{RaporBicimleri.Uzanti(bicim)}");
    }

    // ---------------------------------------------------------------------------------------------------------------- Ortak düzen

    private static string BolumBasligi(RaporBelgesi r, int i) => $"{i + 1}. {r.Bolumler[i].Baslik.ToUpper(ResmiFormUretici.Tr)}";

    private static string TarihMetni(RaporBelgesi r) => $"Rapor tarihi: {r.UstBilgi.RaporTarihi.ToString("dd.MM.yyyy", ResmiFormUretici.Tr)}";

    /// <summary>Ad–değer çiftlerini satırlara böler: kısa değerler ikişer yan yana, uzun değer (ve tek kalan) bütün satırı kaplar.</summary>
    private static List<(string Ad, string Deger)[]> Satirla(List<(string Ad, string Deger)> ciftler)
    {
        var satirlar = new List<(string, string)[]>();
        (string, string)? bekleyen = null;
        foreach (var c in ciftler)
        {
            if (c.Deger.Length > 60)
            {
                if (bekleyen is { } tek) satirlar.Add([tek]);
                bekleyen = null;
                satirlar.Add([c]);
            }
            else if (bekleyen is { } ilk)
            {
                satirlar.Add([ilk, c]);
                bekleyen = null;
            }
            else bekleyen = c;
        }
        if (bekleyen is { } son) satirlar.Add([son]);
        return satirlar;
    }

    private static readonly string[] MetinSutunlari =
        ["AD SOYAD", "DERS", "ÖĞRETİM ELEMANI", "BÖLÜM", "BÖLÜM BAŞKANI", "SINAV", "BİLEŞEN", "GRUP", "AÇIKLAMA", "DEĞERLENDİRME", "EKSİK ADIMLAR",
         "KULLANICI", "HEDEF", "AYRINTI", "İŞLEM", "GEREKÇE", "YAPAN", "SORU", "ÖĞRENME ÇIKTISI", "PROGRAM ÇIKTISI", "TÜR"];

    /// <summary>Sayı ve kısa değer sütunları ortalanır; ad ve açıklama sütunları sola yaslanır.</summary>
    private static bool[] OrtaliSutunlar(RaporTablosu t) => Enumerable.Range(0, t.Basliklar.Length).Select(i =>
    {
        var degerler = t.Satirlar.Select(s => s.ElementAtOrDefault(i) ?? "").ToList();
        return degerler.All(v => v.Length <= 26 && !v.Contains('\n')) && (!MetinSutunlari.Contains(t.Basliklar[i]) || !degerler.Any(v => v.Any(char.IsLetter)));
    }).ToArray();

    /// <summary>
    /// Sütunların gerçek genişliği (punto). Başlığındaki en uzun sözcük sığmayan sütun genişletilir (sözcük ortasından bölünmesin),
    /// fark öteki sütunlardan oranlarına göre alınır.
    /// </summary>
    private static float[] SutunGenislikleri(RaporTablosu t, float genislik, float boyut)
    {
        var oran = Genislikler(t);
        var enAz = t.Basliklar.Select(b => b.Split(' ').Max(x => x.Length) * boyut * 0.74f + 7).ToArray();
        if (enAz.Sum() >= genislik) return oran.Select(x => genislik * x / oran.Sum()).ToArray();
        var sabit = new bool[oran.Length];
        while (true)
        {
            var kalan = genislik - enAz.Where((_, i) => sabit[i]).Sum();
            var toplam = oran.Where((_, i) => !sabit[i]).Sum();
            var en = oran.Select((x, i) => sabit[i] ? enAz[i] : kalan * x / toplam).ToArray();
            var dar = Enumerable.Range(0, en.Length).Where(i => !sabit[i] && en[i] < enAz[i]).ToList();
            if (dar.Count == 0) return en;
            foreach (var i in dar) sabit[i] = true;
        }
    }

    private static float[] Genislikler(RaporTablosu t) =>
        Enumerable.Range(0, t.Basliklar.Length).Select(i => t.Genislikler?.ElementAtOrDefault(i) is > 0 and var g ? g : 1f).ToArray();

    // ------------------------------------------------------------------------------------------------------------------ PDF

    /// <summary>Dosya özellikleri (PDF, Word, Excel): görüntüleyicinin başlığında ve belge bilgisinde görünür.</summary>
    private static (string Baslik, string Konu, string Yazar) DosyaBilgisi(RaporBelgesi r) =>
        (r.UstBilgi.Ders.Length > 0 ? $"{r.Baslik} - {r.UstBilgi.Ders}" : r.Baslik, $"{r.UstBilgi.AkademikYil} {r.UstBilgi.Donem}".Trim(),
            $"Selçuk Üniversitesi {r.UstBilgi.Fakulte}".Trim());

    public static byte[] Pdf(RaporBelgesi r) => PdfBelgesi(r).GeneratePdf();

    public static IDocument PdfBelgesi(RaporBelgesi r)
    {
        var sayfa = r.Yatay ? PageSizes.A4.Landscape() : PageSizes.A4;
        var yanBosluk = r.Yatay ? 42f : 51f; // 1,5 / 1,8 cm
        var genislik = sayfa.Width - 2 * yanBosluk;
        var bilgi = DosyaBilgisi(r);
        return Document.Create(belge => belge.Page(p =>
        {
            p.Size(sayfa);
            p.MarginHorizontal(yanBosluk);
            p.MarginTop(36);
            p.MarginBottom(28);
            p.DefaultTextStyle(x => x.FontFamily(YaziTipi).FontSize(10.5f).FontColor(Colors.Black));

            p.Header().Column(h =>
            {
                h.Item().ShowOnce().Element(e => PdfAntet(e, r));
                h.Item().SkipOnce().PaddingBottom(10).BorderBottom(0.75f).PaddingBottom(3).Row(row =>
                {
                    row.AutoItem().Text($"{RaporUstBilgisi.Kurum} — {r.Baslik}").FontSize(9);
                    row.RelativeItem().AlignRight().Text(r.UstBilgi.Ders).FontSize(9);
                });
            });

            p.Content().Column(c =>
            {
                c.Spacing(7);
                c.Item().Element(e => PdfBilgiler(e, r.UstBilgi.Alanlar()));

                // Sayfaya basılacak parçalar: bölüm başlığı ilk içeriğiyle birlikte tek parçadır (başlık sayfa sonunda tek başına kalmaz)
                var parcalar = new List<(string? Baslik, RaporOgesi? Oge)>();
                for (var i = 0; i < r.Bolumler.Count; i++)
                {
                    var ogeler = r.Bolumler[i].Ogeler;
                    parcalar.Add((BolumBasligi(r, i), ogeler.FirstOrDefault()));
                    parcalar.AddRange(ogeler.Skip(1).Select(o => ((string?)null, (RaporOgesi?)o)));
                }
                void Bas(IContainer e, (string? Baslik, RaporOgesi? Oge) parca) => e.PaddingTop(parca.Baslik is null ? 0 : 5).Column(k =>
                {
                    k.Spacing(5);
                    if (parca.Baslik is not null) k.Item().Text(parca.Baslik).Bold().FontSize(11);
                    if (parca.Oge is not null) k.Item().Element(x => PdfOge(x, parca.Oge, genislik));
                });

                // Son kısa içerik, not ve imza alanı birlikte basılır: imza sayfada tek başına kalmaz
                var son = parcalar.Count > 0 && (parcalar[^1].Oge is RaporTablosu { Satirlar.Count: 0 }
                    || parcalar[^1].Oge is RaporParagrafi sp && MetinYuksekligi(sp.Metin, genislik, 10.5f) < 230) ? 1 : 0;
                for (var i = 0; i < parcalar.Count - son; i++)
                {
                    // Tablonun üstündeki ara başlık (ör. "DERSTE EN YÜKSEK PUAN ALAN ÖĞRENCİLER") sayfa sonunda tek başına kalmaz
                    if (parcalar[i].Oge is RaporParagrafi { Kucuk: false, Metin.Length: < 120 } && i + 1 < parcalar.Count - son
                        && parcalar[i + 1] is { Baslik: null, Oge: RaporTablosu })
                    {
                        var (baslik, tablo) = (parcalar[i], parcalar[i + 1]);
                        (Bolunmez(tablo.Oge, genislik) ? c.Item().ShowEntire() : c.Item().EnsureSpace(140)).Column(k =>
                        {
                            k.Spacing(7);
                            Bas(k.Item(), baslik);
                            Bas(k.Item(), tablo);
                        });
                        i++;
                        continue;
                    }
                    Bas(Bolunmez(parcalar[i].Oge, genislik) ? c.Item().ShowEntire() : c.Item().EnsureSpace(parcalar[i].Baslik is null ? 60 : 95), parcalar[i]);
                }
                c.Item().ShowEntire().Column(k =>
                {
                    k.Spacing(7);
                    foreach (var parca in parcalar.TakeLast(son)) Bas(k.Item(), parca);
                    if (r.AltNot is not null) k.Item().PaddingTop(4).Text("Not: " + r.AltNot).Italic().FontSize(9);
                    if (r.Imzalar is { Count: > 0 } imzalar) k.Item().PaddingTop(10).Element(e => PdfImzalar(e, imzalar));
                });
            });

            p.Footer().PaddingTop(8).BorderTop(0.5f).BorderColor("#" + Kenar).PaddingTop(3).Row(row =>
            {
                row.RelativeItem().Text(TarihMetni(r)).FontSize(8.5f);
                row.RelativeItem().AlignRight().Text(t =>
                {
                    t.DefaultTextStyle(x => x.FontSize(8.5f));
                    t.Span("Sayfa "); t.CurrentPageNumber(); t.Span(" / "); t.TotalPages();
                });
            });
        })).WithMetadata(new DocumentMetadata
        {
            Title = bilgi.Baslik, Subject = bilgi.Konu, Author = bilgi.Yazar, Creator = "Sınav Değerlendirme Sistemi", Language = "tr-TR",
        });
    }

    /// <summary>Sayfaya bölünmeden basılacak kısa öğeler (bir sayfadan uzun olamayacak kadar küçük olanlar).</summary>
    private static bool Bolunmez(RaporOgesi? o, float genislik) => o switch
    {
        RaporGrafikleri => true,
        RaporBilgileri b => b.Ciftler.Count <= 30 && b.Ciftler.Sum(x => MetinYuksekligi(x.Deger, genislik * 0.3f, 9.5f)) < EnFazlaParca,
        RaporParagrafi p => MetinYuksekligi(p.Metin, genislik, 10.5f) < 110,
        RaporTablosu t => t.Satirlar.Count <= 10 && SutunGenislikleri(t, genislik, 8.5f) is var g
            && t.Satirlar.Sum(s => SatirYuksekligi(s, g, 9)) < EnFazlaParca,
        _ => false,
    };

    /// <summary>Bölünmeden basılabilecek en büyük yükseklik (punto). Yatay sayfanın içerik alanı yaklaşık 480 puntodur; fazlası PDF üretimini durdurur.</summary>
    private const float EnFazlaParca = 300;

    /// <summary>Metnin verilen genişlikte kaplayacağı yaklaşık yükseklik; satır sonları da sayılır.</summary>
    private static float MetinYuksekligi(string metin, float genislik, float boyut) =>
        metin.Split('\n').Sum(s => Math.Max(1, MathF.Ceiling(s.Length * boyut * 0.55f / Math.Max(genislik - 7, boyut)))) * boyut * 1.25f + 5;

    private static float SatirYuksekligi(string[] satir, float[] g, float boyut) =>
        satir.Take(g.Length).Select((h, i) => MetinYuksekligi(h, g[i], boyut)).DefaultIfEmpty(0).Max();

    private static void PdfAntet(IContainer e, RaporBelgesi r) => e.PaddingBottom(10).Column(h =>
    {
        var logo = RaporBicimleri.Logo();
        h.Item().Row(row =>
        {
            if (logo is not null) row.ConstantItem(64).AlignMiddle().Height(64).Image(logo).FitArea();
            row.RelativeItem().AlignMiddle().Column(c =>
            {
                foreach (var s in r.UstBilgi.KurumSatirlari()) c.Item().AlignCenter().Text(s).Bold().FontSize(12);
            });
            if (logo is not null) row.ConstantItem(64);
        });
        h.Item().PaddingTop(6).BorderTop(1).PaddingTop(8).AlignCenter().Text(r.Baslik.ToUpper(ResmiFormUretici.Tr)).Bold().FontSize(13);
    });

    private static void PdfOge(IContainer e, RaporOgesi o, float genislik)
    {
        switch (o)
        {
            case RaporParagrafi pr when pr.Kucuk: e.Text(pr.Metin).Italic().FontSize(9).Justify(); break;
            case RaporParagrafi pr: e.Text(pr.Metin).LineHeight(1.15f).Justify(); break;
            case RaporBilgileri bi: PdfBilgiler(e, bi.Ciftler); break;
            case RaporTablosu t: PdfTablo(e, t, genislik); break;
            case RaporGrafikleri g: e.Height(RaporGrafikCizici.Yukseklik).Svg(RaporGrafikCizici.Svg(g, genislik)).FitArea(); break;
        }
    }

    private static void PdfImzalar(IContainer e, List<RaporImzasi> imzalar) => e.Row(row =>
    {
        // Tek imza, resmî yazılardaki gibi sağda durur
        if (imzalar.Count == 1) row.RelativeItem();
        foreach (var i in imzalar)
            row.RelativeItem().Column(k =>
            {
                k.Spacing(3);
                k.Item().AlignCenter().Text(i.Baslik).Bold();
                k.Item().AlignCenter().Text(ImzaTarihi);
                k.Item().PaddingTop(4).AlignCenter().Text("İmza").FontSize(9).FontColor("#" + Soluk);
                k.Item().PaddingTop(22).AlignCenter().Text(i.Ad).Bold();
                k.Item().AlignCenter().Text(i.Gorev);
            });
    });

    private static void PdfBilgiler(IContainer e, List<(string Ad, string Deger)> ciftler) => e.Table(t =>
    {
        t.ColumnsDefinition(cd => { cd.RelativeColumn(2.3f); cd.RelativeColumn(4); cd.RelativeColumn(2.3f); cd.RelativeColumn(4); });
        foreach (var satir in Satirla(ciftler))
            foreach (var (ad, deger) in satir)
            {
                t.Cell().Border(0.5f).BorderColor("#" + Kenar).Background("#" + BaslikZemin).PaddingVertical(2.5f).PaddingHorizontal(4).AlignMiddle()
                    .Text(ad).Bold().FontSize(9.5f);
                t.Cell().ColumnSpan(satir.Length == 1 ? 3u : 1u).Border(0.5f).BorderColor("#" + Kenar).PaddingVertical(2.5f).PaddingHorizontal(4).AlignMiddle()
                    .Text(deger).FontSize(9.5f);
            }
    });

    private static void PdfTablo(IContainer e, RaporTablosu tablo, float genislik)
    {
        if (tablo.Satirlar.Count == 0 && tablo.BosMetin is not null)
        {
            e.Text(tablo.BosMetin).Italic();
            return;
        }
        var ortali = OrtaliSutunlar(tablo);
        var boyut = tablo.Basliklar.Length > 11 ? 8f : 9f;
        var g = SutunGenislikleri(tablo, genislik, boyut - 0.5f);
        e.Table(t =>
        {
            t.ColumnsDefinition(cd => { foreach (var x in g) cd.RelativeColumn(x); });
            t.Header(h =>
            {
                foreach (var b in tablo.Basliklar)
                    h.Cell().Border(0.5f).BorderColor("#" + Kenar).Background("#" + BaslikZemin).PaddingVertical(3).PaddingHorizontal(2).AlignMiddle()
                        .Text(b).Bold().FontSize(boyut - 0.5f).AlignCenter();
            });
            foreach (var satir in tablo.Satirlar)
            {
                // Satır iki sayfaya bölünmez; yalnızca bir sayfaya sığmayabilecek kadar uzun satır bölünebilir
                var butun = SatirYuksekligi(satir, g, boyut) < EnFazlaParca;
                for (var i = 0; i < g.Length; i++)
                {
                    var deger = satir.ElementAtOrDefault(i) ?? "";
                    var hucre = butun ? t.Cell().ShowEntire() : t.Cell();
                    var metin = hucre.Border(0.5f).BorderColor("#" + Kenar).PaddingVertical(2).PaddingHorizontal(3).AlignMiddle().Text(deger).FontSize(boyut);
                    if (ortali[i]) metin.AlignCenter();
                }
            }
        });
    }

    // ------------------------------------------------------------------------------------------------------------------ Word

    public static byte[] Word(RaporBelgesi r)
    {
        using var ms = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(ms, WordprocessingDocumentType.Document))
        {
            var bilgi = DosyaBilgisi(r);
            (doc.PackageProperties.Title, doc.PackageProperties.Subject, doc.PackageProperties.Creator) = (bilgi.Baslik, bilgi.Konu, bilgi.Yazar);
            var ana = doc.AddMainDocumentPart();
            ana.Document = new W.Document(new W.Body());
            var govde = ana.Document.Body!;
            Stiller(ana);
            var yanBosluk = r.Yatay ? 850 : 1020;
            var genislik = (r.Yatay ? 16838 : 11906) - 2 * yanBosluk; // dxa

            // İlk sayfada antet, sonraki sayfalarda tek satırlık kısa başlık
            var antet = ana.AddNewPart<HeaderPart>();
            antet.Header = WordAnteti(antet, r, genislik);
            var kisa = ana.AddNewPart<HeaderPart>();
            kisa.Header = new W.Header(new W.Paragraph(
                new W.ParagraphProperties(new W.ParagraphBorders(new W.BottomBorder { Val = W.BorderValues.Single, Size = 6, Space = 2, Color = "000000" }),
                    SagSekme(genislik), new W.SpacingBetweenLines { After = "160" }),
                Calisma($"{RaporUstBilgisi.Kurum} — {r.Baslik}", boyut: 18), new W.Run(new W.TabChar()), Calisma(r.UstBilgi.Ders, boyut: 18)));

            // Sayfa alt bilgisi (her sayfada): rapor tarihi, sayfa x / y
            var alt = ana.AddNewPart<FooterPart>();
            alt.Footer = new W.Footer(new W.Paragraph(
                new W.ParagraphProperties(new W.ParagraphBorders(new W.TopBorder { Val = W.BorderValues.Single, Size = 4, Space = 3, Color = Kenar }), SagSekme(genislik)),
                Calisma(TarihMetni(r), boyut: 17), new W.Run(new W.TabChar()),
                Calisma("Sayfa ", boyut: 17), new W.SimpleField(Calisma("1", boyut: 17)) { Instruction = "PAGE" },
                Calisma(" / ", boyut: 17), new W.SimpleField(Calisma("1", boyut: 17)) { Instruction = "NUMPAGES" }));

            govde.Append(WordBilgiler(r.UstBilgi.Alanlar(), genislik));
            var resimNo = 1u;
            for (var i = 0; i < r.Bolumler.Count; i++)
            {
                govde.Append(new W.Paragraph(new W.ParagraphProperties(new W.ParagraphStyleId { Val = "Heading1" }), Calisma(BolumBasligi(r, i))));
                foreach (var o in r.Bolumler[i].Ogeler)
                    switch (o)
                    {
                        case RaporParagrafi pr: govde.Append(Paragraf(pr.Metin, italik: pr.Kucuk, boyut: pr.Kucuk ? 18 : null, ikiYana: true)); break;
                        case RaporBilgileri bi: govde.Append(WordBilgiler(bi.Ciftler, genislik), Bosluk()); break;
                        case RaporTablosu t when t.Satirlar.Count == 0 && t.BosMetin is not null: govde.Append(Paragraf(t.BosMetin, italik: true)); break;
                        case RaporTablosu t: govde.Append(WordTablo(t, genislik), Bosluk()); break;
                        case RaporGrafikleri g:
                            var parca = ana.AddImagePart(ImagePartType.Png);
                            using (var akis = new MemoryStream(RaporGrafikCizici.Png(g, genislik / 20f))) parca.FeedData(akis);
                            // 1 dxa = 635 EMU, 1 punto = 12700 EMU
                            govde.Append(new W.Paragraph(new W.ParagraphProperties(new W.KeepNext(), new W.SpacingBetweenLines { After = "80" }),
                                new W.Run(Resim(ana.GetIdOfPart(parca), genislik * 635L, (long)(RaporGrafikCizici.Yukseklik * 12700),
                                    string.Join("; ", g.Grafikler.Select(x => x.Baslik)), ++resimNo))));
                            break;
                    }
            }
            if (r.AltNot is not null) govde.Append(Paragraf("Not: " + r.AltNot, italik: true, boyut: 18, sonrakiyle: true));
            if (r.Imzalar is { Count: > 0 } imzalar) govde.Append(Bosluk(), WordImzalar(imzalar, genislik), Bosluk());

            // A4; yatay raporlarda sayfa döndürülür
            govde.Append(new W.SectionProperties(
                new W.HeaderReference { Type = W.HeaderFooterValues.First, Id = ana.GetIdOfPart(antet) },
                new W.HeaderReference { Type = W.HeaderFooterValues.Default, Id = ana.GetIdOfPart(kisa) },
                new W.FooterReference { Type = W.HeaderFooterValues.First, Id = ana.GetIdOfPart(alt) },
                new W.FooterReference { Type = W.HeaderFooterValues.Default, Id = ana.GetIdOfPart(alt) },
                r.Yatay ? new W.PageSize { Width = 16838, Height = 11906, Orient = W.PageOrientationValues.Landscape } : new W.PageSize { Width = 11906, Height = 16838 },
                new W.PageMargin { Top = 1000, Bottom = 1000, Left = (uint)yanBosluk, Right = (uint)yanBosluk, Header = 600, Footer = 500 },
                new W.TitlePage()));
        }
        return ms.ToArray();
    }

    /// <summary>Antet: solda logo, ortada kurum satırları, altında çizgi ve rapor adı.</summary>
    private static W.Header WordAnteti(HeaderPart parca, RaporBelgesi r, int genislik)
    {
        const int yan = 1400;
        W.TableCell Hucresi(int en, params OpenXmlElement[] icerik)
        {
            var h = new W.TableCell(new W.TableCellProperties(new W.TableCellWidth { Type = W.TableWidthUnitValues.Dxa, Width = en.ToString() },
                new W.TableCellVerticalAlignment { Val = W.TableVerticalAlignmentValues.Center }));
            h.Append(icerik);
            return h;
        }
        var logoParagrafi = new W.Paragraph();
        if (RaporBicimleri.Logo() is { } logo)
        {
            var resim = parca.AddImagePart(ImagePartType.Png);
            using (var akis = new MemoryStream(logo)) resim.FeedData(akis);
            logoParagrafi.Append(new W.Run(Resim(parca.GetIdOfPart(resim), 810000, 810000, "Selçuk Üniversitesi logosu", 1)));
        }
        var baslik = Paragraf(r.Baslik.ToUpper(ResmiFormUretici.Tr), kalin: true, ortala: true, boyut: 26);
        baslik.ParagraphProperties!.ParagraphBorders = new W.ParagraphBorders(new W.TopBorder { Val = W.BorderValues.Single, Size = 8, Space = 6, Color = "000000" });
        baslik.ParagraphProperties.SpacingBetweenLines = new W.SpacingBetweenLines { Before = "120", After = "160" };
        return new W.Header(
            new W.Table(
                new W.TableProperties(new W.TableWidth { Type = W.TableWidthUnitValues.Dxa, Width = genislik.ToString() }, new W.TableLayout { Type = W.TableLayoutValues.Fixed }),
                new W.TableGrid(new W.GridColumn { Width = yan.ToString() }, new W.GridColumn { Width = (genislik - 2 * yan).ToString() }, new W.GridColumn { Width = yan.ToString() }),
                new W.TableRow(Hucresi(yan, logoParagrafi),
                    Hucresi(genislik - 2 * yan, r.UstBilgi.KurumSatirlari().Select(s => (OpenXmlElement)Paragraf(s, kalin: true, ortala: true, boyut: 24)).ToArray()),
                    Hucresi(yan, new W.Paragraph()))),
            baslik);
    }

    private static W.Tabs SagSekme(int konum) => new(new W.TabStop { Val = W.TabStopValues.Right, Position = konum });

    /// <summary>Tablodan sonraki küçük boşluk (Word'de ardışık tablolar birleşmesin diye de gereklidir).</summary>
    private static W.Paragraph Bosluk() => new(new W.ParagraphProperties(new W.SpacingBetweenLines { After = "0", Line = "140", LineRule = W.LineSpacingRuleValues.Exact }));

    private static W.Table WordImzalar(List<RaporImzasi> imzalar, int genislik)
    {
        // Tek imza, resmî yazılardaki gibi sağda durur
        List<RaporImzasi?> hucreler = imzalar.Count == 1 ? [null, imzalar[0]] : [.. imzalar];
        var en = genislik / hucreler.Count;
        var satir = new W.TableRow(new W.TableRowProperties(new W.CantSplit()));
        foreach (var i in hucreler)
        {
            var h = new W.TableCell(new W.TableCellProperties(new W.TableCellWidth { Type = W.TableWidthUnitValues.Dxa, Width = en.ToString() }));
            if (i is null) h.Append(new W.Paragraph());
            else
                h.Append(Paragraf(i.Baslik, kalin: true, ortala: true), Paragraf(ImzaTarihi, ortala: true), Paragraf("İmza\n\n", ortala: true, boyut: 18, renk: Soluk),
                    Paragraf(i.Ad, kalin: true, ortala: true), Paragraf(i.Gorev, ortala: true));
            satir.Append(h);
        }
        return new W.Table(
            new W.TableProperties(new W.TableWidth { Type = W.TableWidthUnitValues.Dxa, Width = genislik.ToString() }, new W.TableLayout { Type = W.TableLayoutValues.Fixed }),
            new W.TableGrid(hucreler.Select(_ => new W.GridColumn { Width = en.ToString() })), satir);
    }

    private static void Stiller(MainDocumentPart ana)
    {
        var stiller = ana.AddNewPart<StyleDefinitionsPart>();
        stiller.Styles = new W.Styles(
            new W.DocDefaults(
                new W.RunPropertiesDefault(new W.RunPropertiesBaseStyle(
                    new W.RunFonts { Ascii = YaziTipiAdi, HighAnsi = YaziTipiAdi, ComplexScript = YaziTipiAdi, EastAsia = YaziTipiAdi },
                    new W.FontSize { Val = "21" }, new W.Languages { Val = "tr-TR" })),
                new W.ParagraphPropertiesDefault(new W.ParagraphPropertiesBaseStyle(new W.SpacingBetweenLines { After = "60", Line = "240", LineRule = W.LineSpacingRuleValues.Auto }))),
            new W.Style(new W.StyleName { Val = "Normal" }, new W.PrimaryStyle()) { Type = W.StyleValues.Paragraph, StyleId = "Normal", Default = true },
            new W.Style(new W.StyleName { Val = "heading 1" }, new W.BasedOn { Val = "Normal" }, new W.PrimaryStyle(),
                new W.StyleParagraphProperties(new W.KeepNext(), new W.SpacingBetweenLines { Before = "200", After = "80" }, new W.OutlineLevel { Val = 0 }),
                new W.StyleRunProperties(new W.Bold(), new W.FontSize { Val = "22" }))
            { Type = W.StyleValues.Paragraph, StyleId = "Heading1" });
    }

    private static W.Run Calisma(string metin, bool kalin = false, bool italik = false, int? boyut = null, string? renk = null)
    {
        var ozellik = new W.RunProperties();
        if (kalin) ozellik.Append(new W.Bold());
        if (italik) ozellik.Append(new W.Italic());
        if (renk is not null) ozellik.Append(new W.Color { Val = renk });
        if (boyut is not null) ozellik.Append(new W.FontSize { Val = boyut.Value.ToString() });
        return new W.Run(ozellik, new W.Text(new string(metin.Where(c => c >= ' ' || c == '\t').ToArray())) { Space = SpaceProcessingModeValues.Preserve });
    }

    private static W.Paragraph Paragraf(string metin, bool kalin = false, bool italik = false, bool ortala = false, int? boyut = null, string? renk = null,
        bool ikiYana = false, bool sonrakiyle = false)
    {
        var ozellik = new W.ParagraphProperties();
        if (sonrakiyle) ozellik.Append(new W.KeepNext());
        ozellik.Append(new W.SpacingBetweenLines { After = ikiYana ? "80" : "20" });
        // Satır sonu elle konmuş metin iki yana yaslanırsa Word son sözcükleri açar; öyle metin sola yaslı kalır
        if (ortala || (ikiYana && !metin.Contains('\n'))) ozellik.Append(new W.Justification { Val = ortala ? W.JustificationValues.Center : W.JustificationValues.Both });
        var p = new W.Paragraph(ozellik);
        var satirlar = metin.Replace("\r", "").Split('\n');
        for (var i = 0; i < satirlar.Length; i++)
        {
            if (i > 0) p.Append(new W.Run(new W.Break()));
            p.Append(Calisma(satirlar[i], kalin, italik, boyut, renk));
        }
        return p;
    }

    private static W.TableCell Hucre(string metin, int genislik, bool kalin = false, string? zemin = null, bool ortala = false, int boyut = 18, int kapla = 1, bool sonrakiyle = false)
    {
        var ozellik = new W.TableCellProperties(new W.TableCellWidth { Type = W.TableWidthUnitValues.Dxa, Width = genislik.ToString() });
        if (kapla > 1) ozellik.Append(new W.GridSpan { Val = kapla });
        if (zemin is not null) ozellik.Append(new W.Shading { Val = W.ShadingPatternValues.Clear, Fill = zemin, Color = "auto" });
        ozellik.Append(new W.TableCellVerticalAlignment { Val = W.TableVerticalAlignmentValues.Center });
        var p = Paragraf(metin, kalin, ortala: ortala, boyut: boyut, sonrakiyle: sonrakiyle);
        p.ParagraphProperties!.SpacingBetweenLines = new W.SpacingBetweenLines { After = "0" };
        return new W.TableCell(ozellik, p);
    }

    private static W.Table YeniTablo(int[] sutunlar)
    {
        var kenar = new W.TableBorders(
            new W.TopBorder { Val = W.BorderValues.Single, Size = 4, Color = Kenar }, new W.LeftBorder { Val = W.BorderValues.Single, Size = 4, Color = Kenar },
            new W.BottomBorder { Val = W.BorderValues.Single, Size = 4, Color = Kenar }, new W.RightBorder { Val = W.BorderValues.Single, Size = 4, Color = Kenar },
            new W.InsideHorizontalBorder { Val = W.BorderValues.Single, Size = 4, Color = Kenar },
            new W.InsideVerticalBorder { Val = W.BorderValues.Single, Size = 4, Color = Kenar });
        return new W.Table(
            new W.TableProperties(new W.TableWidth { Type = W.TableWidthUnitValues.Dxa, Width = sutunlar.Sum().ToString() }, kenar,
                new W.TableLayout { Type = W.TableLayoutValues.Fixed },
                new W.TableCellMarginDefault(new W.TopMargin { Width = "30", Type = W.TableWidthUnitValues.Dxa },
                    new W.TableCellLeftMargin { Width = 60, Type = W.TableWidthValues.Dxa },
                    new W.BottomMargin { Width = "30", Type = W.TableWidthUnitValues.Dxa },
                    new W.TableCellRightMargin { Width = 60, Type = W.TableWidthValues.Dxa })),
            new W.TableGrid(sutunlar.Select(x => new W.GridColumn { Width = x.ToString() })));
    }

    private static W.Table WordBilgiler(List<(string Ad, string Deger)> ciftler, int genislik)
    {
        var en = (int)(genislik * 0.1825);
        var kalan = genislik / 2 - en;
        var t = YeniTablo([en, kalan, en, kalan]);
        foreach (var cift in Satirla(ciftler))
        {
            var satir = new W.TableRow(new W.TableRowProperties(new W.CantSplit()));
            foreach (var (ad, deger) in cift)
                satir.Append(Hucre(ad, en, true, BaslikZemin, boyut: 19),
                    cift.Length == 1 ? Hucre(deger, 2 * kalan + en, boyut: 19, kapla: 3) : Hucre(deger, kalan, boyut: 19));
            t.Append(satir);
        }
        return t;
    }

    private static W.Table WordTablo(RaporTablosu tablo, int genislik)
    {
        var ortali = OrtaliSutunlar(tablo);
        var boyut = tablo.Basliklar.Length > 11 ? 16 : 18;
        var en = SutunGenislikleri(tablo, genislik / 20f, (boyut - 1) / 2f).Select(x => (int)(x * 20)).ToArray();
        var t = YeniTablo(en);
        var baslik = new W.TableRow(new W.TableRowProperties(new W.CantSplit(), new W.TableHeader()));
        for (var i = 0; i < en.Length; i++) baslik.Append(Hucre(tablo.Basliklar[i], en[i], true, BaslikZemin, true, boyut - 1, sonrakiyle: true));
        t.Append(baslik);
        foreach (var s in tablo.Satirlar)
        {
            var satir = new W.TableRow(new W.TableRowProperties(new W.CantSplit()));
            for (var i = 0; i < en.Length; i++) satir.Append(Hucre(s.ElementAtOrDefault(i) ?? "", en[i], ortala: ortali[i], boyut: boyut));
            t.Append(satir);
        }
        return t;
    }

    /// <summary>Satır içi resim (OpenXML çizim bloğu).</summary>
    private static W.Drawing Resim(string iliski, long en, long boy, string aciklama, uint no) => new(
        new DW.Inline(
            new DW.Extent { Cx = en, Cy = boy },
            new DW.EffectExtent { LeftEdge = 0, TopEdge = 0, RightEdge = 0, BottomEdge = 0 },
            new DW.DocProperties { Id = no, Name = $"Resim {no}", Description = aciklama },
            new DW.NonVisualGraphicFrameDrawingProperties(new A.GraphicFrameLocks { NoChangeAspect = true }),
            new A.Graphic(new A.GraphicData(
                new PIC.Picture(
                    new PIC.NonVisualPictureProperties(new PIC.NonVisualDrawingProperties { Id = no, Name = $"resim{no}.png" }, new PIC.NonVisualPictureDrawingProperties()),
                    new PIC.BlipFill(new A.Blip { Embed = iliski }, new A.Stretch(new A.FillRectangle())),
                    new PIC.ShapeProperties(new A.Transform2D(new A.Offset { X = 0, Y = 0 }, new A.Extents { Cx = en, Cy = boy }),
                        new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle })))
            { Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture" }))
        { DistanceFromTop = 0U, DistanceFromBottom = 0U, DistanceFromLeft = 0U, DistanceFromRight = 0U });

    // ------------------------------------------------------------------------------------------------------------------ Excel

    public static byte[] Excel(RaporBelgesi r)
    {
        using var wb = new XLWorkbook();
        (wb.Properties.Title, wb.Properties.Subject, wb.Properties.Author) = DosyaBilgisi(r);
        wb.Style.Font.FontName = YaziTipiAdi;
        wb.Style.Font.FontSize = 10;
        var ws = wb.AddWorksheet("Rapor");
        var sutun = Math.Max(6, r.Bolumler.SelectMany(b => b.Ogeler).OfType<RaporTablosu>().Select(t => t.Basliklar.Length).DefaultIfEmpty(0).Max());

        using (var logo = new MemoryStream(RaporBicimleri.Logo() ?? []))
            if (logo.Length > 0) ws.AddPicture(logo).MoveTo(ws.Cell(1, 1), 4, 2).WithSize(70, 70);
        var satir = 1;
        foreach (var s in r.UstBilgi.KurumSatirlari().Append(r.Baslik.ToUpper(ResmiFormUretici.Tr)))
        {
            var rg = ws.Range(satir, 2, satir, sutun - 1).Merge();
            rg.Value = s;
            rg.Style.Font.SetBold().Font.SetFontSize(11).Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
            satir++;
        }
        ws.Range(satir - 1, 2, satir - 1, sutun - 1).Style.Font.SetFontSize(13);
        satir++;

        satir = ExcelBilgiler(ws, satir, sutun, r.UstBilgi.Alanlar()) + 1;
        for (var no = 0; no < r.Bolumler.Count; no++)
        {
            var bas = ws.Range(satir, 1, satir, sutun).Merge();
            bas.Value = BolumBasligi(r, no);
            bas.Style.Font.SetBold().Font.SetFontSize(11);
            satir++;
            foreach (var o in r.Bolumler[no].Ogeler)
                switch (o)
                {
                    case RaporParagrafi pr:
                        var p = ws.Range(satir, 1, satir, sutun).Merge();
                        p.Value = pr.Metin;
                        p.Style.Alignment.SetWrapText().Alignment.SetVertical(XLAlignmentVerticalValues.Top);
                        if (pr.Kucuk) p.Style.Font.SetItalic().Font.SetFontSize(9);
                        ws.Row(satir).Height = Math.Max(15, 13 * (pr.Metin.Split('\n').Length + pr.Metin.Length / (sutun * 14)));
                        satir++;
                        break;
                    case RaporBilgileri bi:
                        satir = ExcelBilgiler(ws, satir, sutun, bi.Ciftler) + 1;
                        break;
                    case RaporTablosu t:
                        satir = ExcelTablo(ws, satir, t) + 1;
                        break;
                    case RaporGrafikleri g:
                        const float punto = 560;
                        using (var resim = new MemoryStream(RaporGrafikCizici.Png(g, punto)))
                            ws.AddPicture(resim).MoveTo(ws.Cell(satir, 1), 2, 2).WithSize((int)(punto * 4 / 3), (int)(RaporGrafikCizici.Yukseklik * 4 / 3));
                        satir += (int)Math.Ceiling(RaporGrafikCizici.Yukseklik / ws.RowHeight) + 1;
                        break;
                }
            satir++;
        }
        if (r.AltNot is not null)
        {
            var n = ws.Range(satir, 1, satir, sutun).Merge();
            n.Value = "Not: " + r.AltNot;
            n.Style.Font.SetItalic().Font.SetFontSize(9).Alignment.SetWrapText();
            ws.Row(satir).Height = 26;
            satir += 2;
        }
        if (r.Imzalar is { Count: > 0 } imzalar) ExcelImzalar(ws, satir, sutun, imzalar);

        ws.Column(1).Width = 16;
        for (var i = 2; i <= sutun; i++) ws.Column(i).Width = Math.Max(11, 100.0 / sutun);
        foreach (var t in r.Bolumler.SelectMany(b => b.Ogeler).OfType<RaporTablosu>())
        {
            var g = Genislikler(t);
            var toplam = g.Sum();
            for (var i = 0; i < g.Length; i++) ws.Column(i + 1).Width = Math.Max(ws.Column(i + 1).Width, Math.Min(60, (r.Yatay ? 190 : 120) * g[i] / toplam));
        }
        ws.PageSetup.PaperSize = XLPaperSize.A4Paper;
        ws.PageSetup.PageOrientation = r.Yatay ? XLPageOrientation.Landscape : XLPageOrientation.Portrait;
        ws.PageSetup.FitToPages(1, 0);
        ws.PageSetup.Margins.SetLeft(0.4).SetRight(0.4).SetTop(0.5).SetBottom(0.6);
        ws.PageSetup.Footer.Left.AddText($"{r.UstBilgi.Ders} — {r.Baslik}");
        var sag = ws.PageSetup.Footer.Right;
        sag.AddText("Sayfa "); sag.AddText(XLHFPredefinedText.PageNumber); sag.AddText(" / "); sag.AddText(XLHFPredefinedText.NumberOfPages);

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static void ExcelImzalar(IXLWorksheet ws, int satir, int sutun, List<RaporImzasi> imzalar)
    {
        var yarim = sutun / 2;
        for (var i = 0; i < imzalar.Count; i++)
        {
            // Tek imza, resmî yazılardaki gibi sağda durur
            var (ilk, son) = i == 1 || imzalar.Count == 1 ? (yarim + 1, sutun) : (1, yarim);
            string[] satirlar = [imzalar[i].Baslik, ImzaTarihi, "İmza", "", "", imzalar[i].Ad, imzalar[i].Gorev];
            for (var k = 0; k < satirlar.Length; k++)
            {
                var h = ws.Range(satir + k, ilk, satir + k, son).Merge();
                h.Value = satirlar[k];
                h.Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center).Font.SetBold(k is 0 or 5);
            }
        }
    }

    private static int ExcelBilgiler(IXLWorksheet ws, int satir, int sutun, List<(string Ad, string Deger)> ciftler)
    {
        var orta = sutun / 2;
        var bas = satir;
        foreach (var cift in Satirla(ciftler))
        {
            for (var i = 0; i < cift.Length; i++)
            {
                var ilk = i == 0 ? 1 : orta + 1;
                var son = i == 0 && cift.Length == 2 ? orta : sutun;
                ws.Cell(satir, ilk).Value = cift[i].Ad;
                ws.Cell(satir, ilk).Style.Font.SetBold().Fill.SetBackgroundColor(XLColor.FromHtml("#" + BaslikZemin));
                ws.Range(satir, ilk + 1, satir, son).Merge().Value = cift[i].Deger;
                // Birleşik hücrede Excel satır yüksekliğini kendisi ayarlamaz
                if (cift[i].Deger.Length > 100) ws.Row(satir).Height = 14 * (1 + cift[i].Deger.Length / 100);
            }
            ws.Range(satir, 1, satir, sutun).Style.Alignment.SetWrapText().Alignment.SetVertical(XLAlignmentVerticalValues.Center);
            satir++;
        }
        ResmiFormUretici.Cerceve(ws.Range(bas, 1, satir - 1, sutun));
        return satir;
    }

    private static int ExcelTablo(IXLWorksheet ws, int satir, RaporTablosu t)
    {
        if (t.Satirlar.Count == 0 && t.BosMetin is not null)
        {
            ws.Cell(satir, 1).Value = t.BosMetin;
            ws.Cell(satir, 1).Style.Font.SetItalic();
            return satir + 1;
        }
        var bas = satir;
        for (var i = 0; i < t.Basliklar.Length; i++) ws.Cell(satir, i + 1).Value = t.Basliklar[i];
        satir++;
        foreach (var s in t.Satirlar)
        {
            for (var i = 0; i < t.Basliklar.Length; i++) ws.Cell(satir, i + 1).Value = s.ElementAtOrDefault(i) ?? "";
            satir++;
        }
        var rg = ws.Range(bas, 1, satir - 1, t.Basliklar.Length);
        ResmiFormUretici.Cerceve(rg);
        rg.Style.Alignment.SetWrapText().Alignment.SetVertical(XLAlignmentVerticalValues.Center);
        var ortali = OrtaliSutunlar(t);
        for (var i = 0; i < ortali.Length; i++)
            if (ortali[i]) ws.Range(bas, i + 1, satir - 1, i + 1).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
        ws.Range(bas, 1, bas, t.Basliklar.Length).Style.Font.SetBold().Font.SetFontSize(9)
            .Fill.SetBackgroundColor(XLColor.FromHtml("#" + BaslikZemin)).Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
        return satir;
    }
}
