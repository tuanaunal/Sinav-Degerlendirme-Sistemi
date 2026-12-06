using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Onlemler : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Onlemler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    KaynakDersId = table.Column<int>(type: "integer", nullable: false),
                    DersKodu = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    KaynakOneriId = table.Column<int>(type: "integer", nullable: true),
                    HedefTuru = table.Column<int>(type: "integer", nullable: false),
                    HedefNo = table.Column<int>(type: "integer", nullable: true),
                    HedefAciklamasi = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Sorun = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Aciklama = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    Sorumlu = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    UygulamaAkademikYil = table.Column<string>(type: "character varying(9)", maxLength: 9, nullable: false),
                    UygulamaDonemi = table.Column<int>(type: "integer", nullable: false),
                    OncekiBasari = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    OncekiBasariElle = table.Column<bool>(type: "boolean", nullable: false),
                    Durum = table.Column<int>(type: "integer", nullable: false),
                    Etki = table.Column<int>(type: "integer", nullable: true),
                    DegerlendirmeNotu = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    OlusturanAdi = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Onlemler", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Onlemler_Dersler_KaynakDersId",
                        column: x => x.KaynakDersId,
                        principalTable: "Dersler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Onlemler_DersKodu",
                table: "Onlemler",
                column: "DersKodu");

            migrationBuilder.CreateIndex(
                name: "IX_Onlemler_KaynakDersId",
                table: "Onlemler",
                column: "KaynakDersId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Onlemler");
        }
    }
}
