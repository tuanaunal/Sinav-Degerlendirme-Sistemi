using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class OptikSablonlari : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Tek optik form ayarı, adlandırılmış şablonlara dönüşür: mevcut alanlar "Standart Optik Form" şablonuna taşınır
            migrationBuilder.CreateTable(
                name: "OptikSablonlari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Ad = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Aciklama = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Varsayilan = table.Column<bool>(type: "boolean", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OptikSablonlari", x => x.Id);
                });

            migrationBuilder.Sql("""
                INSERT INTO "OptikSablonlari" ("Ad", "Aciklama", "Varsayilan", "GuncellemeTarihi")
                VALUES ('Standart Optik Form',
                        'Sistemin ilk kurulumdaki düzeni: numara, sınav türü, ad soyad, kitapçık ve satır sonuna kadar cevaplar.',
                        TRUE, now());
                """);

            migrationBuilder.DropIndex(
                name: "IX_OptikFormAlanlari_Alan",
                table: "OptikFormAlanlari");

            migrationBuilder.AddColumn<int>(
                name: "OptikSablonId",
                table: "OptikFormAlanlari",
                type: "integer",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE "OptikFormAlanlari" SET "OptikSablonId" = (SELECT min("Id") FROM "OptikSablonlari");
                """);

            migrationBuilder.AlterColumn<int>(
                name: "OptikSablonId",
                table: "OptikFormAlanlari",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OptikSablonAdi",
                table: "Sinavlar",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OptikSablonId",
                table: "Sinavlar",
                type: "integer",
                nullable: true);

            // Daha önce yüklenmiş çoktan seçmeli sınavlar o zamanki tek düzenle (standart şablon) okunmuştu
            migrationBuilder.Sql("""
                UPDATE "Sinavlar" SET "OptikSablonId" = (SELECT min("Id") FROM "OptikSablonlari"),
                                      "OptikSablonAdi" = 'Standart Optik Form'
                WHERE "OptikDosyaAdi" IS NOT NULL;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Sinavlar_OptikSablonId",
                table: "Sinavlar",
                column: "OptikSablonId");

            migrationBuilder.CreateIndex(
                name: "IX_OptikFormAlanlari_OptikSablonId_Alan",
                table: "OptikFormAlanlari",
                columns: new[] { "OptikSablonId", "Alan" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OptikSablonlari_Ad",
                table: "OptikSablonlari",
                column: "Ad",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_OptikFormAlanlari_OptikSablonlari_OptikSablonId",
                table: "OptikFormAlanlari",
                column: "OptikSablonId",
                principalTable: "OptikSablonlari",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Sinavlar_OptikSablonlari_OptikSablonId",
                table: "Sinavlar",
                column: "OptikSablonId",
                principalTable: "OptikSablonlari",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            // Ders yönergesiyle verilen örnek dosyanın düzeni (0 tabanlı indisler; Alan: 1 No, 2 Ad, 3 Kitapçık, 4 Tür, 5 Cevaplar)
            migrationBuilder.Sql("""
                WITH s AS (
                    INSERT INTO "OptikSablonlari" ("Ad", "Aciklama", "Varsayilan", "GuncellemeTarihi")
                    VALUES ('Yönerge Örnek Formu (25 soru)', 'Yönergeyle verilen ornek_optik_cikti.txt düzeni: 25 soruluk form.', FALSE, now())
                    RETURNING "Id")
                INSERT INTO "OptikFormAlanlari" ("OptikSablonId", "Alan", "Baslangic", "Bitis")
                SELECT s."Id", v.alan, v.bas, v.bit
                FROM s, (VALUES (1, 0, 8), (4, 18, 18), (3, 20, 20), (2, 21, 41), (5, 42, 66)) AS v(alan, bas, bit);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Tek ayara dönülürken yalnızca varsayılan şablonun alanları kalır
            migrationBuilder.Sql("""
                DELETE FROM "OptikFormAlanlari"
                WHERE "OptikSablonId" <> (SELECT "Id" FROM "OptikSablonlari" ORDER BY "Varsayilan" DESC, "Id" LIMIT 1);
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_OptikFormAlanlari_OptikSablonlari_OptikSablonId",
                table: "OptikFormAlanlari");

            migrationBuilder.DropForeignKey(
                name: "FK_Sinavlar_OptikSablonlari_OptikSablonId",
                table: "Sinavlar");

            migrationBuilder.DropTable(
                name: "OptikSablonlari");

            migrationBuilder.DropIndex(
                name: "IX_Sinavlar_OptikSablonId",
                table: "Sinavlar");

            migrationBuilder.DropIndex(
                name: "IX_OptikFormAlanlari_OptikSablonId_Alan",
                table: "OptikFormAlanlari");

            migrationBuilder.DropColumn(
                name: "OptikSablonAdi",
                table: "Sinavlar");

            migrationBuilder.DropColumn(
                name: "OptikSablonId",
                table: "Sinavlar");

            migrationBuilder.DropColumn(
                name: "OptikSablonId",
                table: "OptikFormAlanlari");

            migrationBuilder.CreateIndex(
                name: "IX_OptikFormAlanlari_Alan",
                table: "OptikFormAlanlari",
                column: "Alan",
                unique: true);
        }
    }
}
