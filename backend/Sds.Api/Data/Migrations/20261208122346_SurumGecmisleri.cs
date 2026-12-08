using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class SurumGecmisleri : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "OptikSablonSurumNo",
                table: "Sinavlar",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CevapAnahtariSurumleri",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SinavId = table.Column<int>(type: "integer", nullable: false),
                    SurumNo = table.Column<int>(type: "integer", nullable: false),
                    Tarih = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    KaydedenId = table.Column<int>(type: "integer", nullable: true),
                    KaydedenAdi = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Gerekce = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Ozet = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    AnahtarJson = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CevapAnahtariSurumleri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CevapAnahtariSurumleri_Sinavlar_SinavId",
                        column: x => x.SinavId,
                        principalTable: "Sinavlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OptikSablonSurumleri",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SablonId = table.Column<int>(type: "integer", nullable: true),
                    SablonAdi = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    SurumNo = table.Column<int>(type: "integer", nullable: false),
                    Tarih = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DegistirenAdi = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    AlanlarJson = table.Column<string>(type: "text", nullable: false),
                    Ozet = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OptikSablonSurumleri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OptikSablonSurumleri_OptikSablonlari_SablonId",
                        column: x => x.SablonId,
                        principalTable: "OptikSablonlari",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CevapAnahtariSurumleri_SinavId_SurumNo",
                table: "CevapAnahtariSurumleri",
                columns: new[] { "SinavId", "SurumNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OptikSablonSurumleri_SablonId_SurumNo",
                table: "OptikSablonSurumleri",
                columns: new[] { "SablonId", "SurumNo" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CevapAnahtariSurumleri");

            migrationBuilder.DropTable(
                name: "OptikSablonSurumleri");

            migrationBuilder.DropColumn(
                name: "OptikSablonSurumNo",
                table: "Sinavlar");
        }
    }
}
