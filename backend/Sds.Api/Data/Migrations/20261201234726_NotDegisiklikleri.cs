using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class NotDegisiklikleri : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "NotDegisiklikleri",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Tarih = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DersId = table.Column<int>(type: "integer", nullable: false),
                    SinavId = table.Column<int>(type: "integer", nullable: true),
                    BilesenId = table.Column<int>(type: "integer", nullable: true),
                    Kapsam = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    OgrenciId = table.Column<int>(type: "integer", nullable: false),
                    OgrenciNo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    AdSoyad = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Tur = table.Column<int>(type: "integer", nullable: false),
                    EskiPuan = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    YeniPuan = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    Gerekce = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    KullaniciId = table.Column<int>(type: "integer", nullable: true),
                    KullaniciAdi = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotDegisiklikleri", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_NotDegisiklikleri_BilesenId_OgrenciId",
                table: "NotDegisiklikleri",
                columns: new[] { "BilesenId", "OgrenciId" });

            migrationBuilder.CreateIndex(
                name: "IX_NotDegisiklikleri_DersId",
                table: "NotDegisiklikleri",
                column: "DersId");

            migrationBuilder.CreateIndex(
                name: "IX_NotDegisiklikleri_SinavId_OgrenciId",
                table: "NotDegisiklikleri",
                columns: new[] { "SinavId", "OgrenciId" });

            // Not değişikliği kayıtları yalnızca eklenir: güncelleme ve silme veritabanı düzeyinde de reddedilir
            migrationBuilder.Sql("""
                CREATE FUNCTION not_degisikligi_degistirilemez() RETURNS trigger AS $$
                BEGIN
                    RAISE EXCEPTION 'Not değişikliği kayıtları değiştirilemez veya silinemez.';
                END;
                $$ LANGUAGE plpgsql;

                CREATE TRIGGER not_degisikligi_koruma
                BEFORE UPDATE OR DELETE ON "NotDegisiklikleri"
                FOR EACH ROW EXECUTE FUNCTION not_degisikligi_degistirilemez();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS not_degisikligi_koruma ON "NotDegisiklikleri";
                DROP FUNCTION IF EXISTS not_degisikligi_degistirilemez();
                """);

            migrationBuilder.DropTable(
                name: "NotDegisiklikleri");
        }
    }
}
