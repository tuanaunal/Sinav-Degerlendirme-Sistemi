using ClosedXML.Excel;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using A = DocumentFormat.OpenXml.Drawing;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace Sds.Api.Degerlendirme.Raporlama;

/// <summary>
/// Rapor modelini PDF (QuestPDF), Word (OpenXML) ve Excel (ClosedXML) olarak çizer. Üç biçimde de aynı kurum başlığı, aynı üst bilgi
/// tablosu ve aynı bölüm/tablo sırası kullanılır.
/// </summary>
public static class RaporCizici
{
    private const string Lacivert = "1F3864";
    private const string BaslikZemin = "D9E2F3";

    static RaporCizici() => QuestPDF.Settings.License = LicenseType.Community;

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

    // ------------------------------------------------------------------------------------------------------------------ PDF

    public static byte[] Pdf(RaporBelgesi r) => PdfBelgesi(r).GeneratePdf();

    public static IDocument PdfBelgesi(RaporBelgesi r)
    {
        var logo = RaporBicimleri.Logo();
        return Document.Create(belge => belge.Page(p =>
        {
            p.Size(r.Yatay ? PageSizes.A4.Landscape() : PageSizes.A4);
            p.Margin(1.4f, Unit.Centimetre);
            p.DefaultTextStyle(x => x.FontFamily("Lato").FontSize(8.5f));

            p.Header().PaddingBottom(6).Row(row =>
            {
                if (logo is not null) row.ConstantItem(52).Height(52).Image(logo).FitArea();
                row.RelativeItem().Column(c =>
                {
                    foreach (var s in r.UstBilgi.KurumSatirlari()) c.Item().AlignCenter().Text(s).Bold().FontSize(9.5f);
                    c.Item().PaddingTop(2).AlignCenter().Text(r.Baslik.ToUpper(ResmiFormUretici.Tr)).Bold().FontSize(11).FontColor("#" + Lacivert);
                });
                if (logo is not null) row.ConstantItem(52);
            });

            p.Content().Column(c =>
            {
                c.Spacing(6);
                c.Item().Element(e => PdfBilgiler(e, r.UstBilgi.Alanlar(), true));
                foreach (var b in r.Bolumler)
                {
                    c.Item().PaddingTop(4).BorderBottom(1).BorderColor("#" + Lacivert).PaddingBottom(1)
                        .Text(b.Baslik.ToUpper(ResmiFormUretici.Tr)).Bold().FontSize(9.5f).FontColor("#" + Lacivert);
                    foreach (var o in b.Ogeler)
                        switch (o)
                        {
                            case RaporParagrafi pr when pr.Kucuk: c.Item().Text(pr.Metin).Italic().FontSize(7.5f).FontColor(Colors.Grey.Darken2); break;
                            case RaporParagrafi pr: c.Item().Text(pr.Metin); break;
                            case RaporBilgileri bi: c.Item().Element(e => PdfBilgiler(e, bi.Ciftler, false)); break;
                            case RaporTablosu t: c.Item().Element(e => PdfTablo(e, t)); break;
                        }
                }
                if (r.AltNot is not null) c.Item().PaddingTop(6).Text(r.AltNot).Italic().FontSize(7.5f).FontColor(Colors.Grey.Darken2);
            });

            p.Footer().Row(row =>
            {
                row.RelativeItem().Text($"{r.UstBilgi.Ders} — {r.Baslik}").FontSize(7).FontColor(Colors.Grey.Darken1);
                row.ConstantItem(80).AlignRight().Text(t =>
                {
                    t.DefaultTextStyle(x => x.FontSize(7).FontColor(Colors.Grey.Darken1));
                    t.Span("Sayfa "); t.CurrentPageNumber(); t.Span(" / "); t.TotalPages();
                });
            });
        }));
    }

    private static void PdfBilgiler(IContainer e, List<(string Ad, string Deger)> ciftler, bool ustBilgi) => e.Table(t =>
    {
        t.ColumnsDefinition(cd => { cd.RelativeColumn(2); cd.RelativeColumn(5); cd.RelativeColumn(2); cd.RelativeColumn(5); });
        for (var i = 0; i < ciftler.Count; i++)
        {
            t.Cell().Border(0.5f).BorderColor(Colors.Grey.Medium).Background(ustBilgi ? "#" + BaslikZemin : Colors.Grey.Lighten4).Padding(3).Text(ciftler[i].Ad).Bold();
            t.Cell().Border(0.5f).BorderColor(Colors.Grey.Medium).Padding(3).Text(ciftler[i].Deger);
        }
        if (ciftler.Count % 2 == 1) { t.Cell().Border(0.5f).BorderColor(Colors.Grey.Medium); t.Cell().Border(0.5f).BorderColor(Colors.Grey.Medium); }
    });

    private static void PdfTablo(IContainer e, RaporTablosu tablo)
    {
        if (tablo.Satirlar.Count == 0 && tablo.BosMetin is not null)
        {
            e.Text(tablo.BosMetin).Italic().FontColor(Colors.Grey.Darken2);
            return;
        }
        e.Table(t =>
        {
            t.ColumnsDefinition(cd =>
            {
                for (var i = 0; i < tablo.Basliklar.Length; i++) cd.RelativeColumn(tablo.Genislikler?.ElementAtOrDefault(i) is > 0 and var g ? g : 1);
            });
            t.Header(h =>
            {
                foreach (var b in tablo.Basliklar)
                    h.Cell().Border(0.5f).BorderColor(Colors.Grey.Medium).Background("#" + BaslikZemin).Padding(2.5f).AlignCenter().Text(b).Bold().FontSize(7.5f);
            });
            foreach (var satir in tablo.Satirlar)
                for (var i = 0; i < tablo.Basliklar.Length; i++)
                    t.Cell().Border(0.5f).BorderColor(Colors.Grey.Medium).Padding(2.5f).Text(satir.ElementAtOrDefault(i) ?? "");
        });
    }

    // ------------------------------------------------------------------------------------------------------------------ Word

    public static byte[] Word(RaporBelgesi r)
    {
        using var ms = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(ms, WordprocessingDocumentType.Document))
        {
            var ana = doc.AddMainDocumentPart();
            ana.Document = new W.Document(new W.Body());
            var govde = ana.Document.Body!;
            Stiller(ana);

            // Sayfa üst bilgisi: logo + kurum satırları + rapor başlığı (her sayfada)
            var ust = ana.AddNewPart<HeaderPart>();
            var ustIcerik = new W.Header();
            var logo = RaporBicimleri.Logo();
            var baslikTablosu = new W.Table(new W.TableProperties(new W.TableWidth { Type = W.TableWidthUnitValues.Pct, Width = "5000" },
                new W.TableLayout { Type = W.TableLayoutValues.Fixed }));
            var hucreLogo = new W.TableCell(new W.TableCellProperties(new W.TableCellWidth { Type = W.TableWidthUnitValues.Dxa, Width = "1300" },
                new W.TableCellVerticalAlignment { Val = W.TableVerticalAlignmentValues.Center }));
            if (logo is not null)
            {
                var resim = ust.AddImagePart(ImagePartType.Png);
                using (var akis = new MemoryStream(logo)) resim.FeedData(akis);
                hucreLogo.Append(new W.Paragraph(new W.Run(Resim(ust.GetIdOfPart(resim), 720000, 720000))));
            }
            else hucreLogo.Append(new W.Paragraph());
            var hucreMetin = new W.TableCell(new W.TableCellProperties(new W.TableCellVerticalAlignment { Val = W.TableVerticalAlignmentValues.Center }));
            foreach (var s in r.UstBilgi.KurumSatirlari()) hucreMetin.Append(Paragraf(s, kalin: true, ortala: true, boyut: 19));
            hucreMetin.Append(Paragraf(r.Baslik.ToUpper(ResmiFormUretici.Tr), kalin: true, ortala: true, boyut: 22, renk: Lacivert));
            var hucreBos = new W.TableCell(new W.TableCellProperties(new W.TableCellWidth { Type = W.TableWidthUnitValues.Dxa, Width = "1300" }), new W.Paragraph());
            baslikTablosu.Append(new W.TableRow(hucreLogo, hucreMetin, hucreBos));
            ustIcerik.Append(baslikTablosu);
            ust.Header = ustIcerik;

            // Sayfa alt bilgisi: ders — rapor, sayfa x / y
            var alt = ana.AddNewPart<FooterPart>();
            alt.Footer = new W.Footer(new W.Paragraph(
                new W.ParagraphProperties(new W.Tabs(new W.TabStop { Val = W.TabStopValues.Right, Position = r.Yatay ? 14400 : 9600 })),
                Calisma($"{r.UstBilgi.Ders} — {r.Baslik}", boyut: 14, renk: "666666"), new W.Run(new W.TabChar()),
                Calisma("Sayfa ", boyut: 14, renk: "666666"), new W.SimpleField(Calisma("1", boyut: 14, renk: "666666")) { Instruction = "PAGE" },
                Calisma(" / ", boyut: 14, renk: "666666"), new W.SimpleField(Calisma("1", boyut: 14, renk: "666666")) { Instruction = "NUMPAGES" }));

            govde.Append(WordBilgiler(r.UstBilgi.Alanlar(), BaslikZemin));
            foreach (var b in r.Bolumler)
            {
                govde.Append(new W.Paragraph(new W.ParagraphProperties(new W.ParagraphStyleId { Val = "Heading1" }),
                    Calisma(b.Baslik.ToUpper(ResmiFormUretici.Tr))));
                foreach (var o in b.Ogeler)
                    switch (o)
                    {
                        case RaporParagrafi pr: govde.Append(Paragraf(pr.Metin, italik: pr.Kucuk, boyut: pr.Kucuk ? 15 : 18, renk: pr.Kucuk ? "555555" : null)); break;
                        case RaporBilgileri bi: govde.Append(WordBilgiler(bi.Ciftler, "F2F2F2")); govde.Append(new W.Paragraph()); break;
                        case RaporTablosu t:
                            if (t.Satirlar.Count == 0 && t.BosMetin is not null) govde.Append(Paragraf(t.BosMetin, italik: true, boyut: 17, renk: "555555"));
                            else { govde.Append(WordTablo(t)); govde.Append(new W.Paragraph()); }
                            break;
                    }
            }
            if (r.AltNot is not null) govde.Append(Paragraf(r.AltNot, italik: true, boyut: 15, renk: "555555"));

            // A4; yatay raporlarda sayfa döndürülür
            govde.Append(new W.SectionProperties(
                new W.HeaderReference { Type = W.HeaderFooterValues.Default, Id = ana.GetIdOfPart(ust) },
                new W.FooterReference { Type = W.HeaderFooterValues.Default, Id = ana.GetIdOfPart(alt) },
                r.Yatay ? new W.PageSize { Width = 16838, Height = 11906, Orient = W.PageOrientationValues.Landscape } : new W.PageSize { Width = 11906, Height = 16838 },
                new W.PageMargin { Top = 2100, Bottom = 1000, Left = 800, Right = 800, Header = 400, Footer = 400 }));
        }
        return ms.ToArray();
    }

    private static void Stiller(MainDocumentPart ana)
    {
        var stiller = ana.AddNewPart<StyleDefinitionsPart>();
        stiller.Styles = new W.Styles(
            new W.DocDefaults(
                new W.RunPropertiesDefault(new W.RunPropertiesBaseStyle(new W.RunFonts { Ascii = "Calibri", HighAnsi = "Calibri", ComplexScript = "Calibri" },
                    new W.FontSize { Val = "18" }, new W.Languages { Val = "tr-TR" })),
                new W.ParagraphPropertiesDefault(new W.SpacingBetweenLines { After = "60", Line = "240", LineRule = W.LineSpacingRuleValues.Auto })),
            new W.Style(new W.StyleName { Val = "Normal" }, new W.PrimaryStyle()) { Type = W.StyleValues.Paragraph, StyleId = "Normal", Default = true },
            new W.Style(new W.StyleName { Val = "heading 1" }, new W.BasedOn { Val = "Normal" }, new W.PrimaryStyle(),
                new W.StyleParagraphProperties(new W.KeepNext(), new W.SpacingBetweenLines { Before = "200", After = "80" },
                    new W.ParagraphBorders(new W.BottomBorder { Val = W.BorderValues.Single, Size = 8, Color = Lacivert }), new W.OutlineLevel { Val = 0 }),
                new W.StyleRunProperties(new W.Bold(), new W.Color { Val = Lacivert }, new W.FontSize { Val = "20" }))
            { Type = W.StyleValues.Paragraph, StyleId = "Heading1" });
    }

    private static W.Run Calisma(string metin, bool kalin = false, bool italik = false, int? boyut = null, string? renk = null)
    {
        var ozellik = new W.RunProperties();
        if (kalin) ozellik.Append(new W.Bold());
        if (italik) ozellik.Append(new W.Italic());
        if (renk is not null) ozellik.Append(new W.Color { Val = renk });
        if (boyut is not null) ozellik.Append(new W.FontSize { Val = boyut.Value.ToString() });
        return new W.Run(ozellik, new W.Text(metin) { Space = SpaceProcessingModeValues.Preserve });
    }

    private static W.Paragraph Paragraf(string metin, bool kalin = false, bool italik = false, bool ortala = false, int? boyut = null, string? renk = null)
    {
        var p = new W.Paragraph();
        var ozellik = new W.ParagraphProperties(new W.SpacingBetweenLines { After = "20" });
        if (ortala) ozellik.Append(new W.Justification { Val = W.JustificationValues.Center });
        p.Append(ozellik);
        var satirlar = metin.Split('\n');
        for (var i = 0; i < satirlar.Length; i++)
        {
            if (i > 0) p.Append(new W.Run(new W.Break()));
            p.Append(Calisma(satirlar[i], kalin, italik, boyut, renk));
        }
        return p;
    }

    private static W.TableCell Hucre(string metin, int genislik, bool kalin = false, string? zemin = null, bool ortala = false, int boyut = 17)
    {
        var ozellik = new W.TableCellProperties(new W.TableCellWidth { Type = W.TableWidthUnitValues.Pct, Width = genislik.ToString() });
        if (zemin is not null) ozellik.Append(new W.Shading { Val = W.ShadingPatternValues.Clear, Fill = zemin, Color = "auto" });
        var p = Paragraf(metin, kalin, ortala: ortala, boyut: boyut);
        p.ParagraphProperties!.SpacingBetweenLines = new W.SpacingBetweenLines { After = "0" };
        return new W.TableCell(ozellik, p);
    }

    private static W.Table YeniTablo(bool baslikTekrar = false)
    {
        var kenar = new W.TableBorders(
            new W.TopBorder { Val = W.BorderValues.Single, Size = 4, Color = "999999" }, new W.BottomBorder { Val = W.BorderValues.Single, Size = 4, Color = "999999" },
            new W.LeftBorder { Val = W.BorderValues.Single, Size = 4, Color = "999999" }, new W.RightBorder { Val = W.BorderValues.Single, Size = 4, Color = "999999" },
            new W.InsideHorizontalBorder { Val = W.BorderValues.Single, Size = 4, Color = "999999" },
            new W.InsideVerticalBorder { Val = W.BorderValues.Single, Size = 4, Color = "999999" });
        return new W.Table(new W.TableProperties(new W.TableWidth { Type = W.TableWidthUnitValues.Pct, Width = "5000" }, kenar,
            new W.TableCellMarginDefault(new W.TopMargin { Width = "30", Type = W.TableWidthUnitValues.Dxa },
                new W.TableCellLeftMargin { Width = 60, Type = W.TableWidthValues.Dxa },
                new W.BottomMargin { Width = "30", Type = W.TableWidthUnitValues.Dxa },
                new W.TableCellRightMargin { Width = 60, Type = W.TableWidthValues.Dxa })));
    }

    private static W.Table WordBilgiler(List<(string Ad, string Deger)> ciftler, string zemin)
    {
        var t = YeniTablo();
        for (var i = 0; i < ciftler.Count; i += 2)
        {
            var satir = new W.TableRow(Hucre(ciftler[i].Ad, 700, true, zemin), Hucre(ciftler[i].Deger, 1800));
            if (i + 1 < ciftler.Count) satir.Append(Hucre(ciftler[i + 1].Ad, 700, true, zemin), Hucre(ciftler[i + 1].Deger, 1800));
            else satir.Append(Hucre("", 700), Hucre("", 1800));
            t.Append(satir);
        }
        return t;
    }

    private static W.Table WordTablo(RaporTablosu tablo)
    {
        var t = YeniTablo();
        var g = Genislikler(tablo);
        var toplam = g.Sum();
        var yuzde = g.Select(x => (int)Math.Round(5000 * x / toplam)).ToArray();
        var baslik = new W.TableRow(new W.TableRowProperties(new W.TableHeader()));
        for (var i = 0; i < tablo.Basliklar.Length; i++) baslik.Append(Hucre(tablo.Basliklar[i], yuzde[i], true, BaslikZemin, true, 15));
        t.Append(baslik);
        foreach (var s in tablo.Satirlar)
        {
            var satir = new W.TableRow(new W.TableRowProperties(new W.CantSplit()));
            for (var i = 0; i < tablo.Basliklar.Length; i++) satir.Append(Hucre(s.ElementAtOrDefault(i) ?? "", yuzde[i], boyut: 16));
            t.Append(satir);
        }
        return t;
    }

    private static float[] Genislikler(RaporTablosu t) =>
        Enumerable.Range(0, t.Basliklar.Length).Select(i => t.Genislikler?.ElementAtOrDefault(i) is > 0 and var g ? g : 1f).ToArray();

    /// <summary>Satır içi resim (OpenXML çizim bloğu).</summary>
    private static W.Drawing Resim(string iliski, long en, long boy) => new(
        new DW.Inline(
            new DW.Extent { Cx = en, Cy = boy },
            new DW.EffectExtent { LeftEdge = 0, TopEdge = 0, RightEdge = 0, BottomEdge = 0 },
            new DW.DocProperties { Id = 1U, Name = "Logo" },
            new DW.NonVisualGraphicFrameDrawingProperties(new A.GraphicFrameLocks { NoChangeAspect = true }),
            new A.Graphic(new A.GraphicData(
                new PIC.Picture(
                    new PIC.NonVisualPictureProperties(new PIC.NonVisualDrawingProperties { Id = 0U, Name = "logo.png" }, new PIC.NonVisualPictureDrawingProperties()),
                    new PIC.BlipFill(new A.Blip { Embed = iliski }, new A.Stretch(new A.FillRectangle())),
                    new PIC.ShapeProperties(new A.Transform2D(new A.Offset { X = 0, Y = 0 }, new A.Extents { Cx = en, Cy = boy }),
                        new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle })))
            { Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture" }))
        { DistanceFromTop = 0U, DistanceFromBottom = 0U, DistanceFromLeft = 0U, DistanceFromRight = 0U });

    // ------------------------------------------------------------------------------------------------------------------ Excel

    public static byte[] Excel(RaporBelgesi r)
    {
        using var wb = new XLWorkbook();
        wb.Style.Font.FontName = "Calibri";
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
            rg.Style.Font.SetBold().Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
            satir++;
        }
        ws.Range(satir - 1, 2, satir - 1, sutun - 1).Style.Font.SetFontColor(XLColor.FromHtml("#" + Lacivert)).Font.SetFontSize(12);
        satir++;

        satir = ExcelBilgiler(ws, satir, sutun, r.UstBilgi.Alanlar(), BaslikZemin) + 1;
        foreach (var b in r.Bolumler)
        {
            var bas = ws.Range(satir, 1, satir, sutun).Merge();
            bas.Value = b.Baslik.ToUpper(ResmiFormUretici.Tr);
            bas.Style.Font.SetBold().Font.SetFontColor(XLColor.FromHtml("#" + Lacivert))
                .Border.SetBottomBorder(XLBorderStyleValues.Medium).Border.SetBottomBorderColor(XLColor.FromHtml("#" + Lacivert));
            satir++;
            foreach (var o in b.Ogeler)
                switch (o)
                {
                    case RaporParagrafi pr:
                        var p = ws.Range(satir, 1, satir, sutun).Merge();
                        p.Value = pr.Metin;
                        p.Style.Alignment.SetWrapText().Alignment.SetVertical(XLAlignmentVerticalValues.Top);
                        if (pr.Kucuk) p.Style.Font.SetItalic().Font.SetFontSize(8).Font.SetFontColor(XLColor.FromHtml("#555555"));
                        ws.Row(satir).Height = Math.Max(15, 13 * (pr.Metin.Split('\n').Length + pr.Metin.Length / (sutun * 14)));
                        satir++;
                        break;
                    case RaporBilgileri bi:
                        satir = ExcelBilgiler(ws, satir, sutun, bi.Ciftler, "F2F2F2");
                        break;
                    case RaporTablosu t:
                        satir = ExcelTablo(ws, satir, t);
                        break;
                }
            satir++;
        }
        if (r.AltNot is not null)
        {
            var n = ws.Range(satir, 1, satir, sutun).Merge();
            n.Value = r.AltNot;
            n.Style.Font.SetItalic().Font.SetFontSize(8).Alignment.SetWrapText();
            ws.Row(satir).Height = 24;
        }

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

    private static int ExcelBilgiler(IXLWorksheet ws, int satir, int sutun, List<(string Ad, string Deger)> ciftler, string zemin)
    {
        var orta = sutun / 2;
        var bas = satir;
        for (var i = 0; i < ciftler.Count; i += 2, satir++)
        {
            ws.Cell(satir, 1).Value = ciftler[i].Ad;
            ws.Range(satir, 2, satir, orta).Merge().Value = ciftler[i].Deger;
            if (i + 1 < ciftler.Count)
            {
                ws.Cell(satir, orta + 1).Value = ciftler[i + 1].Ad;
                ws.Range(satir, orta + 2, satir, sutun).Merge().Value = ciftler[i + 1].Deger;
            }
            ws.Cell(satir, 1).Style.Font.SetBold().Fill.SetBackgroundColor(XLColor.FromHtml("#" + zemin));
            ws.Cell(satir, orta + 1).Style.Font.SetBold().Fill.SetBackgroundColor(XLColor.FromHtml("#" + zemin));
            ws.Range(satir, 1, satir, sutun).Style.Alignment.SetWrapText().Alignment.SetVertical(XLAlignmentVerticalValues.Top);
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
        ws.Range(satir, 1, satir, t.Basliklar.Length).Style.Font.SetBold().Font.SetFontSize(9)
            .Fill.SetBackgroundColor(XLColor.FromHtml("#" + BaslikZemin)).Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center).Alignment.SetWrapText();
        satir++;
        foreach (var s in t.Satirlar)
        {
            for (var i = 0; i < t.Basliklar.Length; i++) ws.Cell(satir, i + 1).Value = s.ElementAtOrDefault(i) ?? "";
            satir++;
        }
        var rg = ws.Range(bas, 1, satir - 1, t.Basliklar.Length);
        ResmiFormUretici.Cerceve(rg);
        rg.Style.Alignment.SetWrapText().Alignment.SetVertical(XLAlignmentVerticalValues.Top);
        return satir;
    }
}
