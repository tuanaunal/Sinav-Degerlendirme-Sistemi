using System.Net.Sockets;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Sds.Api.Altyapi;

namespace Sds.Tests;

/// <summary>Barındırma hizmetlerinin verdiği postgres:// adresinin bağlantı dizesine çevrilmesi.</summary>
public class CanliYayinTestleri
{
    [Fact]
    public void DatabaseUrl_NpgsqlBaglantiDizesineCevrilir()
    {
        var d = new NpgsqlConnectionStringBuilder(
            CanliYayin.BaglantiDizesi("postgresql://sds_kullanici:g%C3%BC%40v3n@dpg-abc.frankfurt-postgres.render.com:6543/sds_db?sslmode=require"));
        Assert.Equal("dpg-abc.frankfurt-postgres.render.com", d.Host);
        Assert.Equal(6543, d.Port);
        Assert.Equal("sds_db", d.Database);
        Assert.Equal("sds_kullanici", d.Username);
        Assert.Equal("gü@v3n", d.Password);
        Assert.Equal(SslMode.Require, d.SslMode);
    }

    [Fact]
    public void DatabaseUrl_PortsuzAdresVarsayilanPortuKullanir()
    {
        var d = new NpgsqlConnectionStringBuilder(CanliYayin.BaglantiDizesi("postgres://u:p@dpg-ic/sds"));
        Assert.Equal(5432, d.Port);
        Assert.Equal("sds", d.Database);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Host=localhost;Database=sds")]
    [InlineData("mysql://u:p@h/db")]
    public void GecersizAdres_YokSayilir(string? adres) => Assert.Null(CanliYayin.BaglantiDizesi(adres));

    [Fact]
    public async Task VeritabaniGecAcilirsa_BeklenipYenidenDenenir()
    {
        var sayac = 0;
        await CanliYayin.VeritabaniHazirOluncaAsync(() => ++sayac < 3
            ? throw new NpgsqlException("Bağlanılamadı", new SocketException((int)SocketError.ConnectionRefused))
            : Task.CompletedTask, NullLogger.Instance, ara: TimeSpan.Zero);
        Assert.Equal(3, sayac);
    }

    [Fact]
    public async Task KaliciHata_BeklenmedenIletilir_GeciciHataDenemeSinirindaIletilir()
    {
        var sayac = 0;
        // 28P01: şifre hatalı; beklemek sorunu çözmez
        await Assert.ThrowsAsync<PostgresException>(() => CanliYayin.VeritabaniHazirOluncaAsync(() =>
        {
            sayac++;
            throw new PostgresException("şifre hatalı", "FATAL", "FATAL", "28P01");
        }, NullLogger.Instance, ara: TimeSpan.Zero));
        Assert.Equal(1, sayac);

        sayac = 0;
        await Assert.ThrowsAsync<SocketException>(() => CanliYayin.VeritabaniHazirOluncaAsync(() =>
        {
            sayac++;
            throw new SocketException((int)SocketError.HostNotFound);
        }, NullLogger.Instance, deneme: 4, ara: TimeSpan.Zero));
        Assert.Equal(4, sayac);
    }
}
