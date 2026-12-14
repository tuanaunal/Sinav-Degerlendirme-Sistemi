using Microsoft.EntityFrameworkCore;
using Sds.Api.Degerlendirme;
using Sds.Api.Domain;

namespace Sds.Api.Data;

public class SdsDbContext(DbContextOptions<SdsDbContext> options) : DbContext(options)
{
    public DbSet<Kullanici> Kullanicilar => Set<Kullanici>();
    public DbSet<SifreSifirlamaTalebi> SifreSifirlamaTalepleri => Set<SifreSifirlamaTalebi>();
    public DbSet<Ders> Dersler => Set<Ders>();
    public DbSet<DersEgitmen> DersEgitmenleri => Set<DersEgitmen>();
    public DbSet<OgrenmeCiktisi> OgrenmeCiktilari => Set<OgrenmeCiktisi>();
    public DbSet<Ogrenci> Ogrenciler => Set<Ogrenci>();
    public DbSet<Sinav> Sinavlar => Set<Sinav>();
    public DbSet<SinavSorusu> SinavSorulari => Set<SinavSorusu>();
    public DbSet<KitapcikSorusu> KitapcikSorulari => Set<KitapcikSorusu>();
    public DbSet<SinavSonucu> SinavSonuclari => Set<SinavSonucu>();
    public DbSet<SoruCevabi> SoruCevaplari => Set<SoruCevabi>();
    public DbSet<PuanEklemesi> PuanEklemeleri => Set<PuanEklemesi>();
    public DbSet<OptikKaydi> OptikKayitlari => Set<OptikKaydi>();
    public DbSet<SoruOgrenmeCiktisi> SoruOgrenmeCiktilari => Set<SoruOgrenmeCiktisi>();
    public DbSet<KuralSurumu> KuralSurumleri => Set<KuralSurumu>();
    public DbSet<YzAyari> YzAyarlari => Set<YzAyari>();
    public DbSet<YzCagrisi> YzCagrilari => Set<YzCagrisi>();
    public DbSet<SoruDosyasi> SoruDosyalari => Set<SoruDosyasi>();
    public DbSet<SoruMetni> SoruMetinleri => Set<SoruMetni>();
    public DbSet<IyilestirmeOnerisi> IyilestirmeOnerileri => Set<IyilestirmeOnerisi>();
    public DbSet<Onlem> Onlemler => Set<Onlem>();
    public DbSet<BankaSorusu> BankaSorulari => Set<BankaSorusu>();
    public DbSet<SoruKullanimi> SoruKullanimlari => Set<SoruKullanimi>();
    public DbSet<HarfNotuAraligi> HarfNotuAraliklari => Set<HarfNotuAraligi>();
    public DbSet<OptikSablon> OptikSablonlari => Set<OptikSablon>();
    public DbSet<Fakulte> Fakulteler => Set<Fakulte>();
    public DbSet<IslemKaydi> IslemKayitlari => Set<IslemKaydi>();
    public DbSet<RaporHareketi> RaporHareketleri => Set<RaporHareketi>();
    public DbSet<HataKaydi> HataKayitlari => Set<HataKaydi>();
    public DbSet<CevapAnahtariSurumu> CevapAnahtariSurumleri => Set<CevapAnahtariSurumu>();
    public DbSet<OptikSablonSurumu> OptikSablonSurumleri => Set<OptikSablonSurumu>();
    public DbSet<NotDegisikligi> NotDegisiklikleri => Set<NotDegisikligi>();
    public DbSet<ProgramCiktisi> ProgramCiktilari => Set<ProgramCiktisi>();
    public DbSet<CiktiKatkisi> CiktiKatkilari => Set<CiktiKatkisi>();
    public DbSet<DegerlendirmeBileseni> DegerlendirmeBilesenleri => Set<DegerlendirmeBileseni>();
    public DbSet<BilesenNotu> BilesenNotlari => Set<BilesenNotu>();
    public DbSet<Bolum> Bolumler => Set<Bolum>();
    public DbSet<AkademikDonem> AkademikDonemler => Set<AkademikDonem>();
    public DbSet<OptikFormAlani> OptikFormAlanlari => Set<OptikFormAlani>();

    /// <summary>İşlem kayıtları yalnızca eklenir; güncelleme veya silme girişimi reddedilir (veritabanında da tetikleyici var).</summary>
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        IslemKayitlariniKoru();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        IslemKayitlariniKoru();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    private void IslemKayitlariniKoru()
    {
        if (ChangeTracker.Entries<IslemKaydi>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("İşlem kayıtları değiştirilemez veya silinemez.");
        // Not geçmişinde tek istisna: KVKK anonimleştirmesi (yalnızca numara ve ad, anonim değerlere; veritabanı tetikleyicisiyle aynı kural)
        if (ChangeTracker.Entries<NotDegisikligi>().Any(e => e.State is EntityState.Deleted
                || e.State is EntityState.Modified && !AnonimlestirmeMi(e)))
            throw new InvalidOperationException("Not değişikliği kayıtları değiştirilemez veya silinemez.");
        if (ChangeTracker.Entries<YzCagrisi>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Yapay zekâ çağrı kayıtları değiştirilemez veya silinemez.");
    }

    private static bool AnonimlestirmeMi(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<NotDegisikligi> e) =>
        e.Properties.Where(p => p.IsModified).All(p => p.Metadata.Name is nameof(NotDegisikligi.OgrenciNo) or nameof(NotDegisikligi.AdSoyad))
        && e.Entity.OgrenciNo == Degerlendirme.KvkkServisi.AnonimNo(e.Entity.OgrenciId) && e.Entity.AdSoyad == Degerlendirme.KvkkServisi.AnonimAd;

    protected override void ConfigureConventions(ModelConfigurationBuilder c)
    {
        // Tüm puanlar 2 ondalık basamakla tutulur (örn. 87.50)
        c.Properties<decimal>().HavePrecision(6, 2);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<RaporHareketi>(e =>
        {
            e.HasIndex(x => new { x.DersId, x.SinavId, x.Tarih });
            e.Property(x => x.Not).HasMaxLength(1000);
            e.Property(x => x.KullaniciAdi).HasMaxLength(200);
            e.HasOne(x => x.Ders).WithMany().HasForeignKey(x => x.DersId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<Kullanici>(e =>
        {
            e.HasIndex(x => x.Eposta).IsUnique();
            e.Property(x => x.Eposta).HasMaxLength(150);
            e.Property(x => x.Ad).HasMaxLength(80);
            e.Property(x => x.Soyad).HasMaxLength(80);
            e.Property(x => x.Unvan).HasMaxLength(40);
            e.Property(x => x.PersonelNo).HasMaxLength(20);
            e.Ignore(x => x.TamAd);
            e.HasOne(x => x.Bolum).WithMany().HasForeignKey(x => x.BolumId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Fakulte).WithMany().HasForeignKey(x => x.FakulteId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<SifreSifirlamaTalebi>(e =>
        {
            e.HasOne(x => x.Kullanici).WithMany().HasForeignKey(x => x.KullaniciId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.IsleyenKullanici).WithMany().HasForeignKey(x => x.IsleyenKullaniciId).OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<Ders>(e =>
        {
            e.Property(x => x.Kod).HasMaxLength(20);
            e.Property(x => x.Ad).HasMaxLength(150);
            e.Property(x => x.AkademikYil).HasMaxLength(9);
            e.Property(x => x.Akts).HasPrecision(4, 1);
            e.Property(x => x.Kredi).HasPrecision(4, 1);
            // Çöp kutusundaki (silinmiş) ders aynı dersin yeniden açılmasını engellemez
            e.HasIndex(x => new { x.Kod, x.AkademikYil, x.Donem, x.OgretimTuru }).IsUnique().HasFilter("\"SilinmeTarihi\" IS NULL");
            e.Property(x => x.SilenAdi).HasMaxLength(150);
            e.HasQueryFilter(x => x.SilinmeTarihi == null);
            e.HasOne(x => x.Bolum).WithMany(b => b.Dersler).HasForeignKey(x => x.BolumId).OnDelete(DeleteBehavior.Restrict);
            // Ders, tanımlı bir akademik döneme (yıl + dönem) bağlıdır; dersi olan dönem silinemez
            e.HasOne(x => x.AkademikDonem).WithMany(d => d.Dersler)
                .HasForeignKey(x => new { x.AkademikYil, x.Donem })
                .HasPrincipalKey(d => new { d.AkademikYil, d.Donem })
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<ProgramCiktisi>(e =>
        {
            e.HasIndex(x => new { x.BolumId, x.SiraNo }).IsUnique();
            e.Property(x => x.Aciklama).HasMaxLength(500);
            e.HasOne(x => x.Bolum).WithMany().HasForeignKey(x => x.BolumId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<CiktiKatkisi>(e =>
        {
            e.HasKey(x => new { x.OgrenmeCiktisiId, x.ProgramCiktisiId });
            e.HasOne(x => x.OgrenmeCiktisi).WithMany(c => c.Katkilar).HasForeignKey(x => x.OgrenmeCiktisiId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.ProgramCiktisi).WithMany().HasForeignKey(x => x.ProgramCiktisiId).OnDelete(DeleteBehavior.Cascade);
            e.ToTable(t => t.HasCheckConstraint("CK_CiktiKatkilari_Duzey", "\"Duzey\" BETWEEN 1 AND 5"));
        });

        b.Entity<DegerlendirmeBileseni>(e =>
        {
            e.HasIndex(x => new { x.DersId, x.Ad }).IsUnique();
            e.Property(x => x.Ad).HasMaxLength(50);
            e.Ignore(x => x.SinavBileseni);
            e.HasOne(x => x.Ders).WithMany(d => d.Bilesenler).HasForeignKey(x => x.DersId).OnDelete(DeleteBehavior.Cascade);
            e.ToTable(t => t.HasCheckConstraint("CK_DegerlendirmeBilesenleri_Agirlik", "\"Agirlik\" BETWEEN 1 AND 100"));
        });

        b.Entity<BilesenNotu>(e =>
        {
            e.HasKey(x => new { x.BilesenId, x.OgrenciId });
            e.HasOne(x => x.Bilesen).WithMany(c => c.Notlar).HasForeignKey(x => x.BilesenId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Ogrenci).WithMany().HasForeignKey(x => x.OgrenciId);
            e.ToTable(t => t.HasCheckConstraint("CK_BilesenNotlari_Puan", "\"Puan\" BETWEEN 0 AND 100"));
        });

        b.Entity<CevapAnahtariSurumu>(e =>
        {
            e.HasIndex(x => new { x.SinavId, x.SurumNo }).IsUnique();
            e.HasOne(x => x.Sinav).WithMany().HasForeignKey(x => x.SinavId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.KaydedenAdi).HasMaxLength(200);
            e.Property(x => x.Gerekce).HasMaxLength(500);
            e.Property(x => x.Ozet).HasMaxLength(2000);
        });
        b.Entity<OptikSablonSurumu>(e =>
        {
            e.HasIndex(x => new { x.SablonId, x.SurumNo });
            e.HasOne(x => x.Sablon).WithMany().HasForeignKey(x => x.SablonId).OnDelete(DeleteBehavior.SetNull);
            e.Property(x => x.SablonAdi).HasMaxLength(100);
            e.Property(x => x.DegistirenAdi).HasMaxLength(200);
            e.Property(x => x.Ozet).HasMaxLength(500);
        });
        b.Entity<HataKaydi>(e =>
        {
            e.HasIndex(x => x.Tarih);
            e.HasIndex(x => x.KullaniciId);
            e.Property(x => x.Yontem).HasMaxLength(10);
            e.Property(x => x.Yol).HasMaxLength(500);
            e.Property(x => x.KullaniciAdi).HasMaxLength(200);
            e.Property(x => x.HataTuru).HasMaxLength(200);
            e.Property(x => x.Mesaj).HasMaxLength(1000);
            e.Property(x => x.Ayrinti).HasMaxLength(8000);
            e.Property(x => x.IzKimligi).HasMaxLength(100);
        });
        b.Entity<IslemKaydi>(e =>
        {
            e.HasIndex(x => x.Tarih);
            e.HasIndex(x => new { x.KullaniciId, x.Tarih });
            e.HasIndex(x => x.DersId);
            e.Property(x => x.KullaniciAdi).HasMaxLength(150);
            e.Property(x => x.Islem).HasMaxLength(200);
            e.Property(x => x.Hedef).HasMaxLength(300);
            e.Property(x => x.Ayrinti).HasMaxLength(2000);
            e.Property(x => x.Onceki).HasMaxLength(2000);
            e.Property(x => x.Yeni).HasMaxLength(2000);
            e.Property(x => x.IpAdresi).HasMaxLength(45);
        });

        b.Entity<NotDegisikligi>(e =>
        {
            e.HasIndex(x => new { x.SinavId, x.OgrenciId });
            e.HasIndex(x => new { x.BilesenId, x.OgrenciId });
            e.HasIndex(x => x.DersId);
            e.Property(x => x.Kapsam).HasMaxLength(60);
            e.Property(x => x.OgrenciNo).HasMaxLength(20);
            e.Property(x => x.AdSoyad).HasMaxLength(150);
            e.Property(x => x.Gerekce).HasMaxLength(NotGecmisi.GerekceEnCok);
            e.Property(x => x.KullaniciAdi).HasMaxLength(150);
        });

        b.Entity<Fakulte>(e =>
        {
            e.HasIndex(x => x.Ad).IsUnique();
            e.Property(x => x.Ad).HasMaxLength(150);
        });

        b.Entity<Bolum>(e =>
        {
            e.HasIndex(x => new { x.FakulteId, x.Ad }).IsUnique();
            e.Property(x => x.Ad).HasMaxLength(150);
            e.HasOne(x => x.Fakulte).WithMany(f => f.Bolumler).HasForeignKey(x => x.FakulteId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<AkademikDonem>(e =>
        {
            e.HasAlternateKey(x => new { x.AkademikYil, x.Donem });
            e.Property(x => x.AkademikYil).HasMaxLength(9);
            e.Property(x => x.Durum).HasDefaultValue(DonemDurumu.Acik).HasSentinel((DonemDurumu)0);
            e.Property(x => x.DurumuDegistiren).HasMaxLength(120);
        });

        b.Entity<DersEgitmen>(e =>
        {
            e.HasKey(x => new { x.DersId, x.KullaniciId });
            e.HasOne(x => x.Ders).WithMany(d => d.Egitmenler).HasForeignKey(x => x.DersId);
            e.HasOne(x => x.Kullanici).WithMany(k => k.Dersleri).HasForeignKey(x => x.KullaniciId);
            // Her dersin tek bir sorumlu öğretim elemanı olur
            e.HasIndex(x => x.DersId).IsUnique().HasFilter("\"Gorev\" = 1").HasDatabaseName("IX_DersEgitmenleri_TekSorumlu");
        });

        b.Entity<OgrenmeCiktisi>(e =>
        {
            e.Property(x => x.Aciklama).HasMaxLength(500);
            e.HasOne(x => x.Ders).WithMany(d => d.OgrenmeCiktilari).HasForeignKey(x => x.DersId);
        });

        b.Entity<Ogrenci>(e =>
        {
            e.HasIndex(x => x.OgrenciNo).IsUnique();
            e.Property(x => x.OgrenciNo).HasMaxLength(20);
            e.Property(x => x.AdSoyad).HasMaxLength(120);
        });

        b.Entity<Sinav>(e =>
        {
            e.HasIndex(x => new { x.DersId, x.Tur }).IsUnique().HasFilter("\"SilinmeTarihi\" IS NULL AND \"BilesenId\" IS NULL");
            // Bir bileşenin tek bir (silinmemiş) sınavı olur
            e.HasIndex(x => x.BilesenId).IsUnique().HasFilter("\"SilinmeTarihi\" IS NULL AND \"BilesenId\" IS NOT NULL");
            e.HasOne(x => x.Bilesen).WithMany().HasForeignKey(x => x.BilesenId).OnDelete(DeleteBehavior.SetNull);
            e.Property(x => x.BilesenAdi).HasMaxLength(100);
            e.Property(x => x.SilenAdi).HasMaxLength(150);
            // Silinmiş sınav ve silinmiş dersin sınavları sorgularda görünmez (çöp kutusu)
            e.HasQueryFilter(x => x.SilinmeTarihi == null && x.Ders.SilinmeTarihi == null);
            e.HasOne(x => x.Ders).WithMany(d => d.Sinavlar).HasForeignKey(x => x.DersId);
            e.Property(x => x.OptikDosyaAdi).HasMaxLength(255);
            e.Property(x => x.DegerlendirmeMetni).HasMaxLength(4000);
            e.Property(x => x.SinifListesiDosyaAdi).HasMaxLength(255);
            e.Property(x => x.OptikSablonAdi).HasMaxLength(100);
            e.Ignore(x => x.TestSoruSayisi);
            e.HasOne(x => x.OptikSablon).WithMany().HasForeignKey(x => x.OptikSablonId).OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<SinavSorusu>(e =>
        {
            e.HasIndex(x => new { x.SinavId, x.SoruNo }).IsUnique();
            e.HasOne(x => x.Sinav).WithMany(s => s.Sorular).HasForeignKey(x => x.SinavId);
        });

        b.Entity<KitapcikSorusu>(e =>
        {
            e.HasIndex(x => new { x.SinavId, x.Kitapcik, x.SoruNo }).IsUnique();
            e.Property(x => x.DogruCevap).HasMaxLength(5);
            e.Property(x => x.SikEslemesi).HasMaxLength(5);
            e.HasOne(x => x.Sinav).WithMany(s => s.KitapcikSorulari).HasForeignKey(x => x.SinavId);
        });

        b.Entity<SinavSonucu>(e =>
        {
            e.HasIndex(x => new { x.SinavId, x.OgrenciId }).IsUnique();
            e.HasOne(x => x.Sinav).WithMany(s => s.Sonuclar).HasForeignKey(x => x.SinavId);
            e.HasOne(x => x.Ogrenci).WithMany().HasForeignKey(x => x.OgrenciId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.OptikOgrenciNo).HasMaxLength(20);
            e.Property(x => x.OptikAdSoyad).HasMaxLength(120);
            e.Property(x => x.OptikCevaplar).HasMaxLength(200);
            e.Ignore(x => x.SinavaGirdi);
        });

        b.Entity<SoruCevabi>(e =>
        {
            e.HasIndex(x => new { x.SinavSonucuId, x.SoruNo }).IsUnique();
            e.HasOne(x => x.SinavSonucu).WithMany(s => s.SoruCevaplari).HasForeignKey(x => x.SinavSonucuId);
        });

        b.Entity<PuanEklemesi>(e =>
        {
            e.Property(x => x.Aciklama).HasMaxLength(200);
            e.HasOne(x => x.SinavSonucu).WithMany(s => s.Eklemeler).HasForeignKey(x => x.SinavSonucuId);
        });

        b.Entity<OptikKaydi>(e =>
        {
            e.HasIndex(x => new { x.SinavId, x.SatirNo }).IsUnique();
            e.Property(x => x.OgrenciNo).HasMaxLength(20);
            e.Property(x => x.AdSoyad).HasMaxLength(120);
            e.Property(x => x.Cevaplar).HasMaxLength(200);
            e.HasOne(x => x.Sinav).WithMany(s => s.OptikKayitlari).HasForeignKey(x => x.SinavId);
        });

        b.Entity<SoruOgrenmeCiktisi>(e =>
        {
            e.HasKey(x => new { x.SinavId, x.OgrenmeCiktisiId, x.SoruNo });
            e.HasOne(x => x.Sinav).WithMany(s => s.SoruOgrenmeCiktilari).HasForeignKey(x => x.SinavId);
            e.HasOne(x => x.OgrenmeCiktisi).WithMany().HasForeignKey(x => x.OgrenmeCiktisiId);
            e.Property(x => x.Pay).HasPrecision(5, 2).HasDefaultValue(100m);
            e.Property(x => x.Duzey).HasDefaultValue(CiktiDuzeyi.Birincil);
            e.Property(x => x.Gerekce).HasMaxLength(500);
        });

        b.Entity<SoruDosyasi>(e =>
        {
            e.HasIndex(x => new { x.SinavId, x.Kitapcik }).IsUnique();
            e.HasOne(x => x.Sinav).WithMany().HasForeignKey(x => x.SinavId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.DosyaAdi).HasMaxLength(260);
            e.Property(x => x.MimeTuru).HasMaxLength(120);
            e.Property(x => x.YukleyenAdi).HasMaxLength(150);
        });

        b.Entity<Onlem>(e =>
        {
            e.HasIndex(x => x.DersKodu);
            e.HasOne(x => x.KaynakDers).WithMany().HasForeignKey(x => x.KaynakDersId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.DersKodu).HasMaxLength(20);
            e.Property(x => x.HedefAciklamasi).HasMaxLength(1000);
            e.Property(x => x.Sorun).HasMaxLength(1000);
            e.Property(x => x.Aciklama).HasMaxLength(2000);
            e.Property(x => x.Sorumlu).HasMaxLength(150);
            e.Property(x => x.UygulamaAkademikYil).HasMaxLength(9);
            e.Property(x => x.DegerlendirmeNotu).HasMaxLength(2000);
            e.Property(x => x.OlusturanAdi).HasMaxLength(150);
        });

        b.Entity<BankaSorusu>(e =>
        {
            e.HasIndex(x => new { x.DersKodu, x.Parmakizi });
            e.Property(x => x.DersKodu).HasMaxLength(20);
            e.Property(x => x.Metin).HasMaxLength(4000);
            e.Property(x => x.Parmakizi).HasMaxLength(64);
            e.Property(x => x.DogruCevap).HasMaxLength(10);
            e.Property(x => x.Konu).HasMaxLength(150);
            e.Property(x => x.Notlar).HasMaxLength(2000);
            e.Property(x => x.OlusturanAdi).HasMaxLength(150);
            e.HasOne<Bolum>().WithMany().HasForeignKey(x => x.BolumId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<SoruKullanimi>(e =>
        {
            // Bir sınavın bir sorusu bankada en fazla bir soruya bağlanır
            e.HasIndex(x => new { x.SinavId, x.SoruNo }).IsUnique();
            e.HasOne(x => x.BankaSorusu).WithMany(s => s.Kullanimlar).HasForeignKey(x => x.BankaSorusuId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Sinav).WithMany().HasForeignKey(x => x.SinavId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<IyilestirmeOnerisi>(e =>
        {
            e.HasIndex(x => new { x.SinavId, x.Sira });
            e.HasOne(x => x.Sinav).WithMany().HasForeignKey(x => x.SinavId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Baslik).HasMaxLength(200);
            e.Property(x => x.Metin).HasMaxLength(2000);
            e.Property(x => x.DuzenlenmisMetin).HasMaxLength(2000);
            e.Property(x => x.DayanaklarJson).HasMaxLength(4000);
            e.Property(x => x.TutarlilikNotu).HasMaxLength(1000);
            e.Property(x => x.Model).HasMaxLength(120);
            e.Property(x => x.KararVeren).HasMaxLength(150);
        });

        b.Entity<SoruMetni>(e =>
        {
            e.HasIndex(x => new { x.SinavId, x.SoruNo }).IsUnique();
            e.HasOne(x => x.Sinav).WithMany().HasForeignKey(x => x.SinavId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Metin).HasMaxLength(4000);
            e.Property(x => x.SeceneklerJson).HasMaxLength(4000);
        });

        b.Entity<YzAyari>(e =>
        {
            e.Property(x => x.GeminiModeli).HasMaxLength(80);
            e.Property(x => x.ClaudeModeli).HasMaxLength(80);
            e.Property(x => x.GeminiAnahtari).HasMaxLength(600);
            e.Property(x => x.ClaudeAnahtari).HasMaxLength(600);
        });

        b.Entity<YzCagrisi>(e =>
        {
            e.HasIndex(x => x.Tarih);
            e.HasIndex(x => x.SinavId);
            e.Property(x => x.KullaniciAdi).HasMaxLength(150);
            e.Property(x => x.Amac).HasMaxLength(100);
            e.Property(x => x.IstenenModel).HasMaxLength(80);
            e.Property(x => x.YanitModeli).HasMaxLength(120);
            e.Property(x => x.Hata).HasMaxLength(500);
        });

        b.Entity<KuralSurumu>(e =>
        {
            e.HasIndex(x => x.SurumNo).IsUnique();
            e.HasOne(x => x.Fakulte).WithMany().HasForeignKey(x => x.FakulteId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Bolum).WithMany().HasForeignKey(x => x.BolumId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.YururlukAkademikYil).HasMaxLength(9);
            e.Property(x => x.Aciklama).HasMaxLength(500);
            e.Property(x => x.OlusturanAdi).HasMaxLength(150);
            e.Ignore(x => x.SemaAdi);
        });

        b.Entity<HarfNotuAraligi>(e =>
        {
            e.HasOne(x => x.KuralSurumu).WithMany(k => k.Harfler).HasForeignKey(x => x.KuralSurumuId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.KuralSurumuId, x.Harf }).IsUnique();
            e.Property(x => x.Harf).HasMaxLength(2);
            e.Property(x => x.Durum).HasMaxLength(20);
        });

        b.Entity<OptikSablon>(e =>
        {
            // Farklı bölümler aynı adı kullanabilir; ortak şablonlarla çakışma kayıtta denetlenir
            e.HasIndex(x => new { x.BolumId, x.Ad }).IsUnique();
            e.HasOne(x => x.Fakulte).WithMany().HasForeignKey(x => x.FakulteId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Bolum).WithMany().HasForeignKey(x => x.BolumId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Ad).HasMaxLength(100);
            e.Property(x => x.Aciklama).HasMaxLength(300);
        });

        b.Entity<OptikFormAlani>(e =>
        {
            e.HasIndex(x => new { x.OptikSablonId, x.Alan }).IsUnique();
            e.HasOne(x => x.OptikSablon).WithMany(s => s.Alanlar).HasForeignKey(x => x.OptikSablonId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
