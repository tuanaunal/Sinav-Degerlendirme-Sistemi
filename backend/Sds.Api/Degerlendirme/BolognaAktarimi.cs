using System.Globalization;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Degerlendirme;

/// <summary>Bir öğrenme çıktısı ve program çıktısı katkıları (PÇ sıra no → düzey 1-5).</summary>
public record BolognaCiktiVerisi(int Sira, string Aciklama, Dictionary<int, int> Katkilar);

/// <summary>Bir dersin Bologna bilgileri (karşılaştırma ve aktarım için biçimden bağımsız).</summary>
/// <param name="OgretimElemani">Bologna'daki koordinatör/öğretim elemanı adı (unvanıyla); ekip önerisi için</param>
public record BolognaDersVerisi(string Kod, string Ad, int? Yariyil, decimal? Kredi, decimal? Akts, int? Teorik, int? Uygulama, bool Secmeli,
    List<BolognaCiktiVerisi> Ciktilar, string? OgretimElemani = null);

/// <summary>
/// Toplu aktarım önizlemesinde bir ders. Durum: Yeni (bu dönemde yok), Degisen, Ayni, BaskaDonem (yarıyılı seçilen döneme ait
/// değil), Hatali, Cakisma (aynı kod başka bölümde açılmış). Degisiklikler: bu dönemdeki kayda göre; ders bu dönem yeniyse
/// OncekiDonem'deki kayda göre (bilgi amaçlı).
/// </summary>
/// <param name="EkipDurumu">
/// Bologna'daki öğretim elemanına göre ekip önerisi: Atanacak (sistemde bulundu, dersin ekibi yok: sorumlu olarak atanabilir),
/// Ayni (zaten sorumlusu), Farkli (dersin başka bir sorumlusu var; değiştirilmez), Bulunamadi, Belirsiz; Bologna'da ad yoksa null.
/// </param>
public record AktarimSatiri(string Kod, string Ad, int? Yariyil, string Durum, int? DersId, List<string> Degisiklikler, string? OncekiDonem,
    List<string> Hatalar, int CiktiSayisi, string? OgretimElemani = null, string? EkipDurumu = null, int? OnerilenEgitmenId = null,
    string? OnerilenEgitmen = null, string? MevcutSorumlu = null);

public record AktarimOnizleme(string AkademikYil, string Donem, string OgretimTuru, List<AktarimSatiri> Dersler, List<string> Uyarilar);

public record AktarimSonucu(int Acilan, int Guncellenen, int Atlanan, List<string> Uyarilar, int EkipAtanan = 0);

/// <summary>
/// Bologna bilgilerinin karşılaştırılması. Yönerge (madde 23): "Bologna güncellemesinde eski ve yeni bilgiler karşılaştırılır,
/// değişiklikler onayla uygulanır." Öğrenme çıktıları sıra numarasıyla eşlenir.
/// </summary>
public static class BolognaKarsilastirici
{
    private static readonly CultureInfo Tr = new("tr-TR");
    private static string S(decimal? d) => d is null ? "—" : d.Value.ToString("0.#", Tr);
    private static string S(int? d) => d is null ? "—" : d.Value.ToString(Tr);

    public static async Task<BolognaDersVerisi> DersVerisiAsync(SdsDbContext db, int dersId)
    {
        var d = await db.Dersler.IgnoreQueryFilters().AsNoTracking().FirstAsync(x => x.Id == dersId);
        var pc = await db.ProgramCiktilari.AsNoTracking().Where(p => p.BolumId == d.BolumId).ToDictionaryAsync(p => p.Id, p => p.SiraNo);
        var ciktilar = await db.OgrenmeCiktilari.AsNoTracking().Include(c => c.Katkilar).Where(c => c.DersId == dersId).OrderBy(c => c.SiraNo).ToListAsync();
        return new BolognaDersVerisi(d.Kod, d.Ad, d.Yariyil, d.Kredi, d.Akts, d.TeorikSaat, d.UygulamaSaat, d.Secmeli,
            ciktilar.Select(c => new BolognaCiktiVerisi(c.SiraNo, c.Aciklama,
                c.Katkilar.Where(k => pc.ContainsKey(k.ProgramCiktisiId) && k.Duzey > 0).ToDictionary(k => pc[k.ProgramCiktisiId], k => k.Duzey))).ToList());
    }

    /// <summary>Eski → yeni farkları okunur cümleler olarak (ör. "AKTS: 5 → 6", "ÖÇ2 açıklaması değişti").</summary>
    public static List<string> Karsilastir(BolognaDersVerisi eski, BolognaDersVerisi yeni)
    {
        var f = new List<string>();
        void Alan(string ad, string e, string y) { if (e != y) f.Add($"{ad}: {e} → {y}"); }
        Alan("Ders adı", eski.Ad, yeni.Ad);
        Alan("Yarıyıl", S(eski.Yariyil), S(yeni.Yariyil));
        Alan("Kredi", S(eski.Kredi), S(yeni.Kredi));
        Alan("AKTS", S(eski.Akts), S(yeni.Akts));
        Alan("Teorik saat", S(eski.Teorik), S(yeni.Teorik));
        Alan("Uygulama saati", S(eski.Uygulama), S(yeni.Uygulama));
        Alan("Türü", eski.Secmeli ? "Seçmeli" : "Zorunlu", yeni.Secmeli ? "Seçmeli" : "Zorunlu");
        foreach (var sira in eski.Ciktilar.Select(c => c.Sira).Union(yeni.Ciktilar.Select(c => c.Sira)).Order())
        {
            var e = eski.Ciktilar.FirstOrDefault(c => c.Sira == sira);
            var y = yeni.Ciktilar.FirstOrDefault(c => c.Sira == sira);
            if (e is null) { f.Add($"ÖÇ{sira} eklendi: \"{y!.Aciklama}\""); continue; }
            if (y is null) { f.Add($"ÖÇ{sira} kaldırıldı: \"{e.Aciklama}\""); continue; }
            if (!string.Equals(e.Aciklama.Trim(), y.Aciklama.Trim(), StringComparison.Ordinal))
                f.Add($"ÖÇ{sira} açıklaması değişti: \"{e.Aciklama}\" → \"{y.Aciklama}\"");
            foreach (var pc in e.Katkilar.Keys.Union(y.Katkilar.Keys).Order())
            {
                var ed = e.Katkilar.GetValueOrDefault(pc);
                var yd = y.Katkilar.GetValueOrDefault(pc);
                if (ed != yd) f.Add($"ÖÇ{sira}–PÇ{pc} katkısı: {(ed == 0 ? "yok" : ed.ToString(Tr))} → {(yd == 0 ? "yok" : yd.ToString(Tr))}");
            }
        }
        return f;
    }
}

/// <summary>
/// "Bologna'dan Dersleri Getir" (yönerge, bölüm başkanlığı): bölümün Bologna ders listesi (kod, ad, yarıyıl, kredi/AKTS, saatler,
/// öğrenme çıktıları ve PÇ katkıları) şablon dosyasıyla toplu aktarılır. Önce önizlenir: her ders seçilen dönemdeki kayıtla
/// (yoksa önceki dönemdeki kayıtla) karşılaştırılır; bölüm başkanı seçtiklerini onaylayınca dersler açılır veya güncellenir.
/// Geçmiş ve arşivdeki dönemlerin kayıtları değişmez; sınav sorusuyla ilişkili öğrenme çıktısı silinmez.
/// </summary>
public static class BolognaAktarimServisi
{
    public const string DersSayfasi = "Dersler";
    public const string CiktiSayfasi = "Öğrenme Çıktıları";
    public const string ProgramSayfasi = "Program Çıktıları";
    private static readonly string[] DersBasliklari = ["Ders Kodu", "Ders Adı", "Yarıyıl", "Teorik", "Uygulama", "Kredi", "AKTS", "Tür (Zorunlu/Seçmeli)", "Öğretim Elemanı"];

    /// <summary>Yarıyıla göre dönem: tek yarıyıllar güz, çiftler bahar.</summary>
    public static Donem YariyilDonemi(int yariyil) => yariyil % 2 == 1 ? Donem.Guz : Donem.Bahar;

    /// <summary>Bölümün her ders kodunun en son dönemdeki bilgileriyle doldurulmuş şablon (güncelleme için indirilip düzenlenir).</summary>
    public static async Task<byte[]> SablonAsync(SdsDbContext db, Bolum bolum)
    {
        var pcler = await db.ProgramCiktilari.AsNoTracking().Where(p => p.BolumId == bolum.Id).OrderBy(p => p.SiraNo).ToListAsync();
        var tum = await db.Dersler.AsNoTracking().Where(d => d.BolumId == bolum.Id).Select(d => new { d.Id, d.Kod, d.AkademikYil, d.Donem, d.OgretimTuru }).ToListAsync();
        var sonlar = tum.GroupBy(d => d.Kod).Select(g => g.OrderByDescending(x => KuralServisi.DonemAnahtari(x.AkademikYil, x.Donem))
            .ThenBy(x => x.OgretimTuru).First()).ToList();
        var veriler = new List<BolognaDersVerisi>();
        foreach (var s in sonlar)
        {
            var v = await BolognaKarsilastirici.DersVerisiAsync(db, s.Id);
            // Son dönemdeki sorumlu öğretim elemanı şablonda hazır gelir
            var sorumlu = await db.DersEgitmenleri.AsNoTracking().Where(e => e.DersId == s.Id && e.Gorev == EgitmenGorevi.Sorumlu)
                .Select(e => (e.Kullanici.Unvan + " " + e.Kullanici.Ad + " " + e.Kullanici.Soyad).Trim()).FirstOrDefaultAsync();
            v = v with { OgretimElemani = sorumlu };
            // Yarıyılı girilmemiş ders: sınıfı ve döneminden hesaplanır (ör. 2. sınıf güz → 3. yarıyıl)
            if (v.Yariyil is null)
            {
                var d = await db.Dersler.AsNoTracking().Where(x => x.Id == s.Id).Select(x => new { x.Sinif, x.Donem }).FirstAsync();
                if (d.Sinif > 0) v = v with { Yariyil = (d.Sinif - 1) * 2 + (d.Donem == Donem.Guz ? 1 : 2) };
            }
            veriler.Add(v);
        }
        veriler = veriler.OrderBy(v => v.Yariyil ?? 99).ThenBy(v => v.Kod).ToList();

        using var kitap = new XLWorkbook();
        var ds = kitap.AddWorksheet(DersSayfasi);
        for (var i = 0; i < DersBasliklari.Length; i++) ds.Cell(1, i + 1).Value = DersBasliklari[i];
        var r = 2;
        foreach (var v in veriler)
        {
            ds.Cell(r, 1).Value = v.Kod; ds.Cell(r, 2).Value = v.Ad;
            if (v.Yariyil is { } y) ds.Cell(r, 3).Value = y;
            if (v.Teorik is { } t) ds.Cell(r, 4).Value = t;
            if (v.Uygulama is { } u) ds.Cell(r, 5).Value = u;
            if (v.Kredi is { } k) ds.Cell(r, 6).Value = k;
            if (v.Akts is { } a) ds.Cell(r, 7).Value = a;
            ds.Cell(r, 8).Value = v.Secmeli ? "Seçmeli" : "Zorunlu";
            if (v.OgretimElemani is { } oe) ds.Cell(r, 9).Value = oe;
            r++;
        }
        ds.Row(1).Style.Font.Bold = true;
        ds.Row(1).Style.Fill.BackgroundColor = XLColor.FromHtml("#D9E2F3");
        ds.Column(1).Width = 12; ds.Column(2).Width = 45; ds.Columns(3, 7).Width = 10; ds.Column(8).Width = 20; ds.Column(9).Width = 35;

        var cs = kitap.AddWorksheet(CiktiSayfasi);
        cs.Cell(1, 1).Value = "Ders Kodu"; cs.Cell(1, 2).Value = "ÖÇ No"; cs.Cell(1, 3).Value = "Öğrenme Çıktısı";
        for (var j = 0; j < pcler.Count; j++) cs.Cell(1, 4 + j).Value = $"PÇ{pcler[j].SiraNo}";
        r = 2;
        foreach (var v in veriler)
            foreach (var c in v.Ciktilar)
            {
                cs.Cell(r, 1).Value = v.Kod; cs.Cell(r, 2).Value = c.Sira; cs.Cell(r, 3).Value = c.Aciklama;
                for (var j = 0; j < pcler.Count; j++)
                    if (c.Katkilar.TryGetValue(pcler[j].SiraNo, out var dz)) cs.Cell(r, 4 + j).Value = dz;
                r++;
            }
        cs.Row(1).Style.Font.Bold = true;
        cs.Row(1).Style.Fill.BackgroundColor = XLColor.FromHtml("#D9E2F3");
        cs.Column(3).Width = 70;
        if (pcler.Count > 0) cs.Range(2, 4, Math.Max(r, 200), 3 + pcler.Count).CreateDataValidation().WholeNumber.Between(0, 5);

        var ps = kitap.AddWorksheet(ProgramSayfasi);
        ps.Cell(1, 1).Value = "PÇ No"; ps.Cell(1, 2).Value = $"{bolum.Ad} Program Çıktısı";
        ps.Row(1).Style.Font.Bold = true;
        for (var j = 0; j < pcler.Count; j++) { ps.Cell(j + 2, 1).Value = $"PÇ{pcler[j].SiraNo}"; ps.Cell(j + 2, 2).Value = pcler[j].Aciklama; }
        ps.Column(2).Width = 100;

        // Açıklamalar ayrı sayfada: veri sayfalarına yazılmaz, böylece okunurken ders veya çıktı sanılmaz
        var acs = kitap.AddWorksheet("Açıklama");
        string[] notlar =
        [
            "BOLOGNA DERS LİSTESİ — DOLDURMA KURALLARI",
            "Dersler sayfası: her satır bir ders. Ders Kodu, Ders Adı ve Yarıyıl zorunludur.",
            "Yarıyıl tekse güz, çiftse bahar dönemine aittir; aktarımda yalnızca seçilen döneme ait yarıyıllar işlenir. Sınıf = (yarıyıl + 1) / 2.",
            "Tür: Zorunlu veya Seçmeli. Kredi ulusal kredidir; AKTS ayrı sütundadır.",
            "Öğretim Elemanı (isteğe bağlı): dersin sorumlusu, unvanıyla veya unvansız (ör. Dr. Öğr. Üyesi Ayşe Demir). Sistemdeki hesapla eşleşirse ve dersin ekibi yoksa sorumlu olarak önerilir.",
            "Öğrenme Çıktıları sayfası: her satır bir çıktı. Aynı dersin çıktıları ÖÇ No 1'den başlayarak ardışık yazılır.",
            "PÇ sütunları katkı düzeyidir: boş/0 yok, 1 çok az, 2 az, 3 orta, 4 yüksek, 5 çok yüksek.",
            "Yükledikten sonra her ders mevcut kayıtla karşılaştırılır; yalnızca onayladığınız dersler açılır veya güncellenir.",
        ];
        for (var i = 0; i < notlar.Length; i++) acs.Cell(i + 1, 1).Value = notlar[i];
        acs.Cell(1, 1).Style.Font.Bold = true;
        acs.Column(1).Width = 120;

        using var ms = new MemoryStream();
        kitap.SaveAs(ms);
        return ms.ToArray();
    }

    /// <summary>Şablonu okur. Ders bazındaki hatalar sözlükte (kod → hatalar), dosya geneli hatalar ve uyarılar listede döner.</summary>
    public static (List<BolognaDersVerisi> Dersler, Dictionary<string, List<string>> Hatalar, List<string> Uyarilar) Oku(Stream akis, ICollection<int> pcSiralari)
    {
        using var kitap = new XLWorkbook(akis);
        if (!kitap.TryGetWorksheet(DersSayfasi, out var ds))
            throw new InvalidOperationException($"Dosyada \"{DersSayfasi}\" sayfası yok. Bologna aktarım ekranından indirdiğiniz şablonu kullanın.");
        var hatalar = new Dictionary<string, List<string>>();
        var uyarilar = new List<string>();
        void Hata(string kod, string m) { if (!hatalar.TryGetValue(kod, out var l)) hatalar[kod] = l = []; l.Add(m); }

        decimal? Sayi(IXLCell h, string kod, string ad, decimal min, decimal max, bool tam)
        {
            if (h.IsEmpty() || h.GetString().Trim().Length == 0) return null;
            var metin = h.GetString().Trim().Replace(',', '.');
            if ((h.TryGetValue<double>(out var d) || double.TryParse(metin, NumberStyles.Number, CultureInfo.InvariantCulture, out d))
                && (decimal)d >= min && (decimal)d <= max && (!tam || d == Math.Floor(d)))
                return (decimal)d;
            Hata(kod, $"{ad} geçersiz: \"{h.GetString()}\" ({min}–{max}{(tam ? ", tam sayı" : "")})");
            return null;
        }

        var dersler = new Dictionary<string, BolognaDersVerisi>();
        foreach (var satir in ds.RowsUsed().Skip(1))
        {
            var kod = satir.Cell(1).GetString().Trim().ToUpperInvariant();
            if (kod.Length == 0) continue;
            if (kod.Length is < 2 or > 20 || !kod.All(char.IsLetterOrDigit)) { uyarilar.Add($"{satir.RowNumber()}. satır: \"{kod}\" geçerli bir ders kodu değil; atlandı."); continue; }
            if (dersler.ContainsKey(kod)) { Hata(kod, "Ders dosyada birden fazla kez geçiyor."); continue; }
            var ad = satir.Cell(2).GetString().Trim();
            if (ad.Length is < 2 or > 150) Hata(kod, "Ders adı 2–150 karakter olmalı.");
            var yariyil = (int?)Sayi(satir.Cell(3), kod, "Yarıyıl", 1, 12, true);
            if (yariyil is null && !hatalar.ContainsKey(kod)) Hata(kod, "Yarıyıl yazılmalı (1–12).");
            var tur = satir.Cell(8).GetString().Trim();
            dersler[kod] = new BolognaDersVerisi(kod, ad, yariyil, Sayi(satir.Cell(6), kod, "Kredi", 0, 30, false), Sayi(satir.Cell(7), kod, "AKTS", 0, 60, false),
                (int?)Sayi(satir.Cell(4), kod, "Teorik saat", 0, 40, true), (int?)Sayi(satir.Cell(5), kod, "Uygulama saati", 0, 40, true),
                tur.StartsWith("Seç", StringComparison.OrdinalIgnoreCase) || tur.StartsWith("Sec", StringComparison.OrdinalIgnoreCase), [],
                satir.Cell(9).GetString().Trim() is { Length: > 0 } oe ? (oe.Length > 150 ? oe[..150] : oe) : null);
        }
        if (dersler.Count == 0) throw new InvalidOperationException($"\"{DersSayfasi}\" sayfasında ders bulunamadı.");

        if (kitap.TryGetWorksheet(CiktiSayfasi, out var cs))
        {
            var sutunlar = new Dictionary<int, int>();
            foreach (var h in cs.Row(1).CellsUsed())
            {
                var m = h.GetString().Trim().ToUpperInvariant().Replace("Ç", "C");
                if (m.StartsWith("PC") && int.TryParse(m[2..], out var no))
                {
                    if (pcSiralari.Contains(no)) sutunlar[h.Address.ColumnNumber] = no;
                    else uyarilar.Add($"{h.GetString()} sütunu bölümün program çıktıları arasında yok; okunmadı.");
                }
            }
            foreach (var satir in cs.RowsUsed().Skip(1))
            {
                var kod = satir.Cell(1).GetString().Trim().ToUpperInvariant();
                var aciklama = satir.Cell(3).GetString().Trim();
                if (kod.Length == 0 || aciklama.Length == 0 || aciklama.StartsWith("Katkı düzeyi:")) continue;
                if (!dersler.TryGetValue(kod, out var ders)) { uyarilar.Add($"{CiktiSayfasi} {satir.RowNumber()}. satır: {kod} dersi \"{DersSayfasi}\" sayfasında yok; atlandı."); continue; }
                var sira = (int?)Sayi(satir.Cell(2), kod, "ÖÇ No", 1, 50, true);
                if (sira is null) { Hata(kod, $"{CiktiSayfasi} {satir.RowNumber()}. satır: ÖÇ No yazılmalı."); continue; }
                if (aciklama.Length is < 5 or > 500) Hata(kod, $"ÖÇ{sira} açıklaması 5–500 karakter olmalı.");
                if (ders.Ciktilar.Any(c => c.Sira == sira)) { Hata(kod, $"ÖÇ{sira} birden fazla kez yazılmış."); continue; }
                var katkilar = new Dictionary<int, int>();
                foreach (var (sutun, no) in sutunlar)
                {
                    var h = satir.Cell(sutun);
                    if (h.IsEmpty()) continue;
                    if (!h.TryGetValue<double>(out var d) || d < 0 || d > 5 || d != Math.Floor(d)) { Hata(kod, $"ÖÇ{sira}–PÇ{no} katkı düzeyi geçersiz: \"{h.GetString()}\" (0–5)."); continue; }
                    if (d > 0) katkilar[no] = (int)d;
                }
                ders.Ciktilar.Add(new BolognaCiktiVerisi(sira.Value, aciklama, katkilar));
            }
        }
        else uyarilar.Add($"Dosyada \"{CiktiSayfasi}\" sayfası yok; öğrenme çıktıları aktarılmayacak.");

        foreach (var d in dersler.Values)
        {
            d.Ciktilar.Sort((a, b) => a.Sira.CompareTo(b.Sira));
            if (d.Ciktilar.Count > 0 && !d.Ciktilar.Select(c => c.Sira).SequenceEqual(Enumerable.Range(1, d.Ciktilar.Count)))
                Hata(d.Kod, "ÖÇ numaraları 1'den başlayıp ardışık olmalı.");
        }
        return (dersler.Values.ToList(), hatalar, uyarilar);
    }

    /// <summary>
    /// Bologna bilgileri (öğrenme çıktıları, katkı düzeyleri, AKTS) gönderilmiş veya onaylanmış raporların çıktı sonuçlarını
    /// belirler. Dersin dönem raporu ya da bir sınav raporu bölüm başkanlığına gönderilmiş veya onaylanmışsa bilgiler değiştirilemez;
    /// değişiklik için gönderim geri çekilir veya bölüm başkanı revizyon ister. Ders → kilit gerekçesi.
    /// </summary>
    public static async Task<Dictionary<int, string>> KilitlerAsync(SdsDbContext db, IReadOnlyCollection<int> dersIdleri)
    {
        var donem = await db.Dersler.AsNoTracking().Where(d => dersIdleri.Contains(d.Id))
            .Select(d => new { d.Id, d.DonemRaporDurumu }).ToListAsync();
        var sinavlar = await db.Sinavlar.AsNoTracking().Where(s => dersIdleri.Contains(s.DersId))
            .Select(s => new { s.DersId, s.Tur, s.RaporDurumu }).ToListAsync();
        var sonuc = new Dictionary<int, string>();
        foreach (var d in donem)
        {
            var raporlar = new List<string>();
            if (RaporDurumlari.Kilitli(d.DonemRaporDurumu)) raporlar.Add($"dönem raporu ({RaporDurumlari.Ad(d.DonemRaporDurumu).ToLowerInvariant()})");
            raporlar.AddRange(sinavlar.Where(s => s.DersId == d.Id && RaporDurumlari.Kilitli(s.RaporDurumu)).OrderBy(s => s.Tur)
                .Select(s => $"{SinavTuruAdi(s.Tur)} raporu ({RaporDurumlari.Ad(s.RaporDurumu).ToLowerInvariant()})"));
            if (raporlar.Count > 0)
                sonuc[d.Id] = $"Dersin {string.Join(", ", raporlar)} olduğu için Bologna bilgileri değiştirilemez: öğrenme çıktıları ve katkı " +
                    "düzeyleri raporun sonuçlarını belirler. Değişiklik için öğretim elemanı gönderimi geri çekmeli, onaylanmış raporda bölüm başkanı revizyon istemelidir.";
        }
        return sonuc;
    }

    private static string SinavTuruAdi(SinavTuru t) => t switch { SinavTuru.Vize => "vize", SinavTuru.Final => "final", SinavTuru.Butunleme => "bütünleme", _ => "bileşen" };

    public static async Task<AktarimOnizleme> OnizleAsync(SdsDbContext db, Bolum bolum, string yil, Donem donem, OgretimTuru tur,
        List<BolognaDersVerisi> veriler, Dictionary<string, List<string>> hatalar, List<string> uyarilar)
    {
        var kodlar = veriler.Select(v => v.Kod).ToList();
        var mevcutlar = await db.Dersler.AsNoTracking().Where(d => kodlar.Contains(d.Kod)).Select(d => new { d.Id, d.Kod, d.BolumId, d.AkademikYil, d.Donem, d.OgretimTuru }).ToListAsync();
        var hedefAnahtar = KuralServisi.DonemAnahtari(yil, donem);
        var adaylar = await EgitmenEslestirici.AdaylarAsync(db);
        var mevcutIdler = mevcutlar.Select(m => m.Id).ToList();
        var sorumlular = (await db.DersEgitmenleri.AsNoTracking().Where(e => mevcutIdler.Contains(e.DersId))
                .Select(e => new { e.DersId, e.KullaniciId, e.Gorev, Ad = (e.Kullanici.Unvan + " " + e.Kullanici.Ad + " " + e.Kullanici.Soyad).Trim() }).ToListAsync())
            .GroupBy(e => e.DersId).ToDictionary(g => g.Key, g => g.ToList());
        // Bologna'daki öğretim elemanına göre ekip önerisi (yalnızca bu dönemdeki ders veya açılacak ders için)
        AktarimSatiri Ekip(AktarimSatiri s, BolognaDersVerisi v)
        {
            var es = EgitmenEslestirici.Bul(v.OgretimElemani, adaylar, bolum.Id);
            if (es is null) return s;
            var ekip = s.DersId is { } id && sorumlular.TryGetValue(id, out var l) ? l : [];
            var sorumlu = ekip.FirstOrDefault(e => e.Gorev == EgitmenGorevi.Sorumlu);
            var durum = es.Durum != "Bulundu" ? es.Durum
                : sorumlu is not null ? (sorumlu.KullaniciId == es.KullaniciId ? "Ayni" : "Farkli")
                : ekip.Count > 0 ? "Farkli"
                : "Atanacak";
            return s with { OgretimElemani = v.OgretimElemani, EkipDurumu = durum, OnerilenEgitmenId = es.KullaniciId, OnerilenEgitmen = es.Ad, MevcutSorumlu = sorumlu?.Ad };
        }
        var kilitler = await KilitlerAsync(db, mevcutlar.Where(m => m.AkademikYil == yil && m.Donem == donem && m.OgretimTuru == tur).Select(m => m.Id).ToList());
        var satirlar = new List<AktarimSatiri>();
        foreach (var v in veriler.OrderBy(x => x.Yariyil ?? 99).ThenBy(x => x.Kod))
        {
            if (hatalar.TryGetValue(v.Kod, out var h)) { satirlar.Add(new(v.Kod, v.Ad, v.Yariyil, "Hatali", null, [], null, h, v.Ciktilar.Count)); continue; }
            if (YariyilDonemi(v.Yariyil!.Value) != donem) { satirlar.Add(new(v.Kod, v.Ad, v.Yariyil, "BaskaDonem", null, [], null, [], v.Ciktilar.Count)); continue; }
            var bu = mevcutlar.FirstOrDefault(m => m.Kod == v.Kod && m.AkademikYil == yil && m.Donem == donem && m.OgretimTuru == tur);
            if (bu is not null && bu.BolumId != bolum.Id)
            {
                satirlar.Add(new(v.Kod, v.Ad, v.Yariyil, "Cakisma", bu.Id, [], null, ["Bu ders kodu bu dönem başka bir bölümde açılmış."], v.Ciktilar.Count));
                continue;
            }
            if (bu is not null)
            {
                var f = BolognaKarsilastirici.Karsilastir(await BolognaKarsilastirici.DersVerisiAsync(db, bu.Id), v);
                if (f.Count > 0 && kilitler.TryGetValue(bu.Id, out var kilit))
                {
                    satirlar.Add(new(v.Kod, v.Ad, v.Yariyil, "Kilitli", bu.Id, f, null, [kilit], v.Ciktilar.Count));
                    continue;
                }
                satirlar.Add(Ekip(new(v.Kod, v.Ad, v.Yariyil, f.Count == 0 ? "Ayni" : "Degisen", bu.Id, f, null, [], v.Ciktilar.Count), v));
                continue;
            }
            var onceki = mevcutlar.Where(m => m.Kod == v.Kod && m.BolumId == bolum.Id && KuralServisi.DonemAnahtari(m.AkademikYil, m.Donem) < hedefAnahtar)
                .OrderByDescending(m => KuralServisi.DonemAnahtari(m.AkademikYil, m.Donem)).ThenBy(m => m.OgretimTuru == tur ? 0 : 1).FirstOrDefault();
            satirlar.Add(Ekip(new(v.Kod, v.Ad, v.Yariyil, "Yeni", null,
                onceki is null ? [] : BolognaKarsilastirici.Karsilastir(await BolognaKarsilastirici.DersVerisiAsync(db, onceki.Id), v),
                onceki is null ? null : KuralServisi.DonemAdi(onceki.AkademikYil, onceki.Donem), [], v.Ciktilar.Count), v));
        }
        return new AktarimOnizleme(yil, donem.ToString(), tur.ToString(), satirlar, uyarilar);
    }

    /// <summary>
    /// Seçilen yeni dersleri açar, değişenleri günceller. Önizlemedeki kurallar yeniden uygulanır (istemciye güvenilmez).
    /// ekipAta: Bologna'daki öğretim elemanı sistemde bulunan ve ekibi olmayan seçili derslere sorumlu olarak atanır
    /// (bilgileri aynı olan ders de seçilebilir); mevcut ekip hiçbir zaman değiştirilmez.
    /// </summary>
    public static async Task<AktarimSonucu> UygulaAsync(SdsDbContext db, Bolum bolum, string yil, Donem donem, OgretimTuru tur,
        List<BolognaDersVerisi> veriler, Dictionary<string, List<string>> hatalar, List<string> uyarilar, ISet<string> secilenler, bool ekipAta = false)
    {
        var onizleme = await OnizleAsync(db, bolum, yil, donem, tur, veriler, hatalar, uyarilar);
        var pc = await db.ProgramCiktilari.Where(p => p.BolumId == bolum.Id).ToDictionaryAsync(p => p.SiraNo, p => p.Id);
        int acilan = 0, guncellenen = 0, atlanan = 0, ekipAtanan = 0;
        var notlar = new List<string>();
        foreach (var s in onizleme.Dersler)
        {
            if (!secilenler.Contains(s.Kod)) continue;
            var ata = ekipAta && s.EkipDurumu == "Atanacak" && s.OnerilenEgitmenId is not null;
            if (ata && s.Durum == "Ayni")
            {
                db.DersEgitmenleri.Add(new DersEgitmen { DersId = s.DersId!.Value, KullaniciId = s.OnerilenEgitmenId!.Value, Gorev = EgitmenGorevi.Sorumlu });
                ekipAtanan++;
                continue;
            }
            if (s.Durum is not ("Yeni" or "Degisen")) { atlanan++; continue; }
            var v = veriler.First(x => x.Kod == s.Kod);
            if (s.Durum == "Yeni")
            {
                var d = new Ders
                {
                    Kod = v.Kod, Ad = v.Ad, AkademikYil = yil, Donem = donem, OgretimTuru = tur, Sinif = (v.Yariyil!.Value + 1) / 2, BolumId = bolum.Id,
                    Yariyil = v.Yariyil, Kredi = v.Kredi, Akts = v.Akts, TeorikSaat = v.Teorik, UygulamaSaat = v.Uygulama, Secmeli = v.Secmeli,
                };
                foreach (var c in v.Ciktilar)
                {
                    var oc = new OgrenmeCiktisi { SiraNo = c.Sira, Aciklama = c.Aciklama };
                    foreach (var (no, dz) in c.Katkilar) oc.Katkilar.Add(new CiktiKatkisi { OgrenmeCiktisi = oc, ProgramCiktisiId = pc[no], Duzey = dz });
                    d.OgrenmeCiktilari.Add(oc);
                }
                if (ata) { d.Egitmenler.Add(new DersEgitmen { Ders = d, KullaniciId = s.OnerilenEgitmenId!.Value, Gorev = EgitmenGorevi.Sorumlu }); ekipAtanan++; }
                db.Dersler.Add(d);
                acilan++;
                continue;
            }
            var ders = await db.Dersler.Include(x => x.OgrenmeCiktilari).ThenInclude(c => c.Katkilar).FirstAsync(x => x.Id == s.DersId);
            ders.Ad = v.Ad; ders.Yariyil = v.Yariyil; ders.Sinif = (v.Yariyil!.Value + 1) / 2; ders.Kredi = v.Kredi; ders.Akts = v.Akts;
            ders.TeorikSaat = v.Teorik; ders.UygulamaSaat = v.Uygulama; ders.Secmeli = v.Secmeli;
            if (ata) { db.DersEgitmenleri.Add(new DersEgitmen { DersId = ders.Id, KullaniciId = s.OnerilenEgitmenId!.Value, Gorev = EgitmenGorevi.Sorumlu }); ekipAtanan++; }
            var kullanilan = (await db.SoruOgrenmeCiktilari.Where(x => x.OgrenmeCiktisi.DersId == ders.Id).Select(x => x.OgrenmeCiktisiId).Distinct().ToListAsync()).ToHashSet();
            foreach (var eski in ders.OgrenmeCiktilari.Where(c => v.Ciktilar.All(y => y.Sira != c.SiraNo)).ToList())
            {
                if (kullanilan.Contains(eski.Id)) { notlar.Add($"{ders.Kod} ÖÇ{eski.SiraNo} sınav sorularıyla ilişkili olduğu için silinmedi."); continue; }
                db.CiktiKatkilari.RemoveRange(eski.Katkilar);
                db.OgrenmeCiktilari.Remove(eski);
            }
            foreach (var c in v.Ciktilar)
            {
                var oc = ders.OgrenmeCiktilari.FirstOrDefault(x => x.SiraNo == c.Sira);
                if (oc is null) { oc = new OgrenmeCiktisi { DersId = ders.Id, SiraNo = c.Sira }; ders.OgrenmeCiktilari.Add(oc); }
                oc.Aciklama = c.Aciklama;
                // Katkılar yerinde güncellenir: değişen düzey yazılır, dosyada olmayan silinir, yeni olan eklenir
                var hedef = c.Katkilar.ToDictionary(k => pc[k.Key], k => k.Value);
                foreach (var k in oc.Katkilar.ToList())
                {
                    if (hedef.TryGetValue(k.ProgramCiktisiId, out var dz)) k.Duzey = dz;
                    else { oc.Katkilar.Remove(k); db.CiktiKatkilari.Remove(k); }
                }
                foreach (var (pcId, dz) in hedef.Where(h => oc.Katkilar.All(k => k.ProgramCiktisiId != h.Key)))
                    oc.Katkilar.Add(new CiktiKatkisi { OgrenmeCiktisi = oc, ProgramCiktisiId = pcId, Duzey = dz });
            }
            guncellenen++;
        }
        await db.SaveChangesAsync();
        return new AktarimSonucu(acilan, guncellenen, atlanan, notlar, ekipAtanan);
    }
}
