using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class KurumVeDonemler : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BolumId",
                table: "Kullanicilar",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BolumId",
                table: "Dersler",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "AkademikDonemler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AkademikYil = table.Column<string>(type: "character varying(9)", maxLength: 9, nullable: false),
                    Donem = table.Column<int>(type: "integer", nullable: false),
                    Guncel = table.Column<bool>(type: "boolean", nullable: false),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AkademikDonemler", x => x.Id);
                    table.UniqueConstraint("AK_AkademikDonemler_AkademikYil_Donem", x => new { x.AkademikYil, x.Donem });
                });

            migrationBuilder.CreateTable(
                name: "Fakulteler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Ad = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Fakulteler", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Bolumler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FakulteId = table.Column<int>(type: "integer", nullable: false),
                    Ad = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Bolumler", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Bolumler_Fakulteler_FakulteId",
                        column: x => x.FakulteId,
                        principalTable: "Fakulteler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Kullanicilar_BolumId",
                table: "Kullanicilar",
                column: "BolumId");

            migrationBuilder.CreateIndex(
                name: "IX_Dersler_AkademikYil_Donem",
                table: "Dersler",
                columns: new[] { "AkademikYil", "Donem" });

            migrationBuilder.CreateIndex(
                name: "IX_Dersler_BolumId",
                table: "Dersler",
                column: "BolumId");

            migrationBuilder.CreateIndex(
                name: "IX_Bolumler_FakulteId_Ad",
                table: "Bolumler",
                columns: new[] { "FakulteId", "Ad" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Fakulteler_Ad",
                table: "Fakulteler",
                column: "Ad",
                unique: true);

            // Mevcut veriler: tek fakülte ve bölüm oluşturulur, tüm dersler ve öğretim üyeleri bu bölüme bağlanır
            // (sistem yöneticisi hesabının bölümü olmaz). Derslerin kullandığı her yıl/dönem tanımlı döneme dönüşür.
            migrationBuilder.Sql("""
                INSERT INTO "Fakulteler" ("Ad") VALUES ('Teknoloji Fakültesi');
                INSERT INTO "Bolumler" ("FakulteId", "Ad")
                SELECT "Id", 'Bilgisayar Mühendisliği' FROM "Fakulteler" WHERE "Ad" = 'Teknoloji Fakültesi';
                UPDATE "Dersler" SET "BolumId" = (SELECT min("Id") FROM "Bolumler");
                UPDATE "Kullanicilar" SET "BolumId" = (SELECT min("Id") FROM "Bolumler") WHERE "Rol" <> 1;

                INSERT INTO "AkademikDonemler" ("AkademikYil", "Donem", "Guncel", "OlusturmaTarihi")
                SELECT y, d, FALSE, now() FROM (
                    SELECT "AkademikYil" AS y, "Donem" AS d FROM "Dersler"
                    UNION SELECT '2025-2026', 1 UNION SELECT '2025-2026', 2
                    UNION SELECT '2026-2027', 1 UNION SELECT '2026-2027', 2) AS t;
                UPDATE "AkademikDonemler" SET "Guncel" = TRUE
                WHERE "Id" = (SELECT "Id" FROM "AkademikDonemler" WHERE "AkademikYil" = '2026-2027' AND "Donem" = 1);
                """);

            migrationBuilder.AddForeignKey(
                name: "FK_Dersler_AkademikDonemler_AkademikYil_Donem",
                table: "Dersler",
                columns: new[] { "AkademikYil", "Donem" },
                principalTable: "AkademikDonemler",
                principalColumns: new[] { "AkademikYil", "Donem" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Dersler_Bolumler_BolumId",
                table: "Dersler",
                column: "BolumId",
                principalTable: "Bolumler",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Kullanicilar_Bolumler_BolumId",
                table: "Kullanicilar",
                column: "BolumId",
                principalTable: "Bolumler",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Dersler_AkademikDonemler_AkademikYil_Donem",
                table: "Dersler");

            migrationBuilder.DropForeignKey(
                name: "FK_Dersler_Bolumler_BolumId",
                table: "Dersler");

            migrationBuilder.DropForeignKey(
                name: "FK_Kullanicilar_Bolumler_BolumId",
                table: "Kullanicilar");

            migrationBuilder.DropTable(
                name: "AkademikDonemler");

            migrationBuilder.DropTable(
                name: "Bolumler");

            migrationBuilder.DropTable(
                name: "Fakulteler");

            migrationBuilder.DropIndex(
                name: "IX_Kullanicilar_BolumId",
                table: "Kullanicilar");

            migrationBuilder.DropIndex(
                name: "IX_Dersler_AkademikYil_Donem",
                table: "Dersler");

            migrationBuilder.DropIndex(
                name: "IX_Dersler_BolumId",
                table: "Dersler");

            migrationBuilder.DropColumn(
                name: "BolumId",
                table: "Kullanicilar");

            migrationBuilder.DropColumn(
                name: "BolumId",
                table: "Dersler");
        }
    }
}
