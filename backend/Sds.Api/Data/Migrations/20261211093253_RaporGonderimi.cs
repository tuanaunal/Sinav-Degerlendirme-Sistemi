using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class RaporGonderimi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "RaporDurumTarihi",
                table: "Sinavlar",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RaporDurumu",
                table: "Sinavlar",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "DonemRaporDurumTarihi",
                table: "Dersler",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DonemRaporDurumu",
                table: "Dersler",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "RaporHareketleri",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DersId = table.Column<int>(type: "integer", nullable: false),
                    SinavId = table.Column<int>(type: "integer", nullable: true),
                    Durum = table.Column<int>(type: "integer", nullable: false),
                    Not = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    KullaniciId = table.Column<int>(type: "integer", nullable: true),
                    KullaniciAdi = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Tarih = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RaporHareketleri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RaporHareketleri_Dersler_DersId",
                        column: x => x.DersId,
                        principalTable: "Dersler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RaporHareketleri_DersId_SinavId_Tarih",
                table: "RaporHareketleri",
                columns: new[] { "DersId", "SinavId", "Tarih" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RaporHareketleri");

            migrationBuilder.DropColumn(
                name: "RaporDurumTarihi",
                table: "Sinavlar");

            migrationBuilder.DropColumn(
                name: "RaporDurumu",
                table: "Sinavlar");

            migrationBuilder.DropColumn(
                name: "DonemRaporDurumTarihi",
                table: "Dersler");

            migrationBuilder.DropColumn(
                name: "DonemRaporDurumu",
                table: "Dersler");
        }
    }
}
