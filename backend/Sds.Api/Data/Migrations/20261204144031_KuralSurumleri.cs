using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class KuralSurumleri : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "KuralSurumleri",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SurumNo = table.Column<int>(type: "integer", nullable: false),
                    YururlukTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    YururlukAkademikYil = table.Column<string>(type: "character varying(9)", maxLength: 9, nullable: false),
                    YururlukDonem = table.Column<int>(type: "integer", nullable: false),
                    VizeAgirligi = table.Column<int>(type: "integer", nullable: false),
                    FinalAgirligi = table.Column<int>(type: "integer", nullable: false),
                    FinalAltSiniri = table.Column<int>(type: "integer", nullable: false),
                    Aciklama = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    OlusturanId = table.Column<int>(type: "integer", nullable: true),
                    OlusturanAdi = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KuralSurumleri", x => x.Id);
                });

            // Mevcut tek notlandırma ayarı ve harf aralıkları "Sürüm 1" olur; tüm geçmiş dönemleri kapsar
            migrationBuilder.Sql("""
                INSERT INTO "KuralSurumleri" ("SurumNo", "YururlukTarihi", "YururlukAkademikYil", "YururlukDonem",
                    "VizeAgirligi", "FinalAgirligi", "FinalAltSiniri", "Aciklama", "OlusturanAdi", "OlusturmaTarihi")
                SELECT 1, TIMESTAMPTZ '2020-09-01 00:00:00+00', '2020-2021', 1,
                    COALESCE(a."VizeAgirligi", 40), COALESCE(a."FinalAgirligi", 60), COALESCE(a."FinalAltSiniri", 30),
                    'Selçuk Üniversitesi Ön Lisans ve Lisans Eğitim-Öğretim ve Sınav Yönetmeliği, Madde 13 (başlangıç sürümü)',
                    'Sistem', COALESCE(a."GuncellemeTarihi", now())
                FROM (SELECT 1) t LEFT JOIN (SELECT * FROM "NotlandirmaAyarlari" ORDER BY "Id" LIMIT 1) a ON true;
                """);

            migrationBuilder.DropIndex(
                name: "IX_HarfNotuAraliklari_Harf",
                table: "HarfNotuAraliklari");

            migrationBuilder.AddColumn<int>(
                name: "KuralSurumuId",
                table: "HarfNotuAraliklari",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql("""UPDATE "HarfNotuAraliklari" SET "KuralSurumuId" = (SELECT "Id" FROM "KuralSurumleri" WHERE "SurumNo" = 1);""");

            migrationBuilder.DropTable(
                name: "NotlandirmaAyarlari");

            migrationBuilder.CreateIndex(
                name: "IX_HarfNotuAraliklari_KuralSurumuId_Harf",
                table: "HarfNotuAraliklari",
                columns: new[] { "KuralSurumuId", "Harf" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_KuralSurumleri_SurumNo",
                table: "KuralSurumleri",
                column: "SurumNo",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_HarfNotuAraliklari_KuralSurumleri_KuralSurumuId",
                table: "HarfNotuAraliklari",
                column: "KuralSurumuId",
                principalTable: "KuralSurumleri",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Geri dönüşte yalnızca 1. sürüm kalır (eski düzende tek ayar vardı)
            migrationBuilder.Sql("""
                DELETE FROM "HarfNotuAraliklari" WHERE "KuralSurumuId" <> (SELECT "Id" FROM "KuralSurumleri" WHERE "SurumNo" = 1);
                CREATE TEMP TABLE kural_yedek AS SELECT "VizeAgirligi", "FinalAgirligi", "FinalAltSiniri" FROM "KuralSurumleri" WHERE "SurumNo" = 1;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_HarfNotuAraliklari_KuralSurumleri_KuralSurumuId",
                table: "HarfNotuAraliklari");

            migrationBuilder.DropTable(
                name: "KuralSurumleri");

            migrationBuilder.DropIndex(
                name: "IX_HarfNotuAraliklari_KuralSurumuId_Harf",
                table: "HarfNotuAraliklari");

            migrationBuilder.DropColumn(
                name: "KuralSurumuId",
                table: "HarfNotuAraliklari");

            migrationBuilder.CreateTable(
                name: "NotlandirmaAyarlari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FinalAgirligi = table.Column<int>(type: "integer", nullable: false),
                    FinalAltSiniri = table.Column<int>(type: "integer", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    SemaAdi = table.Column<string>(type: "text", nullable: false),
                    VizeAgirligi = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotlandirmaAyarlari", x => x.Id);
                });

            migrationBuilder.Sql("""
                INSERT INTO "NotlandirmaAyarlari" ("VizeAgirligi", "FinalAgirligi", "FinalAltSiniri", "SemaAdi", "GuncellemeTarihi")
                SELECT "VizeAgirligi", "FinalAgirligi", "FinalAltSiniri", 'AA – BA – BB – CB – CC – DC – DD – FF', now() FROM kural_yedek;
                DROP TABLE kural_yedek;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_HarfNotuAraliklari_Harf",
                table: "HarfNotuAraliklari",
                column: "Harf",
                unique: true);
        }
    }
}
