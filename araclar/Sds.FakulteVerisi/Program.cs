using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ClosedXML.Excel;
using DocumentFormat.OpenXml.Packaging;
using Sds.OrnekVeri;
using W = DocumentFormat.OpenXml.Wordprocessing;

// Selçuk Üniversitesi Teknoloji Fakültesi Bilgisayar Mühendisliği verisini çalışan sisteme, sistemin kendi API'si üzerinden aktarır:
// hesaplar (gerçek kadro ve unvanlar), program çıktıları, Bologna aktarımı (gerçek dersler, ÖÇ'ler, ÖÇ–PÇ matrisi), ders ekipleri,
// değerlendirme planları ve her dersin sınavları (sınıf listesi → cevap anahtarı → eşleştirme → notlar → öğrenme çıktıları).
// Öğrenciler ve notlar SENTETİKTİR (yönerge: testlerde gerçek öğrenci verisi yerine sentetik veri). Sabit tohum kullanır.
// Kullanım (boş bir veritabanında, demo verisi kapalıyken):
//   dotnet run --project araclar/Sds.FakulteVerisi -- --admin-sifre <ilk yöneticinin şifresi> [--api http://localhost:5080]
Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;

string? Arg(string ad) { var i = Array.IndexOf(args, ad); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
var taban = Arg("--api") ?? "http://localhost:5080";
var adminEposta = Arg("--admin") ?? "admin@selcuk.edu.tr";
var kok = KokKlasor();
var hesapDosyasi = Arg("--hesaplar") ?? Path.Combine(kok, "yerel", "hesaplar.md");
var veri = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "veri", "fakulte.json")))!;
var r = new Random(2026);
var api = new Api(taban);

// Canlı deneme dosyaları: aktarılmış veritabanındaki bir dersin bütünleme sınavı için OBİS listesi ve optik dosyası üretilir
if (args.Contains("--canli-deneme"))
{
    await CanliDenemeAsync();
    return;
}

var adminSifre = Arg("--admin-sifre") ?? Environment.GetEnvironmentVariable("SDS_ADMIN_SIFRE")
    ?? throw new ArgumentException("--admin-sifre gerekli (ilk sistem yöneticisinin şifresi)");

// ------------------------------------------------------------------------------------------------ 1. Yönetici, kurum
var admin = await api.GirisAsync(adminEposta, adminSifre);
if (api.SonGirisSifreDegistirmeli)
{
    // İlk kurulumdaki geçici yönetici şifresi değiştirilir (değiştirilmeden yönetim işlemleri yapılamaz)
    var yeni = SifreUret();
    await admin.Gonder(HttpMethod.Post, "/api/auth/sifre-degistir", new { mevcutSifre = adminSifre, yeniSifre = yeni, yeniSifreTekrar = yeni });
    adminSifre = yeni;
    admin = await api.GirisAsync(adminEposta, adminSifre);
}
var fakulteler = (await admin.Al("/api/tanimlar/fakulteler"))!.AsArray();
var fakulte = fakulteler.First(f => f!["ad"]!.GetValue<string>() == veri["fakulte"]!.GetValue<string>())!;
var fakulteId = fakulte["id"]!.GetValue<int>();
var bolumId = fakulte["bolumler"]!.AsArray().First(b => b!["ad"]!.GetValue<string>() == veri["bolum"]!.GetValue<string>())!["id"]!.GetValue<int>();
var mevcut = (await admin.Al("/api/yonetim/kullanicilar"))!.AsArray().Select(k => k!["eposta"]!.GetValue<string>()).ToHashSet();
var personel = veri["personel"]!.AsArray().Select(p => p!).ToList();
if (personel.Any(p => mevcut.Contains(p["eposta"]!.GetValue<string>())))
    throw new InvalidOperationException("Fakülte personeli zaten kayıtlı. Araç boş bir veritabanında (demo verisi kapalı) çalıştırılmalıdır.");
Log($"Kurum: {veri["fakulte"]} / {veri["bolum"]} (fakülte #{fakulteId}, bölüm #{bolumId})");

// Program çıktıları: Bologna'daki resmî metinler
var pcMevcut = (await admin.Al($"/api/tanimlar/bolumler/{bolumId}/program-ciktilari"))!.AsArray().OrderBy(p => p!["siraNo"]!.GetValue<int>()).ToList();
var pcler = veri["programCiktilari"]!.AsArray().Select(p => p!.GetValue<string>()).ToList();
await admin.Gonder(HttpMethod.Put, $"/api/tanimlar/bolumler/{bolumId}/program-ciktilari",
    pcler.Select((a, i) => new { id = i < pcMevcut.Count ? pcMevcut[i]!["id"]!.GetValue<int?>() : null, aciklama = a }).ToList());
Log($"Program çıktıları: {pcler.Count}");

// ------------------------------------------------------------------------------------------------ 2. Hesaplar
var sifreler = new Dictionary<string, string>();
var istemci = new Dictionary<string, HttpClient>();
var adlar = new Dictionary<string, string>();
var personelNo = 20100;
foreach (var p in personel)
{
    var eposta = p["eposta"]!.GetValue<string>();
    var rol = p["rol"]!.GetValue<string>();
    var eklendi = await admin.Gonder(HttpMethod.Post, "/api/yonetim/kullanicilar", new
    {
        unvan = p["unvan"]!.GetValue<string>(), ad = p["ad"]!.GetValue<string>(), soyad = p["soyad"]!.GetValue<string>(), eposta,
        personelNo = (personelNo += 7).ToString(), yoneticiYetkisi = false, rol,
        bolumId = rol == "Dekanlik" ? (int?)null : bolumId, fakulteId = rol == "Dekanlik" ? fakulteId : (int?)null,
    });
    var gecici = eklendi!["geciciSifre"]!.GetValue<string>();
    var sifre = SifreUret();
    var c = await api.GirisAsync(eposta, gecici);
    await c.Gonder(HttpMethod.Post, "/api/auth/sifre-degistir", new { mevcutSifre = gecici, yeniSifre = sifre, yeniSifreTekrar = sifre });
    istemci[eposta] = await api.GirisAsync(eposta, sifre);
    sifreler[eposta] = sifre;
    adlar[eposta] = $"{p["unvan"]} {p["ad"]} {p["soyad"]}";
}
var kullaniciId = (await admin.Al("/api/yonetim/kullanicilar"))!.AsArray().ToDictionary(k => k!["eposta"]!.GetValue<string>(), k => k!["id"]!.GetValue<int>());
var baskanEposta = personel.First(p => p["rol"]!.GetValue<string>() == "BolumBaskani")["eposta"]!.GetValue<string>();
var baskan = istemci[baskanEposta];
Log($"Hesaplar: {personel.Count} (bölüm başkanı {adlar[baskanEposta]})");
// Canlı Bologna aktarımı için bölümün Bologna program kodu
await baskan.Gonder(HttpMethod.Put, "/api/birim/bologna/kaynak", new { programKodu = "teknoloji_fakultesi-bilgisayar_muhendisligi" });
YazHesaplar();

// ------------------------------------------------------------------------------------------------ 3. Öğrenciler (sentetik)
var kohortlar = new Dictionary<int, List<Ogrenci>>();
var kullanilan = new HashSet<string>();
foreach (var (yy, adet) in new[] { (22, 58), (23, 64), (24, 66), (25, 70), (26, 72) })
{
    var siralar = Enumerable.Range(1, 160).OrderBy(_ => r.Next()).Take(adet).Order();
    kohortlar[yy] = siralar.Select(s =>
    {
        string ad, soyad;
        do
        {
            var kadin = r.NextDouble() < 0.33;
            ad = (kadin ? Isimler.Kadin : Isimler.Erkek)[r.Next(50)];
            if (r.NextDouble() < 0.1) ad += " " + (kadin ? Isimler.IkinciAdKadin : Isimler.IkinciAdErkek)[r.Next(5)];
            soyad = Isimler.Soyad[r.Next(Isimler.Soyad.Length)];
        } while (!kullanilan.Add(ad + soyad));
        return new Ogrenci($"{yy}3301{s:000}", ad, soyad, Normal(r, 0.25, 0.95));
    }).ToList();
}
var tekrarlar = new Dictionary<string, List<Ogrenci>>(); // ders kodu → geçen yıl başarısız olup dersi tekrar alanlar
var tumOgrenciler = kohortlar.Values.SelectMany(x => x).ToDictionary(o => o.No);

// ------------------------------------------------------------------------------------------------ 4. Dönemler
var olusanOnlemler = new List<(int DersId, string Kod)>();
var dersIdleri = new Dictionary<(string Yil, string Donem, string Kod), int>();
foreach (var donem in veri["donemler"]!.AsArray().Select(d => d!))
{
    var yil = donem["akademikYil"]!.GetValue<string>();
    var donemAdi = donem["donem"]!.GetValue<string>();
    var dersler = donem["dersler"]!.AsArray().Select(d => d!).ToList();
    Log($"==== {yil} {donemAdi}: {dersler.Count} ders");

    // Bologna'dan Dersleri Getir: bölüm başkanı şablonu doldurup yükler ve hepsini onaylar
    var bologna = BolognaExcel(dersler, pcler.Count);
    var form = new MultipartFormDataContent { { Dosya(bologna, "bologna.xlsx"), "dosya", "Bologna_Ders_Listesi.xlsx" },
        { new StringContent(yil), "akademikYil" }, { new StringContent(donemAdi), "donem" },
        { new StringContent(string.Join(",", dersler.Select(d => d["kod"]!.GetValue<string>()))), "secilenler" } };
    var aktarim = await baskan.Form($"/api/birim/bologna/uygula", form);
    Log($"Bologna aktarımı: {aktarim!["acilan"]} ders açıldı");

    var adminDersler = (await admin.Al("/api/yonetim/dersler"))!.AsArray();
    foreach (var d in adminDersler)
        dersIdleri[(d!["akademikYil"]!.GetValue<string>(), d["donem"]!.GetValue<string>(), d["kod"]!.GetValue<string>())] = d["id"]!.GetValue<int>();

    // Seçmeli dersler: her öğrenci yarıyılındaki seçmelilerden birkaçını alır
    var secmeliKayit = new Dictionary<string, List<Ogrenci>>();
    foreach (var grup in dersler.Where(d => d["secmeli"]!.GetValue<bool>()).GroupBy(d => d["yariyil"]!.GetValue<int>()))
    {
        var kodlar = grup.Select(d => d["kod"]!.GetValue<string>()).ToList();
        kodlar.ForEach(k => secmeliKayit[k] = []);
        var adet = Math.Min(kodlar.Count, kodlar.Count >= 6 ? 3 : kodlar.Count >= 4 ? 2 : 1);
        foreach (var o in Kohort(yil, grup.Key))
            foreach (var k in kodlar.OrderBy(_ => r.Next()).Take(adet)) secmeliKayit[k].Add(o);
    }

    foreach (var d in dersler)
    {
        var kod = d["kod"]!.GetValue<string>();
        var dersId = dersIdleri[(yil, donemAdi, kod)];
        var sorumlu = d["sorumlu"]!.GetValue<string>();
        var yardimcilar = d["yardimcilar"]!.AsArray().Select(x => x!.GetValue<string>()).ToList();
        await baskan.Gonder(HttpMethod.Put, $"/api/birim/dersler/{dersId}/ekip",
            new { kullaniciIdleri = new[] { sorumlu }.Concat(yardimcilar).Select(e => kullaniciId[e]).ToList(), sorumluId = kullaniciId[sorumlu] });

        var yariyil = d["yariyil"]!.GetValue<int>();
        var ogrenciler = d["secmeli"]!.GetValue<bool>() ? secmeliKayit[kod] : Kohort(yil, yariyil).ToList();
        if (tekrarlar.TryGetValue(kod, out var tekrar)) ogrenciler = [.. ogrenciler, .. tekrar.Where(t => ogrenciler.All(o => o.No != t.No))];
        else if (!d["secmeli"]!.GetValue<bool>() && yil == "2025-2026" && yariyil <= 6)
            ogrenciler = [.. ogrenciler, .. Kohort(yil, yariyil + 2).OrderBy(o => o.Yetenek).Take(3)]; // alttan alanlar
        ogrenciler = ogrenciler.OrderBy(o => o.No).ToList();
        var ders = new DersCalismasi(d, dersId, yil, donemAdi, ogrenciler, adlar[sorumlu], Zorluk(kod));
        var c = istemci[sorumlu];

        // Değerlendirme planı (Bologna'daki değerlendirme sistemi vize %40 + final %60 değilse)
        var plan = d["degerlendirme"]!.AsArray().Select(x => (Tur: x![0]!.GetValue<string>(), Agirlik: x[1]!.GetValue<int>())).ToList();
        var standart = plan.Count == 2 && plan.Any(p => p.Tur == "Vize" && p.Agirlik == 40) && plan.Any(p => p.Tur == "Final" && p.Agirlik == 60);
        if (!standart)
            await c.Gonder(HttpMethod.Put, $"/api/dersler/{dersId}/degerlendirme-plani",
                plan.Select(p => new { id = (int?)null, tur = p.Tur, ad = BilesenAdi(p.Tur, kod), agirlik = p.Agirlik }).ToList());

        await SinavAsync(c, ders, "vize", '1', ders.Ogrenciler);
        await SinavAsync(c, ders, "final", '2', ders.Ogrenciler);
        if (!standart) await BilesenNotlariAsync(c, ders);

        // Bütünleme: geçen yıl derslerinin yaklaşık yarısında, bu dönem birkaç derste
        var donemSonucu = await c.Al($"/api/dersler/{dersId}/donem");
        var basarisizlar = donemSonucu!["ogrenciler"]!.AsArray().Where(o => o!["durum"]!.GetValue<string>() == "Başarısız")
            .Select(o => o!["ogrenciNo"]!.GetValue<string>()).ToList();
        var butOlasiligi = yil == "2025-2026" ? 0.5 : 0.2;
        if (basarisizlar.Count >= 3 && r.NextDouble() < butOlasiligi)
        {
            await SinavAsync(c, ders, "butunleme", '3', basarisizlar.Select(n => tumOgrenciler[n]).ToList(), butunleme: true);
            donemSonucu = await c.Al($"/api/dersler/{dersId}/donem");
        }
        var sonBasarisiz = donemSonucu!["ogrenciler"]!.AsArray().Where(o => o!["durum"]!.GetValue<string>() == "Başarısız")
            .Select(o => tumOgrenciler[o!["ogrenciNo"]!.GetValue<string>()]).ToList();
        if (yil == "2025-2026" && donemAdi == "Guz") tekrarlar[kod] = sonBasarisiz;

        // Sürekli iyileştirme (MÜDEK): geçen yılın eşik altındaki çıktısı için sonraki döneme önlem
        if (yil == "2025-2026")
        {
            var dusuk = donemSonucu["ciktilar"]!.AsArray().Where(x => x!["donemBasarisi"] is JsonValue v && v.GetValue<decimal>() < 50)
                .OrderBy(x => x!["donemBasarisi"]!.GetValue<decimal>()).FirstOrDefault();
            if (dusuk is not null && r.NextDouble() < 0.75)
            {
                var no = dusuk["siraNo"]!.GetValue<int>();
                var basari = dusuk["donemBasarisi"]!.GetValue<decimal>();
                await c.Gonder(HttpMethod.Post, $"/api/dersler/{dersId}/onlemler", new
                {
                    hedefTuru = "OgrenmeCiktisi", hedefNo = no,
                    sorun = $"ÖÇ{no} dönem başarısı %{basari.ToString("0.#", Tr)} ile %50 eşiğinin altında kaldı.",
                    aciklama = Onlemler[r.Next(Onlemler.Length)], uygulamaAkademikYil = "2026-2027", uygulamaDonemi = donemAdi,
                });
                olusanOnlemler.Add((dersId, kod));
            }
        }
        Log($"  {kod} {d["ad"]} — {ogrenciler.Count} öğrenci, {(standart ? "vize/final" : "plan: " + string.Join(", ", plan.Select(p => $"{p.Tur} %{p.Agirlik}")))}");
    }
}

// ------------------------------------------------------------------------------------------------ 5. Önlemlerin etkisi (2026-2027 Güz verisiyle)
var degerlendirilen = 0;
foreach (var kod in olusanOnlemler.Select(o => o.Kod).Distinct())
{
    if (!dersIdleri.TryGetValue(("2026-2027", "Guz", kod), out var yeniId)) continue;
    var ders = veri["donemler"]![2]!["dersler"]!.AsArray().First(d => d!["kod"]!.GetValue<string>() == kod)!;
    var c = istemci[ders["sorumlu"]!.GetValue<string>()];
    foreach (var o in (await c.Al($"/api/dersler/{yeniId}/onlemler"))!.AsArray().Where(o => o!["sonrakiBasari"] is JsonValue))
    {
        var fark = o!["fark"]!.GetValue<decimal>();
        var kaynak = o["kaynakDersId"]!.GetValue<int>();
        var onlemId = o["id"]!.GetValue<int>();
        await c.Gonder(HttpMethod.Put, $"/api/dersler/{kaynak}/onlemler/{onlemId}", new { durum = "Uygulandi" });
        await c.Gonder(HttpMethod.Put, $"/api/dersler/{kaynak}/onlemler/{onlemId}", new
        {
            durum = "Degerlendirildi", etki = fark >= 5 ? "Etkili" : fark >= 0 ? "KismenEtkili" : "Etkisiz",
            degerlendirmeNotu = $"2026-2027 Güz döneminde çıktı başarısı {(fark >= 0 ? "+" : "")}{fark.ToString("0.#", Tr)} puan değişti.",
        });
        degerlendirilen++;
    }
}
Log($"Önlemler: {olusanOnlemler.Count} oluşturuldu, {degerlendirilen} tanesinin etkisi değerlendirildi");

// ------------------------------------------------------------------------------------------------ 6. Dönem durumları
var donemler = (await admin.Al("/api/tanimlar/donemler"))!.AsArray();
int DonemId(string yil, string d) => donemler.First(x => x!["akademikYil"]!.GetValue<string>() == yil && x["donem"]!.GetValue<string>() == d)!["id"]!.GetValue<int>();
await admin.Gonder(HttpMethod.Post, $"/api/tanimlar/donemler/{DonemId("2025-2026", "Guz")}/durum", new { durum = "Kapali" });
await admin.Gonder(HttpMethod.Post, $"/api/tanimlar/donemler/{DonemId("2025-2026", "Guz")}/durum", new { durum = "Arsiv" });
await admin.Gonder(HttpMethod.Post, $"/api/tanimlar/donemler/{DonemId("2025-2026", "Bahar")}/durum", new { durum = "Kapali" });
Log("Dönemler: 2025-2026 Güz arşivlendi, 2025-2026 Bahar kapatıldı, 2026-2027 Güz açık");
Log($"Bitti. Hesaplar: {hesapDosyasi}");
return;

// ================================================================================================== Yardımcılar

IEnumerable<Ogrenci> Kohort(string yil, int yariyil)
{
    var yy = int.Parse(yil[2..4]) - (yariyil + 1) / 2 + 1;
    return kohortlar.TryGetValue(yy, out var l) ? l : [];
}

async Task SinavAsync(HttpClient c, DersCalismasi ders, string tur, char turKodu, List<Ogrenci> liste, bool butunleme = false)
{
    var kod = ders.Kod;
    var b = Bicim(kod, tur);
    var yetenekFarki = butunleme ? 0.35 : tur == "final" ? 0.1 : 0.0;
    var girmeyenOrani = butunleme ? 0.2 : tur == "vize" ? 0.04 : 0.03;
    var girenler = liste.Where(_ => r.NextDouble() >= girmeyenOrani).ToList();
    var sinifListesi = SinifListesi(ders, liste, tur);
    JsonNode sinav;
    int toplamSoru;
    if (b.Tur == "AcikUclu")
    {
        var form = new MultipartFormDataContent { { new StringContent("AcikUclu"), "format" }, { Dosya(sinifListesi, "liste.xlsx"), "sinifListeleri", "OBIS_Sinif_Listesi.xlsx" } };
        sinav = (await c.Form($"/api/dersler/{ders.Id}/sinavlar/{tur}/dosyalar", form))!;
        var s = $"/api/sinavlar/{sinav["id"]}";
        await c.Gonder(HttpMethod.Put, $"{s}/acik-uclu/soru-ayarlari", new
        {
            soruSayisi = b.KlasikPuanlar.Count, maksimumPuan = 100m, puanlariDinamikDagit = false,
            sorular = b.KlasikPuanlar.Select((p, i) => new { soruNo = i + 1, puan = p, iptal = false }).ToList(),
        });
        var notlar = KlasikNotlar(ders, liste, girenler, b.KlasikPuanlar, 1, yetenekFarki, tur);
        await c.Form($"{s}/acik-uclu/notlar", new MultipartFormDataContent { { Dosya(notlar, "notlar.xlsx"), "dosya", "Notlar.xlsx" } });
        await c.Gonder(HttpMethod.Post, $"{s}/notlar/tamamla", null);
        toplamSoru = b.KlasikPuanlar.Count;
    }
    else
    {
        var test = TestSinavi(b.TestSoru, b.Kitapcik, ders.Zorluk + (tur == "final" ? 0.15 : 0), problemli: r.NextDouble() < 0.15);
        var optik = Optik(test, girenler, turKodu, yetenekFarki, ders.Zorluk);
        var form = new MultipartFormDataContent { { new StringContent(b.Tur), "format" }, { Dosya(optik, "optik.txt"), "optik", "Optik.txt" },
            { Dosya(sinifListesi, "liste.xlsx"), "sinifListeleri", "OBIS_Sinif_Listesi.xlsx" } };
        sinav = (await c.Form($"/api/dersler/{ders.Id}/sinavlar/{tur}/dosyalar", form))!;
        var s = $"/api/sinavlar/{sinav["id"]}";
        var anahtar = (await c.Al($"{s}/cevap-anahtari"))!;
        var kitapciklar = anahtar["optikSecenekleri"]!.AsArray().Where(o => o!["cevapAnahtariMi"]!.GetValue<bool>())
            .OrderBy(o => o!["kitapcik"]!.GetValue<string>())
            .Select(o => new { kitapcik = o!["kitapcik"]!.GetValue<string>(), cevaplar = (o["cevaplar"] is JsonArray dz ? dz.Select(x => x!.ToString()) : o["cevaplar"]!.GetValue<string>().Select(ch => ch.ToString())).ToList() }).ToList();
        await c.Gonder(HttpMethod.Put, $"{s}/cevap-anahtari", new
        {
            soruSayisi = b.TestSoru, maksimumPuan = b.TestPuan, kitapcikSayisi = b.Kitapcik, puanlariDinamikDagit = true, birdenFazlaDogruKabul = false,
            sorular = Array.Empty<object>(), kitapciklar,
        });
        if (b.Tur == "Karma") await c.Gonder(HttpMethod.Put, $"{s}/klasik/ayarlar", new { puanlar = b.KlasikPuanlar });
        var esl = (await c.Al($"{s}/eslestirme"))!;
        foreach (var k in esl["bekleyenKagitlar"]!.AsArray())
            await c.Gonder(HttpMethod.Post, $"{s}/eslestirme/gozardi/{k!["id"]}", null);
        await c.Gonder(HttpMethod.Post, $"{s}/eslestirme/tamamla", null);
        if (b.Tur == "Karma")
        {
            var notlar = KlasikNotlar(ders, girenler, girenler, b.KlasikPuanlar, b.TestSoru + 1, yetenekFarki, tur);
            await c.Form($"{s}/klasik/notlar", new MultipartFormDataContent { { Dosya(notlar, "klasik.xlsx"), "dosya", "Klasik_Notlar.xlsx" } });
        }
        await c.Gonder(HttpMethod.Post, $"{s}/notlar/tamamla", null);
        if (b.Kitapcik == 2)
            await c.Gonder(HttpMethod.Put, $"{s}/kitapcik-eslestirme", new { kitapciklar = new[] { new { kitapcik = "B", anaSoruNolari = test.BdenAya.Select(x => (int?)x).ToList() } } });
        toplamSoru = b.TestSoru + b.KlasikPuanlar.Count;
    }

    // Soru – öğrenme çıktısı eşleştirmesi: bilişsel çıktılar sorulara dağıtılır, bazı sorular iki çıktıyı ölçer (70/30)
    var s2 = $"/api/sinavlar/{sinav["id"]}";
    var ciktilar = (await c.Al($"{s2}/ogrenme-ciktilari"))!["ciktilar"]!.AsArray()
        .Select(x => (Id: x!["id"]!.GetValue<int>(), No: x["siraNo"]!.GetValue<int>(), Metin: x["aciklama"]!.GetValue<string>())).OrderBy(x => x.No).ToList();
    var bilissel = ciktilar.Where(x => !Duyussal(x.Metin)).ToList();
    if (bilissel.Count == 0) bilissel = ciktilar;
    if (tur == "vize" && bilissel.Count > 3) bilissel = bilissel.Take((bilissel.Count + 1) / 2 + 1).ToList(); // vize dönemin ilk yarısı
    var iliskiler = new List<object>();
    for (var q = 1; q <= toplamSoru; q++)
    {
        var birincil = bilissel[(q - 1) % bilissel.Count];
        if (q % 4 == 0 && bilissel.Count > 1)
        {
            var ikincil = bilissel[q % bilissel.Count];
            iliskiler.Add(new { soruNo = q, ciktiId = birincil.Id, duzey = "Birincil", pay = 70m });
            iliskiler.Add(new { soruNo = q, ciktiId = ikincil.Id, duzey = "Ikincil", pay = 30m });
        }
        else iliskiler.Add(new { soruNo = q, ciktiId = birincil.Id, duzey = "Birincil", pay = 100m });
    }
    await c.Gonder(HttpMethod.Put, $"{s2}/ogrenme-ciktilari/eslestirme", new { eslestirmeler = (object?)null, tamamla = true, iliskiler });
}

// Sunumda canlı denenecek bütünleme sınavlarının dosyaları: çoktan seçmeli, karma ve açık uçlu biçimler için birer ders.
// Öğrenciler dersin dönem sonucunda başarısız veya şartlı geçen öğrencileridir (bütünleme hakkı olanlar). Her sınav için
// OBİS sınıf listesi, gerekiyorsa optik dosyası (cevap anahtarı satırıyla; iki kâğıtta numara bilerek bir hane hatalı),
// klasik puanların Excel'i, sınavın Word soru kâğıdı (cevap anahtarı optikle aynı) ve adım adım giriş notu yazılır.
//   dotnet run --project araclar/Sds.FakulteVerisi -- --canli-deneme [--cikti <klasör>]
async Task CanliDenemeAsync()
{
    var yil = Arg("--yil") ?? "2026-2027";
    var kokCikti = Arg("--cikti") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "SDS Canlı Deneme");
    var hesaplar = File.ReadAllLines(hesapDosyasi).Where(l => l.StartsWith("| ") && l.Contains('@'))
        .Select(l => l.Split('|').Select(x => x.Trim()).ToArray()).ToDictionary(x => x[3], x => (Ad: x[1], Sifre: x[4]), StringComparer.OrdinalIgnoreCase);

    // Eski düzende kök klasöre yazılmış dosyalar kaldırılır (yeni dosyalar alt klasörlerde)
    foreach (var eski in new[] { "OBIS_Sinif_Listesi_3301751_Butunleme.xlsx", "Optik_3301751_Butunleme.txt" })
        if (File.Exists(Path.Combine(kokCikti, eski))) File.Delete(Path.Combine(kokCikti, eski));

    await HazirlaAsync("CoktanSecmeli", "3301751", "1 - Çoktan Seçmeli");
    await HazirlaAsync("Karma", "3301753", "2 - Karma");
    await HazirlaAsync("AcikUclu", "3301573", "3 - Açık Uçlu");

    async Task HazirlaAsync(string bicim, string dersKodu, string klasorAdi)
    {
        var dersVerisi = veri["donemler"]!.AsArray().SelectMany(d => d!["dersler"]!.AsArray()).First(d => d!["kod"]!.GetValue<string>() == dersKodu)!;
        var sorumluEposta = dersVerisi["sorumlu"]!.GetValue<string>();
        var c = await api.GirisAsync(sorumluEposta, hesaplar[sorumluEposta].Sifre);
        var dersId = (await c.Al($"/api/dersler?akademikYil={yil}"))!.AsArray().First(d => d!["kod"]!.GetValue<string>() == dersKodu)!["id"]!.GetValue<int>();
        var donem = (await c.Al($"/api/dersler/{dersId}/donem"))!;
        var ogrenciler = donem["ogrenciler"]!.AsArray().Select(o => o!)
            .Where(o => o["durum"]!.GetValue<string>() is "Başarısız" or "Şartlı Geçer")
            .Select(o =>
            {
                var adSoyad = o["adSoyad"]!.GetValue<string>();
                var bosluk = adSoyad.LastIndexOf(' ');
                var puan = o["agirlikli"] is JsonValue v ? (double)v.GetValue<decimal>() : 20;
                return new Ogrenci(o["ogrenciNo"]!.GetValue<string>(), adSoyad[..bosluk], adSoyad[(bosluk + 1)..], (puan - 50) / 30);
            }).OrderBy(o => o.No).ToList();
        if (ogrenciler.Count == 0) throw new InvalidOperationException($"{dersKodu} dersinde bütünleme hakkı olan öğrenci yok.");
        var ders = new DersCalismasi(dersVerisi, dersId, yil, "Guz", ogrenciler, hesaplar[sorumluEposta].Ad, 0);
        var girenler = ogrenciler.Where(_ => r.NextDouble() >= 0.15).ToList();
        var klasor = Path.Combine(kokCikti, $"{klasorAdi} - {dersKodu} {ders.Ad}");
        Directory.CreateDirectory(klasor);
        var dosyaKoku = $"{dersKodu}_Butunleme";
        File.WriteAllBytes(Path.Combine(klasor, $"OBIS_Sinif_Listesi_{dosyaKoku}.xlsx"), SinifListesi(ders, ogrenciler, "butunleme"));

        var sorular = CanliSorular(dersKodu);
        var test = sorular.Where(s => s.Secenekler is not null).ToList();
        var klasik = sorular.Where(s => s.Secenekler is null).ToList();
        // Çoktan seçmeli sorularda doğru şıkkın yeri rastgele seçilir; Word'deki anahtar ile optikteki anahtar aynıdır
        var yerlesik = test.Select(s =>
        {
            var harf = "ABCDE"[r.Next(5)];
            var siklar = s.Secenekler!.Skip(1).ToList();
            siklar.Insert("ABCDE".IndexOf(harf), s.Secenekler![0]);
            return (s.Metin, s.Puan, Siklar: siklar, Dogru: harf);
        }).ToList();

        if (test.Count > 0)
        {
            var t = TestSinavi(test.Count, 1, -0.2, problemli: false);
            t = t with
            {
                Sorular = t.Sorular.Select((s, i) =>
                {
                    var d = yerlesik[i].Dogru;
                    return s with { Dogru = d, GucluCeldirici = s.GucluCeldirici == d ? "ABCDE".First(h => h != d) : s.GucluCeldirici };
                }).ToList(),
            };
            var optik = Encoding.GetEncoding(1254).GetString(Optik(t, girenler, '3', 0.6, 0)).Split("\r\n", StringSplitOptions.RemoveEmptyEntries).ToList();
            foreach (var i in new[] { 2, Math.Max(3, optik.Count / 2) }.Where(i => i < optik.Count))
            {
                var satir = optik[i].ToCharArray();
                do satir[7] = satir[7] == '9' ? '0' : (char)(satir[7] + 1);
                while (ogrenciler.Any(o => o.No == new string(satir, 0, 9)));
                optik[i] = new string(satir);
            }
            File.WriteAllBytes(Path.Combine(klasor, $"Optik_{dosyaKoku}.txt"), Encoding.GetEncoding(1254).GetBytes(string.Join("\r\n", optik) + "\r\n"));
        }
        if (klasik.Count > 0)
        {
            var ad = bicim == "Karma" ? $"Klasik_Notlar_{dosyaKoku}.xlsx" : $"Notlar_{dosyaKoku}.xlsx";
            File.WriteAllBytes(Path.Combine(klasor, ad),
                KlasikNotlar(ders, bicim == "Karma" ? girenler : ogrenciler, girenler, klasik.Select(k => k.Puan).ToList(), test.Count + 1, 0.4, "butunleme"));
        }

        // Sınavın Word soru kâğıdı
        var satirlar = new List<(string Metin, bool Kalin)>
        {
            ("SELÇUK ÜNİVERSİTESİ TEKNOLOJİ FAKÜLTESİ", true),
            ($"{dersKodu} {ders.Ad} – Bütünleme Sınavı{(test.Count > 0 ? " (A Kitapçığı)" : "")}", true),
            ($"Süre {(bicim == "AcikUclu" ? 90 : 75)} dakikadır. Toplam {sorular.Count} soru, 100 puan.", false),
            ("", false),
        };
        var no = 1;
        foreach (var s in yerlesik)
        {
            satirlar.Add(($"{no++}. {s.Metin} ({s.Puan:0.#} puan)", false));
            for (var k = 0; k < 5; k++) satirlar.Add(($"{"ABCDE"[k]}) {s.Siklar[k]}", false));
            satirlar.Add(("", false));
        }
        if (klasik.Count > 0 && test.Count > 0) satirlar.Add(("KLASİK SORULAR", true));
        foreach (var s in klasik) { satirlar.Add(($"{no++}. {s.Metin} ({s.Puan:0.#} puan)", false)); satirlar.Add(("", false)); }
        if (test.Count > 0)
        {
            satirlar.Add(("CEVAP ANAHTARI (A Kitapçığı)", true));
            for (var i = 0; i < yerlesik.Count; i += 5)
                satirlar.Add((string.Join("   ", yerlesik.Skip(i).Take(5).Select((s, j) => $"{i + j + 1}-{s.Dogru}")), false));
        }
        WordYaz(Path.Combine(klasor, $"Soru_Kagidi_{dosyaKoku}.docx"), satirlar);

        // Adım adım giriş notu
        var not = new StringBuilder();
        var bicimAdi = bicim switch { "CoktanSecmeli" => "Çoktan Seçmeli", "Karma" => "Karma (Test + Klasik)", _ => "Açık Uçlu" };
        not.AppendLine($"{dersKodu} {ders.Ad.ToUpper(Tr)} · BÜTÜNLEME · {bicimAdi.ToUpper(Tr)}");
        not.AppendLine(new string('=', 70));
        not.AppendLine($"Giriş: {hesaplar[sorumluEposta].Ad} ({sorumluEposta}) – şifre 'Giriş Bilgileri.txt' dosyasında");
        not.AppendLine($"Bütünleme hakkı olan {ogrenciler.Count} öğrenci; sınava giren {girenler.Count} öğrenci. {sorular.Count} soru, toplam 100 puan.");
        not.AppendLine();
        not.AppendLine($"Başlangıç: Derslerim → {ders.Ad} → Bütünleme kartı → Yeni Sınav Girişi → {bicimAdi}");
        not.AppendLine();
        if (bicim == "AcikUclu")
        {
            not.AppendLine($"1. Sınıf Listesi : Dosya Ekle → OBIS_Sinif_Listesi_{dosyaKoku}.xlsx → İleri");
            not.AppendLine($"2. Soru Sayısı   : Soru sayısı {klasik.Count}, her soru {klasik[0].Puan:0} puan (toplam 100) → İleri");
            not.AppendLine($"3. Not Yükleme   : (İsterseniz önce 'Şablonu İndir' ile sistemin şablonunu gösterin)");
            not.AppendLine($"                   Dosya Seç → Notlar_{dosyaKoku}.xlsx (şablonun doldurulmuş hâli) → Notları Yükle → İleri");
            not.AppendLine("4. Not Düzenleme : notları gösterin → İleri");
            not.AppendLine("5. Öğrenme Çıktıları : her soru için bir çıktı hücresine tıklayın → Kaydet ve Analizi Gör");
            not.AppendLine();
            not.AppendLine($"Soru_Kagidi_{dosyaKoku}.docx: sınavın soru kâğıdı. İsterseniz 1. adımda 'Soru Dosyası'na yükleyin; 5. adımda");
            not.AppendLine("'Yapay Zekâ ile Öner' soru–çıktı eşleştirmesini bu dosyadan önerir (bir yapay zekâ isteği).");
        }
        else
        {
            not.AppendLine($"1. Dosya Yükleme : Optik form şablonu 'Standart Optik Form (varsayılan)' kalsın");
            not.AppendLine($"                   Optik Okuyucu Dosyası → Dosya Seç → Optik_{dosyaKoku}.txt");
            not.AppendLine($"                   Sınıf Listesi → Dosya Ekle → OBIS_Sinif_Listesi_{dosyaKoku}.xlsx → İleri");
            if (bicim == "Karma")
            {
                not.AppendLine($"2. Anahtar ve Klasik : Maksimum Puan {test.Sum(s => s.Puan):0}, Soru Sayısı {test.Count}");
                not.AppendLine("                   Kitapçık A → Optikten seç → (A Kitapçık) CEVAP ANAHTARI → Kaydet ve İleri");
                not.AppendLine($"                   Altta 'Klasik Sorular': Klasik soru sayısı {klasik.Count}, puanları {string.Join(" ve ", klasik.Select(k => k.Puan.ToString("0")))} (toplam 100) → Klasik Soruları Kaydet ve İleri");
                not.AppendLine("3. Veri Eşleştirme : 'Onay Bekleyen Eşleşmeler' → Tümünü Onayla → İleri");
                not.AppendLine($"4. Not Düzenleme : üstteki 'Klasik Soru Notları' kartı → Notları Yükle → Klasik_Notlar_{dosyaKoku}.xlsx → İleri");
            }
            else
            {
                not.AppendLine($"2. Cevap Anahtarı : Maksimum Puan 100, Soru Sayısı {test.Count}");
                not.AppendLine("                   Kitapçık A → Optikten seç → (A Kitapçık) CEVAP ANAHTARI → Kaydet ve İleri");
                not.AppendLine("3. Veri Eşleştirme : iki kâğıtta numara bilerek bir hane hatalı → 'Tümünü Onayla (2)' → İleri");
                not.AppendLine("4. Not Düzenleme : notları gösterin → İleri");
            }
            not.AppendLine("5. Öğrenme Çıktıları : her soru için bir çıktı hücresine tıklayın (ör. 1-4 ÖÇ1, 5-8 ÖÇ2 …) → Kaydet ve Analizi Gör");
            not.AppendLine();
            not.AppendLine($"Soru_Kagidi_{dosyaKoku}.docx: sınavın Word soru kâğıdı; sonundaki cevap anahtarı optikle aynıdır. İsterseniz 1. adımda");
            not.AppendLine("'Soru Dosyası'na yükleyin: 2. adımda 'Soru Dosyasından Ayrıştır' anahtarı yapay zekâyla önerir (bir yapay zekâ isteği).");
        }
        not.AppendLine();
        not.AppendLine("Sınav bir kez girildikten sonra aynı bütünleme için yeniden 'Yeni Sınav Girişi' yapılamaz. Prova ettiyseniz sunumdan önce");
        not.AppendLine("bütünleme → Sınavı Düzenle → 4. adım → Sınavı Sil, ardından Çöp Kutusu → Kalıcı Sil ile kaldırın.");
        File.WriteAllText(Path.Combine(klasor, "OKU_BENI - Adimlar.txt"), not.ToString(), new UTF8Encoding(true));
        Log($"{klasorAdi}: {dersKodu} {ders.Ad} – {ogrenciler.Count} öğrenci, {girenler.Count} giren, {test.Count} test + {klasik.Count} klasik soru");
    }
}

static void WordYaz(string yol, List<(string Metin, bool Kalin)> satirlar)
{
    using var belge = WordprocessingDocument.Create(yol, DocumentFormat.OpenXml.WordprocessingDocumentType.Document);
    var ana = belge.AddMainDocumentPart();
    var govde = new W.Body();
    foreach (var (metin, kalin) in satirlar)
    {
        var ozellik = new W.RunProperties(new W.RunFonts { Ascii = "Calibri", HighAnsi = "Calibri" }, new W.FontSize { Val = kalin ? "24" : "22" });
        if (kalin) ozellik.Append(new W.Bold());
        govde.Append(new W.Paragraph(new W.Run(ozellik, new W.Text(metin) { Space = DocumentFormat.OpenXml.SpaceProcessingModeValues.Preserve })));
    }
    ana.Document = new W.Document(govde);
    ana.Document.Save();
}

// Canlı deneme sınavlarının soruları: (metin, puan, şıklar – ilki doğru cevap; klasik soruda null)
static List<(string Metin, decimal Puan, string[]? Secenekler)> CanliSorular(string dersKodu) => dersKodu switch
{
    "3301751" =>
    [
        ("Yazılım geliştirme yaşam döngüsünde gereksinimlerin toplandığı aşama hangisidir?", 5, ["Analiz", "Bakım", "Test", "Dağıtım", "Kodlama"]),
        ("Sürüm kontrol sistemlerinde değişikliklerin kalıcı olarak kaydedilmesine ne ad verilir?", 5, ["Commit", "Merge", "Clone", "Fork", "Revert"]),
        ("Bir mühendislik probleminin kapsamını ve kısıtlarını yazılı olarak tanımlayan belge hangisidir?", 5, ["Gereksinim analizi belgesi", "Kullanıcı kılavuzu", "Test raporu", "Sürüm notu", "Lisans sözleşmesi"]),
        ("Çevik (Agile) yazılım geliştirmede kısa ve sabit süreli geliştirme döngüsüne ne ad verilir?", 5, ["Sprint", "Milestone", "Baseline", "Release", "Backlog"]),
        ("İlişkisel veritabanlarında bir tablodaki her satırı benzersiz biçimde tanımlayan alan hangisidir?", 5, ["Birincil anahtar", "Yabancı anahtar", "İndeks", "Görünüm", "Tetikleyici"]),
        ("Web uygulamalarında istemci ile sunucu arasındaki veri alışverişinde yaygın kullanılan hafif veri biçimi hangisidir?", 5, ["JSON", "BMP", "MP3", "EXE", "ISO"]),
        ("Bir yazılımın en küçük birimlerinin tek tek sınandığı test türü hangisidir?", 5, ["Birim testi", "Kabul testi", "Yük testi", "Sistem testi", "Alfa testi"]),
        ("Mühendislik projelerinde iş paketlerini ve sürelerini zaman çizelgesi üzerinde gösteren diyagram hangisidir?", 5, ["Gantt şeması", "ER diyagramı", "Durum diyagramı", "Histogram", "Pasta grafiği"]),
        ("Bir projenin uygulanabilirliğinin teknik, ekonomik ve zaman açısından incelendiği çalışmaya ne denir?", 5, ["Fizibilite analizi", "Kod gözden geçirme", "Regresyon testi", "Refaktör", "Dağıtım planı"]),
        ("Nesne yönelimli tasarımda bir sınıfın iç verisini dış erişime kapatıp yöntemlerle sunmasına ne denir?", 5, ["Kapsülleme", "Kalıtım", "Çok biçimlilik", "Soyutlama", "Aşırı yükleme"]),
        ("Mühendislik etiğinde başkasına ait bir çalışmayı kaynak göstermeden kullanmaya ne ad verilir?", 5, ["İntihal", "Atıf", "Lisanslama", "Alıntı", "Patent"]),
        ("Bulut bilişimde altyapının (sunucu, depolama, ağ) hizmet olarak sunulduğu model hangisidir?", 5, ["IaaS", "SaaS", "PaaS", "FaaS", "DaaS"]),
        ("Bir sistemin aynı anda çok sayıda kullanıcı altında nasıl davrandığını ölçen test türü hangisidir?", 5, ["Yük testi", "Birim testi", "Kullanılabilirlik testi", "Statik analiz", "Smoke testi"]),
        ("Gömülü sistemlerde algılayıcıdan gelen analog sinyali sayısala çeviren birim hangisidir?", 5, ["ADC", "DAC", "PWM", "UART", "GPIO"]),
        ("Teknik raporda yapılan çalışmanın amacını, yöntemini ve sonuçlarını kısaca özetleyen bölüm hangisidir?", 5, ["Özet", "Kaynakça", "Ekler", "İçindekiler", "Teşekkür"]),
        ("Takım çalışmasında görevlerin durumunu sütunlar hâlinde (yapılacak, yapılıyor, bitti) izleyen yöntem hangisidir?", 5, ["Kanban panosu", "Akış şeması", "Karar tablosu", "UML sınıf diyagramı", "PERT ağı"]),
        ("Bir yazılım hatasının kaydedilip izlendiği sistemlere genel olarak ne ad verilir?", 5, ["Hata takip sistemi", "Derleyici", "Yorumlayıcı", "Paket yöneticisi", "Hata ayıklayıcı"]),
        ("Kullanıcı arayüzü tasarımında ürünün erken ve etkileşimli bir ön modeline ne denir?", 5, ["Prototip", "Sürüm adayı", "Yama", "Arşiv", "Kaynak kod"]),
        ("Sürekli entegrasyonda (CI) her kod değişikliğinden sonra otomatik olarak yapılan işlem hangisidir?", 5, ["Derleme ve testlerin çalıştırılması", "Sunucunun kapatılması", "Veritabanının silinmesi", "Lisans yenilenmesi", "Kullanıcı hesaplarının açılması"]),
        ("Bir mühendislik tasarımında maliyet, güvenlik ve standartlar gibi sınırlamalara ne ad verilir?", 5, ["Gerçekçi kısıtlar", "İşlevsel gereksinimler", "Kullanıcı hikâyeleri", "Kabul ölçütleri", "Tasarım desenleri"]),
    ],
    "3301753" =>
    [
        ("Veri biliminde ham verinin analize hazır hâle getirilmesi sürecine ne ad verilir?", 4, ["Veri ön işleme", "Veri görselleştirme", "Model dağıtımı", "Hiperparametre ayarı", "Veri ambarlama"]),
        ("Bir veri kümesinde merkezi eğilimi aykırı değerlerden en az etkilenerek gösteren ölçü hangisidir?", 4, ["Medyan", "Aritmetik ortalama", "Varyans", "Açıklık", "Standart sapma"]),
        ("Pandas kütüphanesinde iki boyutlu, satır ve sütun etiketli veri yapısı hangisidir?", 4, ["DataFrame", "Series", "ndarray", "Tensor", "Dictionary"]),
        ("Eksik değerlerin sütunun ortalamasıyla doldurulmasına ne ad verilir?", 4, ["Ortalama ile atama (imputation)", "Normalizasyon", "Örnekleme", "Kodlama", "Ayrıklaştırma"]),
        ("Kategorik bir değişkeni her kategori için ayrı 0/1 sütunlarına dönüştüren yöntem hangisidir?", 4, ["One-hot kodlama", "Min-max ölçekleme", "Etiket yumuşatma", "PCA", "Z-skoru"]),
        ("Gözetimli öğrenmede çıktısı sürekli bir sayı olan problem türü hangisidir?", 4, ["Regresyon", "Sınıflandırma", "Kümeleme", "Birliktelik kuralı", "Boyut indirgeme"]),
        ("K-ortalamalar (k-means) algoritması hangi öğrenme türüne örnektir?", 4, ["Gözetimsiz öğrenme", "Gözetimli öğrenme", "Pekiştirmeli öğrenme", "Yarı gözetimli öğrenme", "Transfer öğrenme"]),
        ("Modelin eğitim verisinde çok başarılı, yeni veride başarısız olmasına ne ad verilir?", 4, ["Aşırı öğrenme (overfitting)", "Eksik öğrenme", "Düzenlileştirme", "Erken durdurma", "Çapraz doğrulama"]),
        ("Veri kümesini k parçaya bölüp her parçayı sırayla test kümesi olarak kullanan yöntem hangisidir?", 4, ["k-katlı çapraz doğrulama", "Bootstrap", "Holdout", "Grid search", "Bagging"]),
        ("Doğru pozitiflerin, pozitif tahmin edilen örneklerin tamamına oranı hangi metriktir?", 4, ["Kesinlik (precision)", "Duyarlılık (recall)", "Doğruluk (accuracy)", "F1-skoru", "Özgüllük"]),
        ("İki sayısal değişken arasındaki doğrusal ilişkinin yönünü ve gücünü gösteren katsayı hangisidir?", 4, ["Pearson korelasyon katsayısı", "Varyans", "Entropi", "Gini indeksi", "Kappa"]),
        ("Temel bileşenler analizi (PCA) hangi amaçla kullanılır?", 4, ["Boyut indirgeme", "Sınıflandırma", "Veri temizleme", "Eksik değer doldurma", "Zaman serisi tahmini"]),
        ("Karar ağaçlarında düğüm bölmesi için kullanılan saflık ölçülerinden biri hangisidir?", 4, ["Gini indeksi", "R-kare", "Ortalama mutlak hata", "Ölçekleme katsayısı", "Öğrenme oranı"]),
        ("Birden çok karar ağacının oylamasıyla tahmin yapan topluluk yöntemi hangisidir?", 4, ["Rastgele orman (random forest)", "Lojistik regresyon", "k-en yakın komşu", "Naive Bayes", "Destek vektör makinesi"]),
        ("Özellikleri 0–1 aralığına dönüştüren ölçekleme yöntemi hangisidir?", 4, ["Min-max normalizasyonu", "Z-skoru standardizasyonu", "Logaritmik dönüşüm", "One-hot kodlama", "Binning"]),
        ("Kutu grafiği (box plot) en çok hangi bilgiyi göstermek için kullanılır?", 4, ["Dağılım ve aykırı değerler", "Zaman içindeki eğilim", "Kategori oranları", "Coğrafi dağılım", "Ağ ilişkileri"]),
        ("Lojistik regresyonun çıktısı neyi ifade eder?", 4, ["Bir sınıfa ait olma olasılığını", "Sürekli bir tahmin değerini", "Küme numarasını", "Hata kareleri toplamını", "Özellik önem sırasını"]),
        ("Dengesiz veri kümelerinde azınlık sınıfı için sentetik örnek üreten yöntem hangisidir?", 4, ["SMOTE", "PCA", "Dropout", "Batch normalization", "Grid search"]),
        ("Python'da veri görselleştirme için yaygın kullanılan kütüphane hangisidir?", 4, ["Matplotlib", "NumPy", "Requests", "Flask", "Pytest"]),
        ("Karışıklık matrisinde pozitif olduğu hâlde negatif tahmin edilen örneklere ne denir?", 4, ["Yanlış negatif", "Yanlış pozitif", "Doğru pozitif", "Doğru negatif", "Destek"]),
        ("Bir e-ticaret sitesinin müşteri verisinde eksik ve aykırı değerler bulunmaktadır. Bu veriyi modellemeye hazırlamak için izleyeceğiniz adımları gerekçeleriyle açıklayınız.", 10, null),
        ("Doğruluk (accuracy) metriğinin bir sınıflandırma modelini değerlendirmede yetersiz kaldığı bir durumu örnekle açıklayınız; bu durumda hangi metrikleri kullanırsınız?", 10, null),
    ],
    "3301573" =>
    [
        ("Doğal dil işlemede metin ön işleme adımlarını (tokenizasyon, durak sözcüklerin çıkarılması, kök ve gövde bulma) Türkçe bir örnek cümle üzerinde açıklayınız.", 20, null),
        ("Türkçenin eklemeli yapısı doğal dil işleme uygulamalarında hangi güçlüklere yol açar? Morfolojik analizin bu güçlükleri gidermedeki rolünü tartışınız.", 20, null),
        ("TF-IDF yöntemini tanımlayınız; bir belge koleksiyonunda bir sözcüğün TF-IDF değerinin nasıl hesaplandığını formülüyle gösteriniz.", 20, null),
        ("Kelime gömmeleri (word2vec vb.) ile kelime torbası (bag-of-words) gösterimini karşılaştırınız; anlamsal benzerliğin nasıl yakalandığını açıklayınız.", 20, null),
        ("Bir duygu analizi sistemi tasarlayınız: veri toplama, etiketleme, öznitelik çıkarma, model seçimi ve değerlendirme adımlarını açıklayınız.", 20, null),
    ],
    _ => throw new ArgumentException($"{dersKodu} için canlı deneme soruları tanımlı değil."),
};

async Task BilesenNotlariAsync(HttpClient c, DersCalismasi ders)
{
    var plan = (await c.Al($"/api/dersler/{ders.Id}/degerlendirme-plani"))!;
    foreach (var b in plan["bilesenler"]!.AsArray().Where(b => !b!["sinavBileseni"]!.GetValue<bool>()))
    {
        var tur = b!["tur"]!.GetValue<string>();
        var notlar = ders.Ogrenciler.Select(o =>
        {
            var p = Sigmoid(1.3 * (o.Yetenek + 0.6 - ders.Zorluk) + Normal(r, 0, 0.6)) * 100;
            if (tur == "Uygulama") p = Math.Min(100, p + 15); // devam/katılım
            return new { ogrenciNo = o.No, adSoyad = Isimler.Buyuk(o.AdSoyad), puan = (decimal?)Math.Round((decimal)p) };
        }).ToList();
        await c.Gonder(HttpMethod.Put, $"/api/dersler/{ders.Id}/degerlendirme-plani/{b["id"]}/notlar", new { notlar });
    }
}

SinavBicimi Bicim(string kod, string tur)
{
    var kisa = kod[^3..];
    string[] coktan = ["153", "154", "155", "157", "253", "254", "255", "257", "352", "553", "752", "554", "669", "467", "468"];
    string[] karma = ["351", "354", "552", "256", "452", "454", "651", "753", "456"];
    if (coktan.Contains(kisa))
    {
        var servis = kisa is "153" or "154" or "155" or "157" or "253" or "254" or "255" or "257";
        return new("CoktanSecmeli", servis ? 20 : 25, servis ? 2 : 1, 100m, []);
    }
    if (karma.Contains(kisa)) return new("Karma", 15, 1, 60m, [20m, 20m]);
    if (kisa == "751") return new("AcikUclu", 0, 0, 0, [20m, 30m, 30m, 20m]); // proje: tanım, tasarım, gerçekleştirme, rapor ve sunum
    var n = 4 + Math.Abs(kod.GetHashCode() % 3) + (tur == "final" ? 1 : 0);
    n = Math.Clamp(5 + (int.Parse(kisa) % 3) + (tur == "final" ? 1 : 0), 4, 8);
    var puanlar = Enumerable.Repeat(Math.Floor(100m / n), n).ToList();
    puanlar[^1] += 100 - puanlar.Sum();
    return new("AcikUclu", 0, 0, 0, puanlar);
}

double Zorluk(string kod)
{
    var kisa = kod[^3..];
    var zor = kisa is "151" or "158" or "251" or "258" or "451" or "356" or "357" or "652" or "353" or "453" or "152" or "252" ? 0.45 : 0;
    var kolay = kisa is "153" or "154" or "155" or "157" or "253" or "254" or "255" or "257" or "786" or "788" or "467" or "468" ? -0.6 : 0;
    return zor + kolay + (int.Parse(kod[^2..]) % 7 - 3) * 0.08;
}

TestSinavi TestSinavi(int soru, int kitapcik, double zorluk, bool problemli)
{
    var sorular = new List<Soru>();
    for (var i = 1; i <= soru; i++)
    {
        var dogru = "ABCDE"[r.Next(5)];
        var celdirici = "ABCDE".Where(c => c != dogru).ElementAt(r.Next(4));
        var z = Normal(r, -0.6 + zorluk + i * 0.04, 0.7);
        sorular.Add(new Soru(i, dogru, z, celdirici, 0.35 + r.NextDouble() * 0.3));
    }
    if (problemli) // öğrencilerin çoğunun aynı yanlış şıkka yöneldiği soru (analizde cevap anahtarı uyarısı)
    {
        var i = r.Next(soru / 2, soru);
        sorular[i] = sorular[i] with { Zorluk = 2.6, CeldiriciEgilimi = 0.9 };
    }
    var bdenAya = kitapcik == 2 ? Enumerable.Range(1, soru).OrderBy(_ => r.Next()).ToArray() : Enumerable.Range(1, soru).ToArray();
    return new TestSinavi(sorular, bdenAya, kitapcik);
}

byte[] Optik(TestSinavi t, List<Ogrenci> girenler, char turKodu, double yetenekFarki, double dersZorlugu)
{
    var sb = new StringBuilder();
    var kitapciklar = t.Kitapcik == 2 ? new[] { 'A', 'B' } : ['A'];
    foreach (var k in kitapciklar)
        sb.Append(Satir("000000000", turKodu, "CEVAP ANAHTARI", k, new string(Enumerable.Range(1, t.Sorular.Count).Select(i => t.Dogru(k, i)).ToArray())));
    foreach (var o in girenler)
    {
        var k = kitapciklar[r.Next(kitapciklar.Length)];
        var cevap = new char[t.Sorular.Count];
        for (var i = 1; i <= t.Sorular.Count; i++)
        {
            var soru = t.Sorular[(k == 'B' ? t.BdenAya[i - 1] : i) - 1];
            var pDogru = Sigmoid(1.6 * (o.Yetenek + yetenekFarki - soru.Zorluk));
            var pBos = Math.Clamp(0.02 + 0.1 * (1 - pDogru), 0, 0.2);
            var x = r.NextDouble();
            cevap[i - 1] = x < pDogru ? soru.Dogru : x < pDogru + pBos ? ' '
                : r.NextDouble() < soru.CeldiriciEgilimi ? soru.GucluCeldirici : "ABCDE".Where(h => h != soru.Dogru).ElementAt(r.Next(4));
            if (cevap[i - 1] != ' ' && r.NextDouble() < 0.004) cevap[i - 1] = '*';
        }
        sb.Append(Satir(o.No, turKodu, Isimler.Buyuk(o.AdSoyad), k, new string(cevap)));
    }
    return Encoding.GetEncoding(1254).GetBytes(sb.ToString());

    static string Satir(string no, char tur, string adSoyad, char kitapcik, string cevaplar) =>
        no.PadRight(9)[..9] + tur + adSoyad.PadRight(21)[..21] + kitapcik + cevaplar + "\r\n";
}

byte[] KlasikNotlar(DersCalismasi ders, List<Ogrenci> liste, List<Ogrenci> girenler, List<decimal> puanlar, int ilkSoru, double yetenekFarki, string tur)
{
    using var wb = new XLWorkbook();
    var ws = wb.AddWorksheet("Notlar");
    ws.Cell(1, 1).Value = "OGRENCINO";
    ws.Cell(1, 2).Value = "ADSOYAD";
    for (var i = 0; i < puanlar.Count; i++) ws.Cell(1, i + 3).Value = $"S{ilkSoru + i}";
    // Soru zorlukları: birkaç soru belirgin zor, bazıları kolay (çıktı başarısında farklılık oluşur)
    var zorluklar = puanlar.Select((_, i) => Normal(r, ders.Zorluk + (tur == "final" ? 0.15 : 0) + (i % 3 - 1) * 0.35, 0.35)).ToArray();
    var satir = 2;
    var girenNo = girenler.Select(g => g.No).ToHashSet();
    foreach (var o in liste)
    {
        ws.Cell(satir, 1).Value = o.No;
        ws.Cell(satir, 1).Style.NumberFormat.Format = "@";
        ws.Cell(satir, 2).Value = Isimler.Buyuk(o.AdSoyad);
        if (girenNo.Contains(o.No))
            for (var i = 0; i < puanlar.Count; i++)
            {
                var oran = Sigmoid(1.5 * (o.Yetenek + yetenekFarki + 0.2 - zorluklar[i]) + Normal(r, 0, 0.45));
                ws.Cell(satir, i + 3).Value = Math.Round((decimal)oran * puanlar[i] * 2, MidpointRounding.AwayFromZero) / 2;
            }
        satir++;
    }
    using var ms = new MemoryStream();
    wb.SaveAs(ms);
    return ms.ToArray();
}

byte[] SinifListesi(DersCalismasi ders, List<Ogrenci> liste, string tur)
{
    using var wb = new XLWorkbook();
    var ws = wb.AddWorksheet("Sınıf Listesi");
    ws.Cell("A1").Value = "T.C. SELÇUK ÜNİVERSİTESİ";
    ws.Cell("A2").Value = "ÖĞRENCİ BİLGİ SİSTEMİ - DERS SINIF LİSTESİ";
    string[,] bilgi =
    {
        { "Birim", "Teknoloji Fakültesi / Bilgisayar Mühendisliği" }, { "Ders", $"{ders.Kod} - {Isimler.Buyuk(ders.Ad)}" },
        { "Akademik Yıl / Dönem", $"{ders.Yil} / {(ders.Donem == "Guz" ? "GÜZ" : "BAHAR")}" }, { "Öğretim Elemanı", ders.Sorumlu },
        { "Şube", "1 - Normal Öğretim" }, { "Sınav", tur == "butunleme" ? "Bütünleme" : "Vize / Final" },
    };
    for (var i = 0; i < bilgi.GetLength(0); i++) { ws.Cell(4 + i, 1).Value = bilgi[i, 0]; ws.Cell(4 + i, 2).Value = bilgi[i, 1]; }
    var bs = 4 + bilgi.GetLength(0) + 1;
    string[] basliklar = ["Sıra No", "Öğrenci No", "Adı", "Soyadı", "Sınıf", "Durum"];
    for (var c = 0; c < basliklar.Length; c++) ws.Cell(bs, c + 1).Value = basliklar[c];
    for (var i = 0; i < liste.Count; i++)
    {
        var o = liste[i];
        ws.Cell(bs + 1 + i, 1).Value = i + 1;
        ws.Cell(bs + 1 + i, 2).Value = o.No;
        ws.Cell(bs + 1 + i, 2).Style.NumberFormat.Format = "@";
        ws.Cell(bs + 1 + i, 3).Value = Isimler.Buyuk(o.Ad);
        ws.Cell(bs + 1 + i, 4).Value = Isimler.Buyuk(o.Soyad);
        ws.Cell(bs + 1 + i, 5).Value = (ders.Yariyil + 1) / 2;
        ws.Cell(bs + 1 + i, 6).Value = "Kayıtlı";
    }
    using var ms = new MemoryStream();
    wb.SaveAs(ms);
    return ms.ToArray();
}

byte[] BolognaExcel(List<JsonNode> dersler, int pcSayisi)
{
    using var wb = new XLWorkbook();
    var ds = wb.AddWorksheet("Dersler");
    string[] b = ["Ders Kodu", "Ders Adı", "Yarıyıl", "Teorik", "Uygulama", "Kredi", "AKTS", "Tür (Zorunlu/Seçmeli)"];
    for (var i = 0; i < b.Length; i++) ds.Cell(1, i + 1).Value = b[i];
    var cs = wb.AddWorksheet("Öğrenme Çıktıları");
    cs.Cell(1, 1).Value = "Ders Kodu"; cs.Cell(1, 2).Value = "ÖÇ No"; cs.Cell(1, 3).Value = "Öğrenme Çıktısı";
    for (var j = 1; j <= pcSayisi; j++) cs.Cell(1, 3 + j).Value = $"PÇ{j}";
    int s = 2, c = 2;
    foreach (var d in dersler)
    {
        var t = d["teorik"]!.GetValue<int>(); var u = d["uygulama"]!.GetValue<int>();
        ds.Cell(s, 1).Value = d["kod"]!.GetValue<string>(); ds.Cell(s, 2).Value = d["ad"]!.GetValue<string>();
        ds.Cell(s, 3).Value = d["yariyil"]!.GetValue<int>(); ds.Cell(s, 4).Value = t; ds.Cell(s, 5).Value = u;
        ds.Cell(s, 6).Value = t + u / 2m; ds.Cell(s, 7).Value = d["akts"]!.GetValue<int>();
        ds.Cell(s, 8).Value = d["secmeli"]!.GetValue<bool>() ? "Seçmeli" : "Zorunlu";
        s++;
        var ocler = d["ocler"]!.AsArray().Select(x => x!.GetValue<string>()).ToList();
        var katki = d["katki"]!.AsArray().Select(x => x!.AsArray().Select(y => y!.GetValue<int>()).ToList()).ToList();
        for (var i = 0; i < ocler.Count; i++)
        {
            cs.Cell(c, 1).Value = d["kod"]!.GetValue<string>(); cs.Cell(c, 2).Value = i + 1;
            cs.Cell(c, 3).Value = ocler[i].Length > 500 ? ocler[i][..497] + "…" : ocler[i];
            // Bologna matrisinde ilişki işaretlidir (düzey yok): ilk ilişkili PÇ 4 (yüksek), diğerleri 3 (orta)
            if (i < katki.Count) for (var k = 0; k < katki[i].Count; k++) cs.Cell(c, 3 + katki[i][k]).Value = k == 0 ? 4 : 3;
            c++;
        }
    }
    using var ms = new MemoryStream();
    wb.SaveAs(ms);
    return ms.ToArray();
}

static string BilesenAdi(string tur, string kod) => tur switch
{
    "Vize" => "Ara Sınav", "Final" => "Final", "Laboratuvar" => "Laboratuvar Uygulamaları", "Odev" => "Ödevler", "Proje" => "Proje",
    "Sunum" => "Sunum ve Seminer", "Uygulama" => kod.EndsWith("778") ? "Devam ve Katılım" : "Uygulama", "KisaSinav" => "Kısa Sınav", _ => tur,
};

static bool Duyussal(string metin) =>
    new[] { "benimser", "değer ver", "önemini", "farkında", "gönüllü", "sorumluluk al", "gözetir", "ısrarcı", "istekli", "duyarlı", "takdir eder", "kabul eder" }
        .Any(k => metin.Contains(k, StringComparison.OrdinalIgnoreCase));

static ByteArrayContent Dosya(byte[] b, string ad)
{
    var c = new ByteArrayContent(b);
    c.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
    return c;
}

static string SifreUret()
{
    const string harf = "abcdefghijkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ", rakam = "23456789", isaret = "-!#*";
    string Sec(string k, int n) => new(Enumerable.Range(0, n).Select(_ => k[RandomNumberGenerator.GetInt32(k.Length)]).ToArray());
    return $"{Sec(harf, 4)}{Sec(isaret, 1)}{Sec(rakam, 3)}{Sec(harf, 4)}{Sec(rakam, 2)}";
}

void YazHesaplar()
{
    Directory.CreateDirectory(Path.GetDirectoryName(hesapDosyasi)!);
    var sb = new StringBuilder("# SDS yerel hesaplar (git'e eklenmez)\n\nGerçek kadro ve unvanlar; şifreler bu kurulum için rastgele üretilmiştir.\n\n");
    sb.Append("| Ad Soyad | Rol | E-posta | Şifre |\n|---|---|---|---|\n");
    sb.Append($"| Sistem Yöneticisi | Sistem Yöneticisi | {adminEposta} | {adminSifre} |\n");
    foreach (var p in personel)
    {
        var e = p["eposta"]!.GetValue<string>();
        var rol = p["rol"]!.GetValue<string>() switch { "Dekanlik" => "Dekanlık", "BolumBaskani" => "Bölüm Başkanı", _ => "Öğretim Elemanı" };
        var gorev = p["gorev"]!.GetValue<string>();
        sb.Append($"| {adlar[e]} | {rol}{(gorev.Length > 0 ? $" ({gorev})" : "")} | {e} | {sifreler[e]} |\n");
    }
    File.WriteAllText(hesapDosyasi, sb.ToString(), new UTF8Encoding(true));
}

static void Log(string m) => Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {m}");
static double Normal(Random r, double ort, double ss) => ort + ss * Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());
static double Sigmoid(double x) => 1 / (1 + Math.Exp(-x));

static string KokKlasor()
{
    var d = new DirectoryInfo(AppContext.BaseDirectory);
    while (d is not null && !File.Exists(Path.Combine(d.FullName, "Sds.sln"))) d = d.Parent;
    return d?.FullName ?? Directory.GetCurrentDirectory();
}

partial class Program
{
    static readonly CultureInfo Tr = new("tr-TR");
    static readonly string[] Onlemler =
    [
        "Bu çıktıya ait konulara haftalık ders planında ek bir uygulama saati ayrılacak, örnek soru çözümü artırılacak.",
        "İlgili konularda laboratuvar föyleri güncellenecek ve her hafta kısa uygulama ödevleri verilecek.",
        "Konu anlatımı somut örnek ve vaka çalışmalarıyla desteklenecek; dönem ortasında tekrar oturumu yapılacak.",
        "Çıktıyı ölçen sorular yeniden gözden geçirilecek; derste proje tabanlı küçük grup çalışmaları eklenecek.",
        "Öğrencilere ek çalışma materyali ve çözümlü soru bankası sağlanacak; ofis saatleri artırılacak.",
    ];
}

record Ogrenci(string No, string Ad, string Soyad, double Yetenek) { public string AdSoyad => $"{Ad} {Soyad}"; }
record Soru(int No, char Dogru, double Zorluk, char GucluCeldirici, double CeldiriciEgilimi);
record TestSinavi(List<Soru> Sorular, int[] BdenAya, int Kitapcik)
{
    public char Dogru(char k, int i) => Sorular[(k == 'B' ? BdenAya[i - 1] : i) - 1].Dogru;
}
record SinavBicimi(string Tur, int TestSoru, int Kitapcik, decimal TestPuan, List<decimal> KlasikPuanlar);
record DersCalismasi(JsonNode Veri, int Id, string Yil, string Donem, List<Ogrenci> Ogrenciler, string Sorumlu, double Zorluk)
{
    public string Kod => Veri["kod"]!.GetValue<string>();
    public string Ad => Veri["ad"]!.GetValue<string>();
    public int Yariyil => Veri["yariyil"]!.GetValue<int>();
}

sealed class Api(string taban)
{
    public bool SonGirisSifreDegistirmeli { get; private set; }

    public async Task<HttpClient> GirisAsync(string eposta, string sifre)
    {
        var c = new HttpClient { BaseAddress = new Uri(taban), Timeout = TimeSpan.FromMinutes(5) };
        var y = await c.PostAsJsonAsync("/api/auth/giris", new { eposta, sifre });
        var n = await Yanit.OkuAsync(y, $"giriş {eposta}");
        SonGirisSifreDegistirmeli = n!["kullanici"]?["sifreDegistirmeli"]?.GetValue<bool>() == true;
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", n!["token"]!.GetValue<string>());
        return c;
    }
}

static class Yanit
{
    public static async Task<JsonNode?> OkuAsync(HttpResponseMessage y, string ne)
    {
        var s = await y.Content.ReadAsStringAsync();
        if (!y.IsSuccessStatusCode) throw new InvalidOperationException($"{ne}: {(int)y.StatusCode} {s}");
        return s.Length == 0 ? null : JsonNode.Parse(s);
    }

    public static async Task<JsonNode?> Al(this HttpClient c, string yol) => await OkuAsync(await c.GetAsync(yol), $"GET {yol}");

    public static async Task<JsonNode?> Gonder(this HttpClient c, HttpMethod m, string yol, object? govde)
    {
        using var istek = new HttpRequestMessage(m, yol) { Content = govde is null ? null : JsonContent.Create(govde) };
        return await OkuAsync(await c.SendAsync(istek), $"{m} {yol}");
    }

    public static async Task<JsonNode?> Form(this HttpClient c, string yol, MultipartFormDataContent f) => await OkuAsync(await c.PostAsync(yol, f), $"POST {yol}");
}
