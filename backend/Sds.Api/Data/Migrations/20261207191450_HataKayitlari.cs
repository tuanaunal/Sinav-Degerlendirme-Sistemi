using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class HataKayitlari : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "HataKayitlari",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Tarih = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Yontem = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Yol = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    DurumKodu = table.Column<int>(type: "integer", nullable: false),
                    KullaniciId = table.Column<int>(type: "integer", nullable: true),
                    KullaniciAdi = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    HataTuru = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Mesaj = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Ayrinti = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                    IzKimligi = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HataKayitlari", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_HataKayitlari_KullaniciId",
                table: "HataKayitlari",
                column: "KullaniciId");

            migrationBuilder.CreateIndex(
                name: "IX_HataKayitlari_Tarih",
                table: "HataKayitlari",
                column: "Tarih");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "HataKayitlari");
        }
    }
}
