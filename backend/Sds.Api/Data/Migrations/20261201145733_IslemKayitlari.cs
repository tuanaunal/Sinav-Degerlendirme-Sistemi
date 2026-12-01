using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class IslemKayitlari : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "IslemKayitlari",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Tarih = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    KullaniciId = table.Column<int>(type: "integer", nullable: true),
                    KullaniciAdi = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Kategori = table.Column<int>(type: "integer", nullable: false),
                    Islem = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Hedef = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    DersId = table.Column<int>(type: "integer", nullable: true),
                    SinavId = table.Column<int>(type: "integer", nullable: true),
                    Ayrinti = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Basarili = table.Column<bool>(type: "boolean", nullable: false),
                    IpAdresi = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IslemKayitlari", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_IslemKayitlari_DersId",
                table: "IslemKayitlari",
                column: "DersId");

            migrationBuilder.CreateIndex(
                name: "IX_IslemKayitlari_KullaniciId_Tarih",
                table: "IslemKayitlari",
                columns: new[] { "KullaniciId", "Tarih" });

            migrationBuilder.CreateIndex(
                name: "IX_IslemKayitlari_Tarih",
                table: "IslemKayitlari",
                column: "Tarih");

            // Kayıtlar yalnızca eklenir: güncelleme ve silme veritabanı düzeyinde de reddedilir
            migrationBuilder.Sql("""
                CREATE FUNCTION islem_kaydi_degistirilemez() RETURNS trigger AS $$
                BEGIN
                    RAISE EXCEPTION 'İşlem kayıtları değiştirilemez veya silinemez.';
                END;
                $$ LANGUAGE plpgsql;

                CREATE TRIGGER islem_kaydi_koruma
                BEFORE UPDATE OR DELETE ON "IslemKayitlari"
                FOR EACH ROW EXECUTE FUNCTION islem_kaydi_degistirilemez();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS islem_kaydi_koruma ON "IslemKayitlari";
                DROP FUNCTION IF EXISTS islem_kaydi_degistirilemez();
                """);

            migrationBuilder.DropTable(
                name: "IslemKayitlari");
        }
    }
}
