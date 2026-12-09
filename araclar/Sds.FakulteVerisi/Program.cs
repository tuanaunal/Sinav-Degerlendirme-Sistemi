using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ClosedXML.Excel;
using Sds.OrnekVeri;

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

// Sunumda canlı denenecek bütünleme sınavının dosyaları. Öğrenciler dersin dönem sonucunda başarısız veya şartlı geçen
// öğrencileridir (bütünleme hakkı olanlar); optik dosyasında cevap anahtarı satırı bulunur, iki kâğıtta öğrenci numarası
// bilerek bir hane hatalı kodlanmıştır (veri eşleştirme adımında sistemin önerisi gösterilir).
//   dotnet run --project araclar/Sds.FakulteVerisi -- --canli-deneme [--ders 3301751] [--cikti <klasör>]
async Task CanliDenemeAsync()
{
    var dersKodu = Arg("--ders") ?? "3301751";
    var yil = Arg("--yil") ?? "2026-2027";
    var cikti = Arg("--cikti") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "SDS Canlı Deneme");
    var soruSayisi = int.Parse(Arg("--soru") ?? "20");

    // Dersin sorumlusu hesaplar dosyasından bulunur
    var hesaplar = File.ReadAllLines(hesapDosyasi).Where(l => l.StartsWith("| ") && l.Contains('@'))
        .Select(l => l.Split('|').Select(x => x.Trim()).ToArray()).ToDictionary(x => x[3], x => (Ad: x[1], Sifre: x[4]), StringComparer.OrdinalIgnoreCase);
    var dersVerisi = veri["donemler"]!.AsArray().SelectMany(d => d!["dersler"]!.AsArray()).First(d => d!["kod"]!.GetValue<string>() == dersKodu)!;
    var sorumluEposta = Arg("--egitmen") ?? dersVerisi["sorumlu"]!.GetValue<string>();
    var c = await api.GirisAsync(sorumluEposta, Arg("--sifre") ?? hesaplar[sorumluEposta].Sifre);

    var dersler = (await c.Al($"/api/dersler?akademikYil={yil}"))!.AsArray();
    var dersId = dersler.First(d => d!["kod"]!.GetValue<string>() == dersKodu)!["id"]!.GetValue<int>();
    var donem = (await c.Al($"/api/dersler/{dersId}/donem"))!;
    var hakli = donem["ogrenciler"]!.AsArray().Select(o => o!)
        .Where(o => o["durum"]!.GetValue<string>() is "Başarısız" or "Şartlı Geçer").ToList();
    if (hakli.Count == 0) throw new InvalidOperationException($"{dersKodu} dersinde bütünleme hakkı olan öğrenci yok.");
    var ogrenciler = hakli.Select(o =>
    {
        var adSoyad = o["adSoyad"]!.GetValue<string>();
        var bosluk = adSoyad.LastIndexOf(' ');
        var puan = o["agirlikli"] is JsonValue v ? (double)v.GetValue<decimal>() : 20;
        return new Ogrenci(o["ogrenciNo"]!.GetValue<string>(), adSoyad[..bosluk], adSoyad[(bosluk + 1)..], (puan - 50) / 30);
    }).OrderBy(o => o.No).ToList();

    var ders = new DersCalismasi(dersVerisi, dersId, yil, donem["donem"]?.GetValue<string>() ?? "Guz", ogrenciler, hesaplar[sorumluEposta].Ad, 0);
    var test = TestSinavi(soruSayisi, 1, -0.2, problemli: false);
    var girenler = ogrenciler.Where(_ => r.NextDouble() >= 0.15).ToList();
    var optik = Encoding.GetEncoding(1254).GetString(Optik(test, girenler, '3', 0.6, 0)).Split("\r\n", StringSplitOptions.RemoveEmptyEntries).ToList();
    // İki kâğıtta öğrenci numarasının bir hanesi yanlış kodlanır (satır 0 cevap anahtarıdır)
    foreach (var i in new[] { 2, Math.Max(3, optik.Count / 2) }.Where(i => i < optik.Count))
    {
        var satir = optik[i].ToCharArray();
        // Listedeki başka bir öğrencinin numarasına denk gelmeyecek bir hane seçilir
        do satir[7] = satir[7] == '9' ? '0' : (char)(satir[7] + 1);
        while (ogrenciler.Any(o => o.No == new string(satir, 0, 9)));
        optik[i] = new string(satir);
    }

    Directory.CreateDirectory(cikti);
    var listeYolu = Path.Combine(cikti, $"OBIS_Sinif_Listesi_{dersKodu}_Butunleme.xlsx");
    var optikYolu = Path.Combine(cikti, $"Optik_{dersKodu}_Butunleme.txt");
    File.WriteAllBytes(listeYolu, SinifListesi(ders, ogrenciler, "butunleme"));
    File.WriteAllBytes(optikYolu, Encoding.GetEncoding(1254).GetBytes(string.Join("\r\n", optik) + "\r\n"));
    Log($"{dersKodu} {ders.Ad}: bütünleme hakkı olan {ogrenciler.Count} öğrenci, sınava giren {girenler.Count}, {soruSayisi} soru");
    Log($"Sınıf listesi: {listeYolu}");
    Log($"Optik dosyası: {optikYolu}");
}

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
