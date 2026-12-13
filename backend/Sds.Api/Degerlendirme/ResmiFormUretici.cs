using System.Globalization;
using System.Reflection;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers;
using Sds.Api.Data;
using Sds.Api.Degerlendirme.Raporlama;
using Sds.Api.Domain;

namespace Sds.Api.Degerlendirme;

/// <summary>
/// AMÜDEK / MÜDEK süreçleri için "Sınav Başarısı Analiz ve Değerlendirme Formu" (Excel).
/// Sayfalar: Analiz (ders ve sınav bilgileri, puan aralıkları, öğrenme çıktıları, değerlendirme),
/// Liste (öğrenci bazlı soru puanları) ve İÖK Kâğıt (en yüksek, orta ve en düşük puanlı, arşivlenecek örnek kâğıtlar).
/// </summary>
public static class ResmiFormUretici
{
    internal static readonly CultureInfo Tr = new("tr-TR");
    internal static readonly XLColor Lacivert = XLColor.FromHtml("#0D2D5E");
    internal static readonly XLColor BaslikZemin = XLColor.FromHtml("#D9E1F2");
    internal static readonly XLColor AltinZemin = XLColor.FromHtml("#FFF2CC");

    // Videodaki bölüm formlarından okunan doküman numaraları
    private const string AnalizDokumanNo = "TF-BM-SBA-01";
    private const string KagitDokumanNo = "TF-BM-SBA-02";

    /// <param name="kimlikAcik">true: öğrenci numarası ve adı açık yazılır (yalnızca dersin eğitmeninin kendi arşivi için)</param>
    public static async Task<(byte[] Icerik, string DosyaAdi)> UretAsync(SdsDbContext db, Sinav sinav, bool kimlikAcik = false)
    {
        var (gizle, analiz, ders, sorular, araliklar, sonuclar) = await VeriAsync(db, sinav, kimlikAcik);
        var bolum = ders.Bolum.Ad;

        decimal Not(SinavSonucu s) => Yuzluk(s, sinav);
        var girenler = sonuclar.Where(s => s.SinavaGirdi).ToList();
        var turAdi = SinavAnahtari.Ad(sinav);
        var ogretimTuru = ders.OgretimTuru == OgretimTuru.NormalOgretim ? "NÖ" : "İÖ";
        var baslik = $"{ders.Ad.ToUpper(Tr)} ({ogretimTuru}) DERSİ";

        using var wb = new XLWorkbook();
        wb.Style.Font.FontName = "Cambria";
        wb.Style.Font.FontSize = 10;

        // ---------------------------------------------------------------- Analiz
        var ws = wb.AddWorksheet("Analiz");
        UstBilgi(ws, bolum, baslik, "1/3", 10, dokumanNo: AnalizDokumanNo);

        var r = 8;
        Bolum(ws, r, 1, 4, "DERS BİLGİLERİ");
        Bolum(ws, r, 6, 10, "SINAV BİLGİLERİ");
        var dersBilgi = new (string, string)[]
        {
            ("Adı", ders.Ad), ("Öğr. Türü", ders.OgretimTuru == OgretimTuru.NormalOgretim ? "NORMAL ÖĞRETİM" : "İKİNCİ ÖĞRETİM"),
            ("Kodu", ders.Kod), ("Öğr. Yılı", ders.AkademikYil), ("Sınıfı", ders.Sinif.ToString()),
            ("Dönemi", ders.Donem == Donem.Guz ? "GÜZ" : "BAHAR"),
            ("Öğr. Elm.", string.Join(", ", ders.Egitmenler.Select(e => e.Kullanici.TamAd))), ("Öğr. Sayısı", sonuclar.Count.ToString()),
        };
        var yuzlukler = girenler.Select(Not).ToList();
        var ort15Haric = yuzlukler.Where(p => p > 15).DefaultIfEmpty().Average();
        var sinavBilgi = new (string, string)[]
        {
            ("Türü", turAdi), ("Tarihi", sinav.Tarih?.ToString("dd.MM.yyyy") ?? ""),
            ("Grup Sayısı", sinav.KitapcikSayisi.ToString()), ("Soru Sayısı", sinav.Format == SinavFormati.Karma ? $"{sinav.SoruSayisi} ({sinav.TestSoruSayisi} test + {sinav.KlasikSoruSayisi} klasik)" : sinav.SoruSayisi.ToString()),
            ("Öğr. Sayısı", girenler.Count.ToString()), ("Girmeyen Öğr. Sayısı", (sonuclar.Count - girenler.Count).ToString()),
            ("Std. Sapması", Sayi(analiz.Ozet.StandartSapma)), ("Ort (0-15 Dahil)", Sayi(analiz.Ozet.Ortalama)),
            ("Ort (0-15 Hariç)", Sayi(yuzlukler.Any(p => p > 15) ? Math.Round(ort15Haric, 2) : null)),
        };
        for (var i = 0; i < Math.Max(dersBilgi.Length, sinavBilgi.Length); i++)
        {
            if (i < dersBilgi.Length) Satir(ws, r + 1 + i, 1, dersBilgi[i].Item1, 2, 4, dersBilgi[i].Item2);
            if (i < sinavBilgi.Length) Satir(ws, r + 1 + i, 6, sinavBilgi[i].Item1, 7, 8, sinavBilgi[i].Item2);
        }

        var ar = r + 11;
        Bolum(ws, ar, 1, 4, "PUAN ARALIKLARINA GÖRE DAĞILIM");
        Basliklar(ws, ar + 1, 1, ["ARALIK", "", "ÖĞ. SAY.", "YÜZDE"]);
        ws.Range(ar + 1, 1, ar + 1, 2).Merge();
        for (var i = 0; i < araliklar.Count; i++)
        {
            var (etiket, sayi) = araliklar[i];
            var satir = ar + 2 + i;
            ws.Range(satir, 1, satir, 2).Merge().Value = etiket;
            ws.Cell(satir, 3).Value = sayi;
            ws.Cell(satir, 4).Value = $"% {SinavAnalizServisi.Yuzde(sayi, girenler.Count).ToString("0.#", Tr)}";
            ws.Range(satir, 1, satir, 4).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
        }
        Cerceve(ws.Range(ar + 1, 1, ar + 1 + araliklar.Count, 4));

        // Başarı özeti (aralık tablosunun yanında)
        Bolum(ws, ar, 6, 10, "BAŞARI ÖZETİ");
        var basari = new (string, string)[]
        {
            ("Geçme Sınırı", $"{analiz.GecmeSiniri} puan"), ("Başarı Oranı", analiz.BasariOrani is { } bo ? $"% {bo.ToString("0.#", Tr)}" : "-"),
            ("Medyan", Sayi(analiz.Ozet.Medyan)), ("En Düşük Puan", Sayi(analiz.Ozet.EnDusuk)), ("En Yüksek Puan", Sayi(analiz.Ozet.EnYuksek)),
        };
        for (var i = 0; i < basari.Length; i++) Satir(ws, ar + 1 + i, 6, basari[i].Item1, 7, 8, basari[i].Item2);

        // Öğrenme çıktıları (tam genişlik)
        var cr = ar + 3 + araliklar.Count;
        Bolum(ws, cr, 1, 10, "ÖĞRENME ÇIKTILARI");
        Basliklar(ws, cr + 1, 1, ["No", "Öğrenme Çıktısı", "", "", "", "İlişkili Sorular", "", "", "Başarı", ""]);
        ws.Range(cr + 1, 2, cr + 1, 5).Merge(); ws.Range(cr + 1, 6, cr + 1, 8).Merge(); ws.Range(cr + 1, 9, cr + 1, 10).Merge();
        var ci = cr + 2;
        foreach (var c in analiz.Ciktilar)
        {
            ws.Cell(ci, 1).Value = $"ÖÇ{c.SiraNo}";
            var ac = ws.Range(ci, 2, ci, 5).Merge();
            ac.Value = c.Aciklama;
            ac.Style.Alignment.SetWrapText();
            ws.Range(ci, 6, ci, 8).Merge().Value = string.Join(", ", c.Sorular.Select(n => $"S{n}"));
            ws.Range(ci, 6, ci, 8).Style.Alignment.SetWrapText();
            ws.Range(ci, 9, ci, 10).Merge().Value = c.Durum switch
            {
                CiktiHesabi.Olculmedi => "Ölçülmedi",
                CiktiHesabi.YetersizVeri => c.BasariOrani is { } y ? $"% {y.ToString("0.#", Tr)} (yetersiz veri)" : "Yetersiz veri",
                _ => c.BasariOrani is { } b ? $"% {b.ToString("0.#", Tr)}" : "-",
            };
            if (c.Durum == CiktiHesabi.HedefAltinda) ws.Range(ci, 9, ci, 10).Style.Fill.SetBackgroundColor(XLColor.FromHtml("#FDE2E2"));
            ws.Range(ci, 1, ci, 10).Style.Alignment.SetVertical(XLAlignmentVerticalValues.Center);
            ws.Cell(ci, 1).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
            ws.Range(ci, 9, ci, 10).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
            ws.Row(ci).Height = Math.Max(16, 14 * Math.Ceiling(c.Aciklama.Length / 70.0));
            ci++;
        }
        if (analiz.Ciktilar.Count == 0) ws.Range(ci, 2, ci++, 10).Merge().Value = "Öğrenme çıktısı ilişkilendirilmedi.";
        Cerceve(ws.Range(cr + 1, 1, ci - 1, 10));

        // Soruların ders öğrenim çıktıları ile ilişkilendirilmesi (satır: soru, sütun: çıktı)
        var mr = ci + 1;
        if (analiz.Ciktilar.Count > 0)
        {
            var ciktiSayisi = Math.Min(analiz.Ciktilar.Count, 9);
            Bolum(ws, mr, 1, 10, "SORULARIN DERS ÖĞRENİM ÇIKTILARI İLE İLİŞKİLENDİRİLMESİ");
            Basliklar(ws, mr + 1, 1, ["SORU NO", .. analiz.Ciktilar.Take(ciktiSayisi).Select(c => $"ÖÇ{c.SiraNo}")]);
            for (var i = 0; i < sorular.Count; i++)
            {
                var satir = mr + 2 + i;
                ws.Cell(satir, 1).Value = sorular[i].SoruNo;
                for (var j = 0; j < ciktiSayisi; j++)
                    if (analiz.Ciktilar[j].Sorular.Contains(sorular[i].SoruNo)) ws.Cell(satir, 2 + j).Value = "X";
            }
            var mSon = mr + 1 + sorular.Count;
            Cerceve(ws.Range(mr + 1, 1, mSon, 1 + ciktiSayisi));
            ws.Range(mr + 2, 1, mSon, 1 + ciktiSayisi).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center).Font.SetFontSize(9);
            ci = mSon + 1;
        }

        // Sınavın değerlendirmesi
        var dr = ci + 1;
        Bolum(ws, dr, 1, 10, "SINAVIN DEĞERLENDİRMESİ");
        var metin = string.IsNullOrWhiteSpace(sinav.DegerlendirmeMetni) ? OtomatikDegerlendirme(analiz) : sinav.DegerlendirmeMetni;
        var dm = ws.Range(dr + 1, 1, dr + 10, 10).Merge();
        dm.Value = metin;
        dm.Style.Alignment.SetWrapText().Alignment.SetVertical(XLAlignmentVerticalValues.Top);
        Cerceve(dm);

        var ir = dr + 12;
        ws.Range(ir, 6, ir, 10).Merge().Value = "Dersin Öğretim Elemanı";
        ws.Range(ir + 1, 6, ir + 1, 10).Merge().Value = string.Join(", ", ders.Egitmenler.Select(e => e.Kullanici.TamAd.ToUpper(Tr)));
        ws.Range(ir + 2, 6, ir + 2, 10).Merge().Value = DateTime.Now.ToString("dd.MM.yyyy", Tr);
        ws.Range(ir + 3, 6, ir + 3, 10).Merge().Value = "İmza: ..............................";
        ws.Range(ir, 6, ir + 3, 10).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center).Font.SetBold();

        ws.Column(1).Width = 11; ws.Column(2).Width = 34; ws.Column(3).Width = 13; ws.Column(4).Width = 13; ws.Column(5).Width = 2;
        ws.Column(6).Width = 12; ws.Column(7).Width = 10; ws.Column(8).Width = 14; ws.Column(9).Width = 8; ws.Column(10).Width = 8;
        Sayfa(ws, XLPageOrientation.Portrait);

        // ---------------------------------------------------------------- Liste
        var wl = wb.AddWorksheet("Liste");
        var sonSutun = 4 + sorular.Count;
        UstBilgi(wl, bolum, baslik, "2/3", sonSutun, dokumanNo: AnalizDokumanNo);
        wl.Range(8, 1, 8, 4).Merge().Value = "SORULARA GÖRE ORT. PUANLAR";
        wl.Range(8, 1, 8, 4).Style.Font.SetBold().Fill.SetBackgroundColor(BaslikZemin).Alignment.SetHorizontal(XLAlignmentHorizontalValues.Right);
        for (var i = 0; i < sorular.Count; i++)
        {
            var q = analiz.Sorular[i];
            wl.Cell(8, 5 + i).Value = Math.Round(q.OrtalamaPuan, 2);
            wl.Cell(9, 5 + i).Value = q.Iptal ? "(İptal)" : $"(%{q.BasariOrani.ToString("0", Tr)})";
        }
        wl.Range(8, 5, 9, sonSutun).Style.Font.SetFontSize(8).Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center).Fill.SetBackgroundColor(AltinZemin);
        if (gizle.Aciklama is { } gizliNot)
        {
            var gn = wl.Range(9, 1, 9, 4).Merge();
            gn.Value = gizliNot;
            gn.Style.Font.SetItalic().Font.SetFontSize(7).Alignment.SetWrapText();
            wl.Row(9).Height = 30;
        }
        Basliklar(wl, 10, 1, ["S.N", "ÖĞR. NO", "ÖĞRENCİ ADI SOYADI", "PUAN", .. sorular.Select(q => $"S{q.SoruNo}")]);
        var lr = 11;
        var sira = 1;
        foreach (var s in girenler.Concat(sonuclar.Where(x => !x.SinavaGirdi)))
        {
            wl.Cell(lr, 1).Value = sira++;
            wl.Cell(lr, 2).Value = gizle.No(s.Ogrenci.OgrenciNo);
            wl.Cell(lr, 3).Value = gizle.Ad(s.Ogrenci.OgrenciNo, s.Ogrenci.AdSoyad);
            if (s.SinavaGirdi)
            {
                wl.Cell(lr, 4).Value = Not(s);
                foreach (var c in s.SoruCevaplari) wl.Cell(lr, 4 + c.SoruNo).Value = c.Puan;
            }
            else
            {
                wl.Cell(lr, 4).Value = "GİRMEDİ";
                wl.Range(lr, 1, lr, sonSutun).Style.Font.SetFontColor(XLColor.Gray);
            }
            lr++;
        }
        Cerceve(wl.Range(10, 1, lr - 1, sonSutun));
        wl.Range(11, 4, lr - 1, sonSutun).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
        wl.Column(1).Width = 5; wl.Column(2).Width = 12; wl.Column(3).Width = 28; wl.Column(4).Width = 9;
        for (var i = 0; i < sorular.Count; i++) wl.Column(5 + i).Width = 5.5;
        wl.SheetView.FreezeRows(10);
        Sayfa(wl, XLPageOrientation.Landscape);
        wl.PageSetup.SetRowsToRepeatAtTop(10, 10);

        // ---------------------------------------------------------------- İÖK Kâğıt
        var wi = wb.AddWorksheet("İÖK Kâğıt");
        UstBilgi(wi, bolum, baslik, "1/1", sonSutun, "İYİ/ORTA/KÖTÜ SINAV KÂĞIDI BİLGİLERİ", KagitDokumanNo, "06.02.2025", "01");
        var ir2 = 8;
        if (girenler.Count > 0)
        {
            foreach (var (baslikMetni, kagitlar) in OrnekGruplari(girenler, sinav, analiz))
            {
                var rg = wi.Range(ir2, 1, ir2, sonSutun).Merge();
                rg.Value = baslikMetni;
                rg.Style.Font.SetBold().Font.SetFontSize(11).Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
                Basliklar(wi, ir2 + 1, 1, ["SN", "ÖĞR. NO", "ÖĞRENCİ ADI SOYADI", "PUAN", .. sorular.Select(q => q.SoruNo.ToString())]);
                var k = ir2 + 2;
                var n = 1;
                foreach (var s in kagitlar)
                {
                    wi.Cell(k, 1).Value = n++;
                    wi.Cell(k, 2).Value = gizle.No(s.Ogrenci.OgrenciNo);
                    wi.Cell(k, 3).Value = gizle.Ad(s.Ogrenci.OgrenciNo, s.Ogrenci.AdSoyad);
                    wi.Cell(k, 4).Value = Not(s);
                    foreach (var c in s.SoruCevaplari) wi.Cell(k, 4 + c.SoruNo).Value = c.Puan;
                    k++;
                }
                Cerceve(wi.Range(ir2 + 1, 1, k - 1, sonSutun));
                wi.Range(ir2 + 2, 4, Math.Max(k - 1, ir2 + 2), sonSutun).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
                ir2 = k + 1;
            }
            wi.Cell(ir2, 1).Value = "Bu öğrencilerin sınav kâğıtları ders dosyasında iyi / orta / kötü örnek olarak arşivlenmelidir." +
                                    (gizle.Etkin ? " Kimlikler gizlidir; kâğıtları bulmak için dersin öğretim elemanı kimlikli formu indirebilir." : "");
            wi.Cell(ir2, 1).Style.Font.SetItalic().Font.SetFontSize(9);
        }
        wi.Column(1).Width = 5; wi.Column(2).Width = 12; wi.Column(3).Width = 28; wi.Column(4).Width = 9;
        for (var i = 0; i < sorular.Count; i++) wi.Column(5 + i).Width = 5.5;
        Sayfa(wi, XLPageOrientation.Landscape);

        if (analiz.ProgramCiktilari is { Count: > 0 } pcler)
            ProgramCiktisiSayfasi(wb, pcler, ws2 => UstBilgi(ws2, bolum, baslik, "Ek", 6, dokumanNo: AnalizDokumanNo),
                "Program çıktısı başarısı, katkı veren öğrenme çıktılarının bu sınavdaki başarı oranlarının katkı düzeyiyle ağırlıklı ortalamasıdır.");

        MaddeAnaliziSayfasi(wb, analiz, ws2 => UstBilgi(ws2, bolum, baslik, "Ek", 6, dokumanNo: AnalizDokumanNo));

        // Öğretim elemanının kabul ettiği (veya düzenlediği / kendi yazdığı) iyileştirme önerileri
        var oneriler = await db.IyilestirmeOnerileri.AsNoTracking()
            .Where(o => o.SinavId == sinav.Id && (o.Durum == OneriDurumu.Kabul || o.Durum == OneriDurumu.Duzenlendi))
            .OrderBy(o => o.Sira).ToListAsync();
        if (oneriler.Count > 0)
        {
            var wo = wb.AddWorksheet("İyileştirme Önerileri");
            UstBilgi(wo, bolum, baslik, "Ek", 4, dokumanNo: AnalizDokumanNo);
            Basliklar(wo, 8, 1, ["NO", "ÖNERİ", "GEREKÇE (ANALİZ VERİSİ)", "KARAR"]);
            var or2 = 9;
            foreach (var o in oneriler)
            {
                wo.Cell(or2, 1).Value = or2 - 8;
                wo.Cell(or2, 2).Value = $"{o.Baslik}\n{o.DuzenlenmisMetin ?? o.Metin}";
                wo.Cell(or2, 3).Value = string.Join("\n", OneriUretici.Dayanaklar(o.DayanaklarJson).Select(OneriUretici.DayanakMetni));
                wo.Cell(or2, 4).Value = $"{(o.Durum == OneriDurumu.Duzenlendi ? "Düzenlenerek kabul" : "Kabul")} — {o.KararVeren}";
                wo.Range(or2, 2, or2, 4).Style.Alignment.SetWrapText();
                wo.Row(or2).Height = Math.Max(30, 14 * Math.Ceiling(((o.DuzenlenmisMetin ?? o.Metin).Length + o.Baslik.Length) / 60.0));
                or2++;
            }
            Cerceve(wo.Range(8, 1, or2 - 1, 4));
            wo.Range(9, 1, or2 - 1, 4).Style.Alignment.SetVertical(XLAlignmentVerticalValues.Top);
            wo.Column(1).Width = 6; wo.Column(2).Width = 60; wo.Column(3).Width = 30; wo.Column(4).Width = 34;
            wo.Cell(or2 + 1, 1).Value = "Yalnızca dersin öğretim elemanınca kabul edilen öneriler yer alır; gerekçe sayıları sınav analizindendir.";
            wo.Cell(or2 + 1, 1).Style.Font.SetItalic().Font.SetFontSize(9);
            Sayfa(wo, XLPageOrientation.Landscape);
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return (ms.ToArray(), $"{ders.Kod}_{Ascii(SinavAnahtari.DosyaAdi(turAdi))}_Sinav_Basarisi_Analiz_Formu.xlsx");
    }

    private record FormVerisi(KimlikGizleyici Gizle, SinavAnaliziYaniti Analiz, Ders Ders, List<SinavSorusu> Sorular, List<(string Etiket, int Sayi)> Araliklar, List<SinavSonucu> Sonuclar);

    /// <summary>Formun verisi; Excel, PDF ve Word aynı veriden üretilir.</summary>
    private static async Task<FormVerisi> VeriAsync(SdsDbContext db, Sinav sinav, bool kimlikAcik)
    {
        var gizle = new KimlikGizleyici(!kimlikAcik);
        var analiz = await SinavAnalizServisi.HesaplaAsync(db, sinav);
        var ders = await db.Dersler.AsNoTracking().Include(d => d.Bolum).ThenInclude(b => b.Fakulte).Include(d => d.Egitmenler).ThenInclude(e => e.Kullanici).FirstAsync(d => d.Id == sinav.DersId);
        var sorular = await db.SinavSorulari.AsNoTracking().Where(q => q.SinavId == sinav.Id).OrderBy(q => q.SoruNo).ToListAsync();
        var harfler = (await KuralServisi.DersIcinAsync(db, ders)).Harfler;
        var sonuclar = await db.SinavSonuclari.AsNoTracking().Include(s => s.Ogrenci).Include(s => s.Eklemeler).Include(s => s.SoruCevaplari)
            .Where(s => s.SinavId == sinav.Id).OrderBy(s => s.Ogrenci.OgrenciNo).ToListAsync();

        // Puan aralıkları (harf tablosundan; FF aralığı 0-15 ve 16-49 olarak ikiye ayrılır)
        var yuvarlak = sonuclar.Where(s => s.SinavaGirdi).Select(s => Tam(s, sinav)).ToList();
        var araliklar = harfler.SelectMany(h => h.AltSinir == 0 && h.UstSinir > 15 ? new[] { (16, h.UstSinir), (0, 15) } : [(h.AltSinir, h.UstSinir)])
            .Select(x => ($"{x.Item1} - {x.Item2}", yuvarlak.Count(y => y >= x.Item1 && y <= x.Item2))).ToList();
        return new(gizle, analiz, ders, sorular, araliklar, sonuclar);
    }

    /// <summary>Sınav notunun 100 üzerinden karşılığı</summary>
    private static decimal Yuzluk(SinavSonucu s, Sinav sinav) => Math.Round(s.DuzeltilmisPuan(sinav.MaksimumPuan) * 100 / sinav.MaksimumPuan, 2);

    private static int Tam(SinavSonucu s, Sinav sinav) => (int)Math.Round(Yuzluk(s, sinav), MidpointRounding.AwayFromZero);

    /// <summary>En yüksek, medyana en yakın ve en düşük tam puanı alan öğrenciler (formun "İyi/Orta/Kötü" sayfası).</summary>
    private static List<(string Baslik, List<SinavSonucu> Kagitlar)> OrnekGruplari(List<SinavSonucu> girenler, Sinav sinav, SinavAnaliziYaniti analiz)
    {
        if (girenler.Count == 0) return [];
        var puanlar = girenler.Select(s => Tam(s, sinav)).Distinct().ToList();
        var medyan = analiz.Ozet.Medyan ?? 0;
        var orta = puanlar.OrderBy(p => Math.Abs(p - medyan)).ThenByDescending(p => p).First();
        return new[]
        {
            ($"DERSTE EN YÜKSEK PUAN ALAN ÖĞRENCİLER ({puanlar.Max()} Puan)", puanlar.Max()),
            ($"DERSTE ORTA DÜZEY (MEDYANA EN YAKIN) PUAN ALAN ÖĞRENCİLER ({orta} Puan)", orta),
            ($"DERSTE EN DÜŞÜK PUAN ALAN ÖĞRENCİLER ({puanlar.Min()} Puan)", puanlar.Min()),
        }.Select(g => (g.Item1, girenler.Where(s => Tam(s, sinav) == g.Item2).OrderBy(s => s.Ogrenci.OgrenciNo).ToList())).ToList();
    }

    /// <summary>
    /// Formun PDF ve Word hali: Excel'deki sayfaların içeriği (analiz, öğrenci listesi ve soru puanları, iyi/orta/kötü kâğıtlar,
    /// program çıktıları, kabul edilmiş öneriler) tek belgede, resmî rapor düzeninde.
    /// </summary>
    public static async Task<RaporBelgesi> BelgeAsync(SdsDbContext db, Sinav sinav, bool kimlikAcik = false)
    {
        var (gizle, analiz, ders, sorular, araliklar, sonuclar) = await VeriAsync(db, sinav, kimlikAcik);
        var girenler = sonuclar.Where(s => s.SinavaGirdi).ToList();
        var yuzlukler = girenler.Select(s => Yuzluk(s, sinav)).ToList();
        var haric = yuzlukler.Where(p => p > 15).ToList();
        var turAdi = SinavAnahtari.Ad(sinav);
        var esik = analiz.Esikler?.CiktiBasariEsigi ?? 50;

        // Sayfa genişliğine sığması için soru sütunları 20'şerli tablolara bölünür
        List<RaporOgesi> SoruPuanlari(List<SinavSonucu> liste) => sorular.Chunk(20).Select(grup => (RaporOgesi)new RaporTablosu(
            ["S.N", "ÖĞRENCİ NO", "AD SOYAD", "PUAN", .. grup.Select(q => $"S{q.SoruNo}")],
            liste.Select((s, i) => (string[])
            [
                (i + 1).ToString(), gizle.No(s.Ogrenci.OgrenciNo), gizle.Ad(s.Ogrenci.OgrenciNo, s.Ogrenci.AdSoyad), s.SinavaGirdi ? Sayi(Yuzluk(s, sinav)) : "Girmedi",
                .. grup.Select(q => s.SinavaGirdi ? Sayi(s.SoruCevaplari.FirstOrDefault(c => c.SoruNo == q.SoruNo)?.Puan ?? 0) : "-"),
            ]).ToList(), [1.2f, 2.6f, 5, 2, .. grup.Select(_ => 1f)], "Öğrenci yok.")).ToList();

        var bolumler = new List<RaporBolumu>
        {
            new("Ders ve Sınav Bilgileri", [new RaporBilgileri([
                ("Doküman No", AnalizDokumanNo), ("Sınıfı", ders.Sinif.ToString()), ("Sınav Tarihi", sinav.Tarih?.ToString("dd.MM.yyyy") ?? "-"),
                ("Grup Sayısı", sinav.KitapcikSayisi.ToString()),
                ("Soru Sayısı", sinav.Format == SinavFormati.Karma ? $"{sinav.SoruSayisi} ({sinav.TestSoruSayisi} test + {sinav.KlasikSoruSayisi} klasik)" : sinav.SoruSayisi.ToString()),
                ("Dersi Alan Öğrenci", sonuclar.Count.ToString()), ("Sınava Giren", girenler.Count.ToString()), ("Sınava Girmeyen", (sonuclar.Count - girenler.Count).ToString()),
                ("Ortalama (0-15 Dahil)", Sayi(analiz.Ozet.Ortalama)), ("Ortalama (0-15 Hariç)", Sayi(haric.Count > 0 ? Math.Round(haric.Average(), 2) : null)),
                ("Standart Sapma", Sayi(analiz.Ozet.StandartSapma)), ("Medyan", Sayi(analiz.Ozet.Medyan)),
                ("En Düşük / En Yüksek", $"{Sayi(analiz.Ozet.EnDusuk)} / {Sayi(analiz.Ozet.EnYuksek)}"),
                ("Geçme Sınırı", $"{analiz.GecmeSiniri} puan"), ("Başarı Oranı", analiz.BasariOrani is { } bo ? $"%{Sayi(bo)}" : "-"),
            ])]),
            new("Puan Aralıklarına Göre Dağılım", [new RaporTablosu(["ARALIK", .. araliklar.Select(x => x.Etiket)],
                [["Öğrenci Sayısı", .. araliklar.Select(x => x.Sayi.ToString())],
                 ["Yüzde", .. araliklar.Select(x => $"%{SinavAnalizServisi.Yuzde(x.Sayi, girenler.Count).ToString("0.#", Tr)}")]], [2, .. araliklar.Select(_ => 1f)])]),
            new("Öğrenme Çıktıları", [RaporIcerikleri.CiktiTablosu(analiz.Ciktilar, esik)]),
        };
        if (analiz.Ciktilar.Count > 0)
            bolumler.Add(new("Soruların Ders Öğrenim Çıktıları ile İlişkilendirilmesi", sorular.Chunk(25).Select(grup => (RaporOgesi)new RaporTablosu(
                ["SORU NO", .. grup.Select(q => q.SoruNo.ToString())],
                analiz.Ciktilar.Select(c => (string[])[$"ÖÇ{c.SiraNo}", .. grup.Select(q => c.Sorular.Contains(q.SoruNo) ? "X" : "")]).ToList(), [2, .. grup.Select(_ => 1f)])).ToList()));
        if (analiz.ProgramCiktilari is { Count: > 0 } pc) bolumler.Add(new("Program Çıktıları", [RaporIcerikleri.ProgramCiktisiTablosu(pc)]));
        bolumler.Add(new("Öğrenci Listesi ve Soru Puanları", [
            .. SoruPuanlari([.. girenler, .. sonuclar.Where(s => !s.SinavaGirdi)]), new RaporParagrafi("PUAN: sınav notunun 100 üzerinden karşılığı.", true)]));
        bolumler.Add(new("İyi / Orta / Kötü Sınav Kâğıtları", [
            .. OrnekGruplari(girenler, sinav, analiz).SelectMany(g => new RaporOgesi[] { new RaporParagrafi(g.Baslik) }.Concat(SoruPuanlari(g.Kagitlar))),
            new RaporParagrafi("Bu öğrencilerin sınav kâğıtları ders dosyasında iyi / orta / kötü örnek olarak arşivlenmelidir.", true)]));
        var oneriler = await db.IyilestirmeOnerileri.AsNoTracking()
            .Where(o => o.SinavId == sinav.Id && (o.Durum == OneriDurumu.Kabul || o.Durum == OneriDurumu.Duzenlendi)).OrderBy(o => o.Sira).ToListAsync();
        if (oneriler.Count > 0) bolumler.Add(new("İyileştirme Önerileri", [RaporIcerikleri.OneriTablosu(oneriler, false)]));
        bolumler.Add(new("Sınavın Değerlendirmesi", [new RaporParagrafi(string.IsNullOrWhiteSpace(sinav.DegerlendirmeMetni) ? OtomatikDegerlendirme(analiz) : sinav.DegerlendirmeMetni)]));

        return new RaporBelgesi("Sınav Başarısı Analiz ve Değerlendirme Formu", RaporUstBilgisi.Olustur(ders, turAdi), bolumler,
            $"{ders.Kod}_{Ascii(SinavAnahtari.DosyaAdi(turAdi))}_Sinav_Basarisi_Analiz_Formu", Yatay: true,
            AltNot: gizle.Aciklama ?? "Kimlikli belgedir; kişisel veri içerir.", Imzalar: [RaporImzalari.Sorumlu(ders)]);
    }

    /// <summary>
    /// Öğretim üyesi metin girmediyse forma yazılan, sayılara dayalı değerlendirme taslağı.
    /// (Final tesliminde bu metin AI ile zenginleştirilecek.)
    /// </summary>
    public static string OtomatikDegerlendirme(SinavAnaliziYaniti a)
    {
        var o = a.Ozet;
        if (o.Giren == 0) return "Sınava giren öğrenci bulunmamaktadır.";
        var acikUclu = a.Genel.Format is nameof(SinavFormati.AcikUclu) or nameof(SinavFormati.Karma);
        var sb = new System.Text.StringBuilder();
        sb.Append($"Sınava kayıtlı {o.Toplam} öğrenciden {o.Giren} öğrenci katılmış, {o.Toplam - o.Giren} öğrenci sınava girmemiştir. ");
        sb.Append($"Sınav ortalaması {Sayi(o.Ortalama)}, medyan {Sayi(o.Medyan)}, standart sapma {Sayi(o.StandartSapma)} olarak hesaplanmıştır; ");
        sb.Append($"{a.GecmeSiniri} ve üzeri puan alan öğrenci oranı %{Sayi(a.BasariOrani)} olarak gerçekleşmiştir.\n\n");

        // İptal edilen sorular herkese tam puan verdiği için zorluk sıralamasına alınmaz
        var gecerli = a.Sorular.Where(q => !q.Iptal).ToList();
        // Az sorulu sınavda aynı soru iki listede birden anılmaz
        var adet = Math.Clamp(gecerli.Count / 2, 1, 3);
        var zor = gecerli.OrderBy(q => q.BasariOrani).Take(adet).ToList();
        var kolay = gecerli.OrderByDescending(q => q.BasariOrani).Take(adet).ToList();
        sb.Append($"Sınav sorularında en düşük oranda {(acikUclu ? "puan alınan" : "cevaplanan")} sorular: {string.Join(", ", zor.Select(q => $"S{q.SoruNo} (%{Sayi(q.BasariOrani)})"))}. ");
        sb.Append($"En yüksek oranda {(acikUclu ? "puan alınan" : "cevaplanan")} sorular: {string.Join(", ", kolay.Select(q => $"S{q.SoruNo} (%{Sayi(q.BasariOrani)})"))}.");
        var iptaller = a.Sorular.Where(q => q.Iptal).Select(q => $"S{q.SoruNo}").ToList();
        if (iptaller.Count > 0)
            sb.Append($" {string.Join(", ", iptaller)} {(iptaller.Count == 1 ? "sorusu" : "soruları")} iptal edilmiş, tüm öğrencilere tam puan verilmiştir.");

        // Doğru oranı çok düşükken tek bir yanlış şıkta toplanma: anahtar / soru ifadesi kontrol edilmeli
        foreach (var q in gecerli.Where(q => q.BasariOrani < 20 && q.SikOranlari.Count > 0))
        {
            var celdirici = q.SikOranlari.Where(s => s.Key.Length == 1 && q.DogruCevap?.Contains(s.Key) != true).OrderByDescending(s => s.Value).First();
            if (celdirici.Value >= 50)
                sb.Append($"\nS{q.SoruNo} sorusunda öğrencilerin büyük bölümü (%{Sayi(celdirici.Value)}) {celdirici.Key} şıkkını işaretlemiştir (cevap anahtarı: {q.DogruCevap}); sorunun ifadesi ve cevap anahtarı gözden geçirilmelidir.");
        }

        // Yalnızca yeterli veriyle ölçülen çıktılar yorumlanır; eşik kural sürümünden gelir
        var ciktilar = a.Ciktilar.Where(c => c.Durum is CiktiHesabi.Basarili or CiktiHesabi.HedefAltinda).ToList();
        if (ciktilar.Count > 0)
        {
            var yuksek = ciktilar.MaxBy(c => c.BasariOrani)!;
            var dusuk = ciktilar.MinBy(c => c.BasariOrani)!;
            sb.Append($"\n\nÖğrenme çıktıları arasında en yüksek başarı ÖÇ{yuksek.SiraNo} (%{Sayi(yuksek.BasariOrani)}), en düşük başarı ÖÇ{dusuk.SiraNo} (%{Sayi(dusuk.BasariOrani)}) olarak gerçekleşmiştir.");
            var yetersiz = ciktilar.Where(c => c.Durum == CiktiHesabi.HedefAltinda).Select(c => $"ÖÇ{c.SiraNo}").ToList();
            if (yetersiz.Count > 0) sb.Append($" {string.Join(", ", yetersiz)} %{a.Esikler?.CiktiBasariEsigi ?? 50} başarı eşiğinin altında kalmıştır; ilgili konuların sonraki dönemde pekiştirilmesi önerilir.");
        }
        var olculmeyen = a.Ciktilar.Where(c => c.Durum is CiktiHesabi.Olculmedi or CiktiHesabi.YetersizVeri).Select(c => $"ÖÇ{c.SiraNo}").ToList();
        if (olculmeyen.Count > 0) sb.Append($"\n{string.Join(", ", olculmeyen)} bu sınavda ölçülmemiş veya yeterli veriyle ölçülememiştir.");
        if (ProgramCiktisiHesabi.Ozet(a.ProgramCiktilari ?? []) is { } pc) sb.Append($"\n\n{pc}");
        return sb.ToString();
    }

    internal static void UstBilgi(IXLWorksheet ws, string bolum, string dersBasligi, string sayfaNo, int sonSutun, string formAdi = "SINAV BAŞARISI ANALİZ VE DEĞERLENDİRME FORMU",
        string dokumanNo = "", string revizyonTarihi = "", string revizyonNo = "")
    {
        using (var logo = Assembly.GetExecutingAssembly().GetManifestResourceStream("selcuk-logo.png"))
            if (logo is not null) ws.AddPicture(logo).MoveTo(ws.Cell(1, 1), 4, 2).WithSize(78, 78);

        var orta = Math.Max(3, sonSutun - 3);
        string[] satirlar = ["T.C.", "SELÇUK ÜNİVERSİTESİ", $"{bolum.ToUpper(Tr)} BÖLÜMÜ", dersBasligi, formAdi];
        for (var i = 0; i < satirlar.Length; i++)
        {
            var rg = ws.Range(1 + i, 2, 1 + i, orta).Merge();
            rg.Value = satirlar[i];
            rg.Style.Font.SetBold().Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
        }
        ws.Range(5, 2, 5, orta).Style.Font.SetFontColor(Lacivert).Font.SetFontSize(11);

        // Doküman künyesi (bölümün kalite dokümanı numaraları)
        string[] kunye = ["Doküman No", "Revizyon Tarihi", "Revizyon No", "Sayfa No"];
        string[] degerler = [dokumanNo, revizyonTarihi, revizyonNo, sayfaNo];
        for (var i = 0; i < kunye.Length; i++)
        {
            ws.Cell(1 + i, orta + 1).Value = kunye[i];
            ws.Cell(1 + i, orta + 1).Style.Font.SetFontSize(8);
            var deger = ws.Range(1 + i, orta + 2, 1 + i, sonSutun).Merge();
            deger.Value = degerler[i];
            deger.Style.Font.SetFontSize(8);
        }
        Cerceve(ws.Range(1, orta + 1, 4, sonSutun));
        for (var i = 1; i <= 5; i++) ws.Row(i).Height = 16;
    }

    internal static void Bolum(IXLWorksheet ws, int satir, int bas, int son, string ad)
    {
        var rg = ws.Range(satir, bas, satir, son).Merge();
        rg.Value = ad;
        rg.Style.Font.SetBold().Font.SetFontColor(XLColor.White).Fill.SetBackgroundColor(Lacivert).Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
    }

    internal static void Satir(IXLWorksheet ws, int satir, int etiketSutun, string etiket, int degerBas, int degerSon, string deger)
    {
        ws.Cell(satir, etiketSutun).Value = $"{etiket}:";
        ws.Cell(satir, etiketSutun).Style.Font.SetBold();
        var rg = ws.Range(satir, degerBas, satir, degerSon).Merge();
        rg.Value = deger;
        rg.Style.Alignment.SetShrinkToFit();
        Cerceve(ws.Range(satir, etiketSutun, satir, degerSon));
    }

    /// <summary>
    /// "Program Çıktıları" sayfası: her program çıktısının başarısı, katkı veren öğrenme çıktıları (düzey ve başarıyla)
    /// ve hedefe (%50) ulaşılıp ulaşılmadığı. Resmî form ve dönem raporu ortak kullanır.
    /// </summary>
    internal static void ProgramCiktisiSayfasi(XLWorkbook wb, IReadOnlyList<ProgramCiktisiAnalizi> pcler, Action<IXLWorksheet> ustBilgi, string aciklama)
    {
        var ws = wb.AddWorksheet("Program Çıktıları");
        ustBilgi(ws);
        Basliklar(ws, 8, 1, ["NO", "PROGRAM ÇIKTISI", "KATKI VEREN ÖĞRENME ÇIKTILARI (DÜZEY, BAŞARI)", "BAŞARI", "DURUM"]);
        var r = 9;
        foreach (var p in pcler)
        {
            ws.Cell(r, 1).Value = $"PÇ{p.SiraNo}";
            ws.Cell(r, 2).Value = p.Aciklama;
            ws.Cell(r, 3).Value = string.Join("\n", p.Katkilar.Select(k => $"ÖÇ{k.OgrenmeCiktisiNo} (katkı {k.Duzey}, {(k.Basari is { } b ? $"%{Sayi(b)}" : "ölçülmedi")})"));
            ws.Cell(r, 4).Value = p.BasariOrani is { } bo ? $"%{Sayi(bo)}" : "-";
            ws.Cell(r, 5).Value = p.BasariOrani is null ? "Ölçülmedi" : p.HedefAltinda ? "Hedefin altında" : "Hedefe ulaşıldı";
            if (p.HedefAltinda) ws.Range(r, 4, r, 5).Style.Fill.SetBackgroundColor(XLColor.FromHtml("#FDE2E2"));
            ws.Range(r, 2, r, 3).Style.Alignment.SetWrapText();
            ws.Row(r).Height = Math.Max(16, 14 * Math.Max(Math.Ceiling(p.Aciklama.Length / 60.0), p.Katkilar.Count));
            r++;
        }
        Cerceve(ws.Range(8, 1, r - 1, 5));
        ws.Range(9, 1, r - 1, 5).Style.Alignment.SetVertical(XLAlignmentVerticalValues.Center);
        ws.Range(9, 4, r - 1, 5).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
        ws.Range(8, 1, 8, 5).Style.Alignment.SetWrapText();
        ws.Row(8).Height = 28;
        ws.Cell(r + 1, 1).Value = $"{aciklama} %{Sayi(pcler.FirstOrDefault()?.Esik ?? ProgramCiktisiHesabi.VarsayilanHedef)} altındaki çıktılar işaretlenmiştir.";
        ws.Cell(r + 1, 1).Style.Font.SetItalic().Font.SetFontSize(9);
        ws.Column(1).Width = 7; ws.Column(2).Width = 52; ws.Column(3).Width = 36; ws.Column(4).Width = 11; ws.Column(5).Width = 16;
        Sayfa(ws, XLPageOrientation.Landscape);
    }

    /// <summary>
    /// "Madde Analizi" sayfası: her sorunun güçlük ve ayırt edicilik indeksi ile yorumu; açık uçlu sorularda puan dağılımı;
    /// sınavın güvenirliği (Cronbach alfa). Öğrenci sayısı yetersizse ayırt edicilik ve güvenirlik hesaplanmaz.
    /// </summary>
    internal static void MaddeAnaliziSayfasi(XLWorkbook wb, SinavAnaliziYaniti analiz, Action<IXLWorksheet> ustBilgi)
    {
        var ws = wb.AddWorksheet("Madde Analizi");
        ustBilgi(ws);
        var m = analiz.MaddeAnalizi;
        var acikVar = analiz.Sorular.Any(q => q.PuanDagilimi is not null);
        string[] basliklar = acikVar
            ? ["SORU", "PUAN", "GÜÇLÜK (p)", "YORUM", "AYIRT EDİCİLİK (D)", "YORUM", "PUAN DAĞILIMI (0 / %1–25 / %26–50 / %51–75 / %76–99 / tam)"]
            : ["SORU", "PUAN", "GÜÇLÜK (p)", "YORUM", "AYIRT EDİCİLİK (D)", "YORUM"];
        Basliklar(ws, 8, 1, basliklar);
        var r = 9;
        foreach (var q in analiz.Sorular)
        {
            ws.Cell(r, 1).Value = q.Klasik ? $"S{q.SoruNo} (klasik)" : $"S{q.SoruNo}";
            ws.Cell(r, 2).Value = q.Puan;
            if (q.Iptal) { ws.Cell(r, 3).Value = "İptal"; r++; continue; }
            if (q.Guclik is { } p) { ws.Cell(r, 3).Value = p; ws.Cell(r, 4).Value = MaddeAnalizi.GuclikYorumu(p); }
            if (q.AyirtEdicilik is { } d)
            {
                ws.Cell(r, 5).Value = d;
                ws.Cell(r, 6).Value = MaddeAnalizi.AyirtEdicilikYorumu(d);
                if (d < 0.20m) ws.Range(r, 5, r, 6).Style.Fill.SetBackgroundColor(XLColor.FromHtml(d < 0 ? "#FDE2E2" : "#FEF3C7"));
            }
            else ws.Cell(r, 5).Value = "-";
            if (acikVar && q.PuanDagilimi is { } dag) ws.Cell(r, 7).Value = string.Join(" / ", dag.Select(x => x.Sayi));
            ws.Range(r, 1, r, basliklar.Length).Style.Alignment.SetWrapText();
            r++;
        }
        Cerceve(ws.Range(8, 1, r - 1, basliklar.Length));
        ws.Range(9, 2, r - 1, 3).Style.NumberFormat.Format = "0.00";
        ws.Range(9, 5, r - 1, 5).Style.NumberFormat.Format = "0.00";
        ws.Range(8, 1, 8, basliklar.Length).Style.Alignment.SetWrapText();
        ws.Row(8).Height = 30;
        var not = m is null ? "" : m.Yeterli
            ? $"Ayırt edicilik, toplam puana göre üst ve alt %27'lik gruplarla (her biri {m.GrupBuyuklugu} öğrenci) hesaplanmıştır. " +
              $"Ortalama güçlük {Sayi(m.OrtalamaGuclik ?? 0)}, ortalama ayırt edicilik {Sayi(m.OrtalamaAyirtEdicilik ?? 0)}" +
              (m.Guvenirlik is { } a ? $", güvenirlik (Cronbach alfa) {Sayi(a)} ({m.GuvenirlikYorumu})." : ".")
            : $"Sınava {m.OgrenciSayisi} öğrenci girdiği için ayırt edicilik ve güvenirlik hesaplanmamıştır (en az {m.MinimumOgrenci} öğrenci gerekir).";
        ws.Cell(r + 1, 1).Value = "Güçlük: 0,30 altı zor, 0,30–0,70 orta, 0,70 üstü kolay. Ayırt edicilik: 0,40 ve üstü çok iyi, 0,30–0,39 iyi, " +
                                  "0,20–0,29 düzeltilmeli, 0,20 altı zayıf; negatif değer cevap anahtarı veya soru ifadesinin incelenmesini gerektirir.";
        ws.Cell(r + 2, 1).Value = not;
        ws.Range(r + 1, 1, r + 2, 1).Style.Font.SetItalic().Font.SetFontSize(9);
        ws.Column(1).Width = 12; ws.Column(2).Width = 8; ws.Column(3).Width = 11; ws.Column(4).Width = 10; ws.Column(5).Width = 14; ws.Column(6).Width = 46;
        if (acikVar) ws.Column(7).Width = 30;
        Sayfa(ws, XLPageOrientation.Landscape);
    }

    internal static void Basliklar(IXLWorksheet ws, int satir, int bas, IReadOnlyList<string> basliklar)
    {
        for (var i = 0; i < basliklar.Count; i++) ws.Cell(satir, bas + i).Value = basliklar[i];
        ws.Range(satir, bas, satir, bas + basliklar.Count - 1).Style.Font.SetBold().Fill.SetBackgroundColor(BaslikZemin)
            .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
    }

    internal static void Cerceve(IXLRange rg) =>
        rg.Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin).Border.SetInsideBorder(XLBorderStyleValues.Thin);

    internal static void Sayfa(IXLWorksheet ws, XLPageOrientation yon)
    {
        ws.PageSetup.PaperSize = XLPaperSize.A4Paper;
        ws.PageSetup.PageOrientation = yon;
        ws.PageSetup.FitToPages(1, 0);
        ws.PageSetup.Margins.SetLeft(0.4).SetRight(0.4).SetTop(0.5).SetBottom(0.5);
    }

    internal static string Sayi(decimal? d) => d is null ? "-" : d.Value.ToString("0.##", Tr);

    internal static string Ascii(string s) => s.Replace('ü', 'u').Replace('Ü', 'U').Replace('ı', 'i').Replace('İ', 'I');
}
