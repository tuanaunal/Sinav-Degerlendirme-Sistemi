using Microsoft.EntityFrameworkCore;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Tests;

public class VeriModeliTestleri
{
    [Fact]
    public void GeciciSifre_RastgeleVeSifreKuralinaUygun()
    {
        var sifreler = Enumerable.Range(0, 500).Select(_ => GeciciSifre.Uret()).ToList();

        Assert.Equal(sifreler.Count, sifreler.Distinct().Count()); // tahmin edilemez: tekrar yok
        Assert.All(sifreler, s =>
        {
            Assert.Equal(GeciciSifre.Uzunluk, s.Length);
            Assert.Null(SifreKurali.Dogrula(s));
            Assert.Contains(s, char.IsUpper);
            Assert.Contains(s, char.IsLower);
            Assert.DoesNotContain(s, c => "0O1lI".Contains(c)); // karışabilecek karakterler yok
        });
    }

    [Fact]
    public void DuzeltilmisPuan_ManuelPuanVarsaHamPuaninYerineGecer()
    {
        var sonuc = new SinavSonucu { HamPuan = 40, ManuelPuan = 48 };
        sonuc.Eklemeler.Add(new PuanEklemesi { Tur = PuanEklemeTuru.Bonus, Puan = 5 });

        Assert.Equal(53, sonuc.DuzeltilmisPuan());
    }

    [Fact]
    public void DuzeltilmisPuan_MaksimumPuaniAsamaz()
    {
        var sonuc = new SinavSonucu { HamPuan = 96 };
        sonuc.Eklemeler.Add(new PuanEklemesi { Tur = PuanEklemeTuru.Bonus, Puan = 10 });

        Assert.Equal(100, sonuc.DuzeltilmisPuan());
    }

    [Fact]
    public void Model_TumTablolarOlusturulur()
    {
        // Model kurulumu veritabanı bağlantısı gerektirmez; yapılandırma hatalarını yakalar
        var options = new DbContextOptionsBuilder<SdsDbContext>()
            .UseNpgsql("Host=localhost;Database=yok")
            .Options;
        using var db = new SdsDbContext(options);

        var tablolar = db.Model.GetEntityTypes().Select(t => t.GetTableName()).ToList();

        Assert.Equal(39, tablolar.Count);
        Assert.Contains("RaporHareketleri", tablolar);
        Assert.Contains("CevapAnahtariSurumleri", tablolar);
        Assert.Contains("OptikSablonSurumleri", tablolar);
        Assert.Contains("HataKayitlari", tablolar);
        Assert.Contains("Onlemler", tablolar);
        Assert.Contains("BankaSorulari", tablolar);
        Assert.Contains("SoruKullanimlari", tablolar);
        Assert.Contains("IyilestirmeOnerileri", tablolar);
        Assert.Contains("SoruMetinleri", tablolar);
        Assert.Contains("YzCagrilari", tablolar);
        Assert.Contains("NotDegisiklikleri", tablolar);
        Assert.Contains("DegerlendirmeBilesenleri", tablolar);
        Assert.Contains("BilesenNotlari", tablolar);
        Assert.Contains("ProgramCiktilari", tablolar);
        Assert.Contains("CiktiKatkilari", tablolar);
        Assert.Contains("IslemKayitlari", tablolar);
        Assert.Contains("Fakulteler", tablolar);
        Assert.Contains("Bolumler", tablolar);
        Assert.Contains("AkademikDonemler", tablolar);
        Assert.Contains("OptikSablonlari", tablolar);
        Assert.Contains("Sinavlar", tablolar);
        Assert.Contains("HarfNotuAraliklari", tablolar);

        var puan = db.Model.FindEntityType(typeof(SinavSonucu))!.FindProperty(nameof(SinavSonucu.HamPuan))!;
        Assert.Equal(2, puan.GetScale());
    }
}
