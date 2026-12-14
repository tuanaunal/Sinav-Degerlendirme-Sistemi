using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Sds.Api.Altyapi;
using Sds.Api.Auth;
using Sds.Api.Data;
using Sds.Api.Domain;
using Sds.Api.Degerlendirme;
using Sds.Api.YapayZeka;

var builder = WebApplication.CreateBuilder(args);

const string FrontendCors = "frontend";

builder.Services.AddDbContext<SdsDbContext>(o =>
    o.UseNpgsql(CanliYayin.VeritabaniBaglantisi(builder.Configuration)));

// --- Kimlik doğrulama (JWT) ---
var jwt = builder.Configuration.GetSection("Jwt").Get<JwtAyarlari>() ?? new JwtAyarlari();
if (Encoding.UTF8.GetByteCount(jwt.Anahtar) < 32)
    throw new InvalidOperationException("Jwt:Anahtar en az 32 bayt olmalıdır (appsettings veya ortam değişkeni).");

builder.Services.Configure<JwtAyarlari>(builder.Configuration.GetSection("Jwt"));
builder.Services.AddSingleton<TokenServisi>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IslemGunlugu>();
builder.Services.AddScoped<IslemKaydiFiltresi>();
builder.Services.AddScoped<ArsivKorumasi>();
builder.Services.AddScoped<RaporKilidi>();
// Yedekleme ve veri kurtarma; günlük otomatik yedek ve çöp kutusu temizliği
builder.Services.AddSingleton<YedekDeposu>();
builder.Services.AddSingleton<IYedekSaglayici, PgYedekSaglayici>();
builder.Services.AddHostedService<SistemBakimi>();
// Yapay zekâ: sağlayıcıdan bağımsız katman; API anahtarı yönetim ekranından (şifreli) veya sunucu ayarından okunur
builder.Services.AddSingleton<YzAnahtarlari>();
builder.Services.AddSingleton<IYzSaglayici, DenemeSaglayici>();
builder.Services.AddSingleton<IYzSaglayici, GeminiSaglayici>();
builder.Services.AddSingleton<IYzSaglayici, ClaudeSaglayici>();
builder.Services.AddScoped<YzServisi>();
// Canlı Bologna aktarımı: yalnızca ayarlardaki Bologna sunucusuna istek atılır
var bolognaAyari = builder.Configuration.GetSection("Bologna").Get<BolognaAyarlari>() ?? new BolognaAyarlari();
builder.Services.AddSingleton(bolognaAyari);
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient<IBolognaKaynagi, SelcukBolognaKaynagi>(c =>
{
    c.Timeout = TimeSpan.FromSeconds(60);
    c.DefaultRequestHeaders.UserAgent.ParseAdd("SDS-Sinav-Degerlendirme-Sistemi/1.0");
});
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o => o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = jwt.Yayinci,
        ValidateAudience = true,
        ValidAudience = jwt.Hedef,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Anahtar)),
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromMinutes(1),
    });

builder.Services.AddAuthorization(o =>
{
    o.AddPolicy(Yetki.GirisYapmis, p => p.RequireAuthenticatedUser());

    // Şifresini değiştirmesi gereken kullanıcı, şifre değiştirme dışında hiçbir işlem yapamaz
    o.AddPolicy(Yetki.Aktif, p => p.RequireAuthenticatedUser()
        .RequireAssertion(c => c.User.FindFirst(Yetki.ClaimSifreDegistirmeli)?.Value != "true"));
    o.AddPolicy(Yetki.Yonetici, p => p.RequireAuthenticatedUser()
        .RequireAssertion(c => c.User.FindFirst(Yetki.ClaimSifreDegistirmeli)?.Value != "true")
        .RequireRole(nameof(KullaniciRolu.Admin)));
    o.AddPolicy(Yetki.HesapYonetimi, p => p.RequireAuthenticatedUser()
        .RequireAssertion(c => c.User.FindFirst(Yetki.ClaimSifreDegistirmeli)?.Value != "true")
        .RequireRole(nameof(KullaniciRolu.Admin), nameof(KullaniciRolu.Dekanlik), nameof(KullaniciRolu.BolumBaskani)));
    o.AddPolicy(Yetki.DekanlikYonetimi, p => p.RequireAuthenticatedUser()
        .RequireAssertion(c => c.User.FindFirst(Yetki.ClaimSifreDegistirmeli)?.Value != "true")
        .RequireRole(nameof(KullaniciRolu.Dekanlik)));
    o.AddPolicy(Yetki.BolumYonetimi, p => p.RequireAuthenticatedUser()
        .RequireAssertion(c => c.User.FindFirst(Yetki.ClaimSifreDegistirmeli)?.Value != "true")
        .RequireRole(nameof(KullaniciRolu.BolumBaskani)));
    o.AddPolicy(Yetki.KayitOkuma, p => p.RequireAuthenticatedUser()
        .RequireAssertion(c => c.User.FindFirst(Yetki.ClaimSifreDegistirmeli)?.Value != "true")
        .RequireRole(nameof(KullaniciRolu.Admin), nameof(KullaniciRolu.Dekanlik)));
    o.AddPolicy(Yetki.OgretimUyesi, p => p.RequireAuthenticatedUser()
        .RequireAssertion(c => c.User.FindFirst(Yetki.ClaimSifreDegistirmeli)?.Value != "true")
        // Dekan ve bölüm başkanı da öğretim üyesidir, ders verebilir; erişim ayrıca ders bazında (ders ekibi) denetlenir
        .RequireRole(nameof(KullaniciRolu.OgretimUyesi), nameof(KullaniciRolu.BolumBaskani), nameof(KullaniciRolu.Dekanlik)));
    o.AddPolicy(Yetki.Okuyucu, p => p.RequireAuthenticatedUser()
        .RequireAssertion(c => c.User.FindFirst(Yetki.ClaimSifreDegistirmeli)?.Value != "true")
        .RequireRole(nameof(KullaniciRolu.OgretimUyesi), nameof(KullaniciRolu.BolumBaskani), nameof(KullaniciRolu.Dekanlik)));
    o.AddPolicy(Yetki.Birim, p => p.RequireAuthenticatedUser()
        .RequireAssertion(c => c.User.FindFirst(Yetki.ClaimSifreDegistirmeli)?.Value != "true")
        .RequireRole(nameof(KullaniciRolu.BolumBaskani), nameof(KullaniciRolu.Dekanlik)));

    // [Authorize] yazılan her uç nokta varsayılan olarak "Aktif" politikasını kullanır
    o.DefaultPolicy = o.GetPolicy(Yetki.Aktif)!;
});

// Enum'lar JSON'da isimleriyle ("Guz", "Vize") gönderilip alınır
// [Islem] ile işaretli uç noktalar başarıyla bitince işlem kaydı (audit log) yazılır
// Arşivdeki dönemlerin dersleri salt okunurdur (işlem kaydından önce denetlenir)
// Kurumsal kimlik doğrulama (LDAP): ayarla açılır; kapalıyken sistem kendi hesaplarıyla çalışır
var kurumsalAyar = builder.Configuration.GetSection("KurumsalKimlik").Get<KurumsalKimlikAyarlari>() ?? new KurumsalKimlikAyarlari();
builder.Services.AddSingleton(kurumsalAyar);
builder.Services.AddSingleton<IKurumsalKimlik, LdapKimlikDogrulayici>();

builder.Services.AddControllers(o => { o.Filters.AddService<ArsivKorumasi>(); o.Filters.AddService<RaporKilidi>(); o.Filters.AddService<IslemKaydiFiltresi>(); })
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Sınav Değerlendirme Sistemi API", Version = "v1" });
    var sema = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" },
    };
    c.AddSecurityDefinition("Bearer", sema);
    c.AddSecurityRequirement(new OpenApiSecurityRequirement { [sema] = [] });
});

// Vite geliştirme sunucusu (http://localhost:5173) API'ye erişebilsin
builder.Services.AddCors(o => o.AddPolicy(FrontendCors, p => p
    .WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? ["http://localhost:5173"])
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

// Bekleyen migration'ları uygula ve başlangıç verisini ekle
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<SdsDbContext>();
    if (db.Database.IsRelational())
        await CanliYayin.VeritabaniHazirOluncaAsync(() => db.Database.MigrateAsync(), app.Logger);
    else
        await db.Database.EnsureCreatedAsync();
    // Demo hesaplar (tahmin edilebilir şifreli) yalnızca geliştirme/test ortamında ve ayar açıkken kurulur; üretimde asla
    var demo = app.Configuration.GetValue("Demo:Etkin", false) && !app.Environment.IsProduction();
    await BaslangicVerisi.UygulaAsync(db, demo, app.Logger,
        app.Configuration.GetValue<string>("IlkYonetici:Eposta") ?? "admin@selcuk.edu.tr", BaslangicVerisi.VarsayilanSaglayici(app.Configuration));
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Barındırma hizmetinin ters vekili ve tek konteynerde sunulan React arayüzü (yalnızca yayın imajında wwwroot vardır)
CanliYayin.VekilBasliklari(app);
CanliYayin.Arayuz(app);
app.UseCors(FrontendCors);
app.UseAuthentication();
// Beklenmeyen hatalar hata kaydına yazılır (kullanıcı bilgisi için kimlik doğrulamadan sonra)
app.UseMiddleware<HataYakalayici>();
app.UseAuthorization();
app.MapControllers();
CanliYayin.ArayuzYedegi(app);
// Yalnızca testlerde: hata kaydı akışını denemek için bilerek hata veren uç nokta
if (app.Environment.IsEnvironment("Testing"))
    app.MapGet("/api/test/hata", () => { throw new InvalidOperationException("Test amaçlı hata"); }).RequireAuthorization();

app.Run();

/// <summary>Entegrasyon testlerinin WebApplicationFactory ile erişebilmesi için.</summary>
public partial class Program;
