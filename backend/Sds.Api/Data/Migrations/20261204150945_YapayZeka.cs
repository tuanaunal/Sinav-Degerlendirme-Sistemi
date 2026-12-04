using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class YapayZeka : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "YzAyarlari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Etkin = table.Column<bool>(type: "boolean", nullable: false),
                    Saglayici = table.Column<int>(type: "integer", nullable: false),
                    GeminiModeli = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    ClaudeModeli = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_YzAyarlari", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "YzCagrilari",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Tarih = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    KullaniciId = table.Column<int>(type: "integer", nullable: true),
                    KullaniciAdi = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Amac = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Saglayici = table.Column<int>(type: "integer", nullable: false),
                    IstenenModel = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    YanitModeli = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    DersId = table.Column<int>(type: "integer", nullable: true),
                    SinavId = table.Column<int>(type: "integer", nullable: true),
                    MaskelenenSayisi = table.Column<int>(type: "integer", nullable: false),
                    GonderilenMetin = table.Column<string>(type: "text", nullable: false),
                    YanitMetni = table.Column<string>(type: "text", nullable: true),
                    GirdiTokeni = table.Column<int>(type: "integer", nullable: true),
                    CiktiTokeni = table.Column<int>(type: "integer", nullable: true),
                    SureMs = table.Column<int>(type: "integer", nullable: false),
                    Basarili = table.Column<bool>(type: "boolean", nullable: false),
                    Hata = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_YzCagrilari", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_YzCagrilari_SinavId",
                table: "YzCagrilari",
                column: "SinavId");

            migrationBuilder.CreateIndex(
                name: "IX_YzCagrilari_Tarih",
                table: "YzCagrilari",
                column: "Tarih");

            // Yapay zekâ çağrı kayıtları yalnızca eklenir: güncelleme ve silme veritabanı düzeyinde de reddedilir
            migrationBuilder.Sql("""
                CREATE FUNCTION yz_cagrisi_degistirilemez() RETURNS trigger AS $$
                BEGIN
                    RAISE EXCEPTION 'Yapay zekâ çağrı kayıtları değiştirilemez veya silinemez.';
                END;
                $$ LANGUAGE plpgsql;

                CREATE TRIGGER yz_cagrisi_koruma
                BEFORE UPDATE OR DELETE ON "YzCagrilari"
                FOR EACH ROW EXECUTE FUNCTION yz_cagrisi_degistirilemez();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS yz_cagrisi_koruma ON "YzCagrilari";
                DROP FUNCTION IF EXISTS yz_cagrisi_degistirilemez();
                """);

            migrationBuilder.DropTable(
                name: "YzAyarlari");

            migrationBuilder.DropTable(
                name: "YzCagrilari");
        }
    }
}
