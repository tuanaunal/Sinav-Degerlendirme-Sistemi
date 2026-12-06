using ClosedXML.Excel;
using Sds.Api.Controllers;
using Sds.Api.Domain;
using static Sds.Api.Degerlendirme.ResmiFormUretici;

namespace Sds.Api.Degerlendirme;

/// <summary>
/// Öğrenci performans raporu (tek sayfa Excel): öğrencinin puanları ve sınıftaki yeri, soru soru cevapları ile sınıfın aynı
/// sorudaki başarısı, öğrenme çıktısı başarısının sınıf başarısıyla karşılaştırması. Bireysel rapor olduğu için kimliklidir.
/// </summary>
public static class OgrenciRaporuUretici
{
    public static (byte[] Icerik, string DosyaAdi) Uret(Ders ders, SinavAnaliziYaniti analiz, OgrenciAnalizi o, decimal maksimumPuan)
    {
        var turAdi = analiz.Genel.Tur switch { "Vize" => "Vize", "Final" => "Final", _ => "Bütünleme" };
        var ogretimTuru = ders.OgretimTuru == OgretimTuru.IkinciOgretim ? "İÖ" : "NÖ";
        var baslik = $"{ders.Ad.ToUpper(Tr)} ({ogretimTuru}) DERSİ — {turAdi.ToUpper(Tr)}";

        using var wb = new XLWorkbook();
        wb.Style.Font.FontName = "Cambria";
        wb.Style.Font.FontSize = 10;
        var ws = wb.AddWorksheet("Öğrenci Raporu");
        UstBilgi(ws, baslik, "1/1", 8, "ÖĞRENCİ PERFORMANS RAPORU");

        // Öğrenci ve puan bilgileri
        Bolum(ws, 8, 1, 8, "ÖĞRENCİ");
        var yuzluk = o.DuzeltilmisPuan is { } dp ? dp * 100 / maksimumPuan : 0;
        string[][] bilgi =
        [
            ["Öğrenci No", o.OgrenciNo, "Ad Soyad", o.AdSoyad],
            ["Ders", $"{ders.Kod} {ders.Ad}", "Dönem", $"{ders.AkademikYil} {(ders.Donem == Donem.Guz ? "Güz" : "Bahar")}"],
            ["Öğretim Elemanı", string.Join(", ", ders.Egitmenler.Select(e => e.Kullanici.TamAd)), "Kitapçık", o.Kitapcik?.ToString() ?? "-"],
            ["Ham Puan", Sayi(o.HamPuan), "Eklemeler", o.Eklemeler == 0 ? "-" : $"+{Sayi(o.Eklemeler)}"],
            ["Sınav Notu", $"{Sayi(o.DuzeltilmisPuan)} / {Sayi(maksimumPuan)}", "Harf Notu", o.HarfNotu ?? "-"],
            ["Sınıf Ortalaması", Sayi(analiz.Ozet.Ortalama), "Sınıf Medyanı", Sayi(analiz.Ozet.Medyan)],
        ];
        var r = 9;
        foreach (var b in bilgi)
        {
            ws.Cell(r, 1).Value = b[0]; ws.Range(r, 2, r, 4).Merge().Value = b[1];
            ws.Cell(r, 5).Value = b[2]; ws.Range(r, 6, r, 8).Merge().Value = b[3];
            ws.Cell(r, 1).Style.Font.SetBold(); ws.Cell(r, 5).Style.Font.SetBold();
            r++;
        }
        Cerceve(ws.Range(9, 1, r - 1, 8));
        ws.Cell(r, 1).Value = $"Sınıfa göre: 100 üzerinden {Sayi(Math.Round(yuzluk, 1))} puan; sınıf ortalaması {Sayi(analiz.Ozet.Ortalama)}, " +
                              $"{analiz.Ozet.Giren} öğrenci sınava girdi.";
        ws.Cell(r, 1).Style.Font.SetItalic().Font.SetFontSize(9);

        // Soru soru
        r += 2;
        Bolum(ws, r, 1, 8, "SORULAR");
        Basliklar(ws, r + 1, 1, ["SORU", "VERİLEN", "DOĞRU CEVAP", "SONUÇ", "PUAN", "MAKS.", "SINIF BAŞARISI", "DEĞERLENDİRME"]);
        var sinif = analiz.Sorular.ToDictionary(q => q.SoruNo);
        var sr = r + 2;
        foreach (var q in o.Sorular)
        {
            var s = sinif.GetValueOrDefault(q.SoruNo);
            var puanli = q.DogruCevap is null;
            ws.Cell(sr, 1).Value = $"S{q.SoruNo}";
            ws.Cell(sr, 2).Value = puanli ? "-" : q.Verilen ?? "Boş";
            ws.Cell(sr, 3).Value = q.DogruCevap ?? "-";
            ws.Cell(sr, 4).Value = s?.Iptal == true ? "İptal" : puanli ? (q.Puan >= q.MaksPuan ? "Tam" : q.Puan > 0 ? "Kısmi" : "Puan yok") : q.DogruMu == true ? "Doğru" : q.Verilen is null ? "Boş" : "Yanlış";
            ws.Cell(sr, 5).Value = q.Puan;
            ws.Cell(sr, 6).Value = q.MaksPuan;
            ws.Cell(sr, 7).Value = s is null ? "-" : $"%{Sayi(s.BasariOrani)}";
            // Sınıfın çoğu yapmışken öğrenci yapamadıysa ya da tersi: dikkat çekici sorular
            var oran = q.MaksPuan == 0 ? 0 : q.Puan * 100 / q.MaksPuan;
            ws.Cell(sr, 8).Value = s is null || s.Iptal ? "" : oran < 50 && s.BasariOrani >= 70 ? "Sınıfın çoğu yaptı; tekrar edilmeli"
                : oran >= 50 && s.BasariOrani < 30 ? "Sınıfın çoğunun zorlandığı soru" : "";
            if (!puanli && q.DogruMu == true || puanli && q.Puan >= q.MaksPuan) ws.Cell(sr, 4).Style.Font.SetFontColor(XLColor.FromHtml("#047857"));
            else if (s?.Iptal != true) ws.Cell(sr, 4).Style.Font.SetFontColor(XLColor.FromHtml("#B91C1C"));
            sr++;
        }
        Cerceve(ws.Range(r + 1, 1, sr - 1, 8));
        ws.Range(r + 2, 1, sr - 1, 7).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

        // Öğrenme çıktıları
        var cr = sr + 1;
        Bolum(ws, cr, 1, 8, "ÖĞRENME ÇIKTILARI");
        Basliklar(ws, cr + 1, 1, ["ÇIKTI", "AÇIKLAMA", "", "", "ALINAN / ALINABİLECEK", "ÖĞRENCİ", "SINIF", "DURUM"]);
        ws.Range(cr + 1, 2, cr + 1, 4).Merge();
        var ci = cr + 2;
        var esik = analiz.Esikler?.CiktiBasariEsigi ?? 50;
        foreach (var c in o.Ciktilar ?? [])
        {
            var sinifC = analiz.Ciktilar.FirstOrDefault(x => x.SiraNo == c.SiraNo);
            ws.Cell(ci, 1).Value = $"ÖÇ{c.SiraNo}";
            var ac = ws.Range(ci, 2, ci, 4).Merge();
            ac.Value = c.Aciklama;
            ac.Style.Alignment.SetWrapText();
            ws.Cell(ci, 5).Value = $"{Sayi(c.AlinanPuan)} / {Sayi(c.ToplamPuan)}";
            ws.Cell(ci, 6).Value = c.Basari is { } b ? $"%{Sayi(b)}" : "-";
            ws.Cell(ci, 7).Value = sinifC?.BasariOrani is { } sb ? $"%{Sayi(sb)}" : "-";
            ws.Cell(ci, 8).Value = c.Basarili ? $"Eşiğin üstünde (%{esik})" : $"Eşiğin altında (%{esik})";
            ws.Cell(ci, 8).Style.Font.SetFontColor(c.Basarili ? XLColor.FromHtml("#047857") : XLColor.FromHtml("#B91C1C"));
            ws.Row(ci).Height = Math.Max(16, 14 * Math.Ceiling(c.Aciklama.Length / 45.0));
            ci++;
        }
        if (o.Ciktilar is not { Count: > 0 }) ws.Range(ci, 1, ci++, 8).Merge().Value = "Bu sınavda öğrenme çıktısı ilişkilendirilmedi.";
        Cerceve(ws.Range(cr + 1, 1, ci - 1, 8));
        ws.Range(cr + 2, 5, ci - 1, 8).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
        ws.Range(cr + 2, 1, ci - 1, 8).Style.Alignment.SetVertical(XLAlignmentVerticalValues.Center);

        ws.Cell(ci + 1, 1).Value = $"Rapor tarihi: {DateTime.Now.ToString("d.MM.yyyy HH:mm", Tr)}. Bu rapor yalnızca ilgili öğrenciye ve dersin öğretim elemanına aittir; kişisel veri içerir.";
        ws.Cell(ci + 1, 1).Style.Font.SetItalic().Font.SetFontSize(8);

        ws.Column(1).Width = 14; ws.Column(2).Width = 12; ws.Column(3).Width = 13; ws.Column(4).Width = 11;
        ws.Column(5).Width = 16; ws.Column(6).Width = 12; ws.Column(7).Width = 14; ws.Column(8).Width = 32;
        Sayfa(ws, XLPageOrientation.Portrait);

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return (ms.ToArray(), $"{ders.Kod}_{Ascii(turAdi)}_{o.OgrenciNo}_Performans_Raporu.xlsx");
    }
}
