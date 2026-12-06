using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class SoruCiktiPayi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Duzey",
                table: "SoruOgrenmeCiktilari",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "Gerekce",
                table: "SoruOgrenmeCiktilari",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Pay",
                table: "SoruOgrenmeCiktilari",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 100m);

            migrationBuilder.AddColumn<bool>(
                name: "YzOnerisi",
                table: "SoruOgrenmeCiktilari",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Mevcut ilişkiler: payı soruya bağlı çıktılar arasında eşit bölüştür (son pay yuvarlama farkını alır);
            // en küçük sıra numaralı çıktı birincil, diğerleri ikincil
            migrationBuilder.Sql("""
                WITH s AS (
                    SELECT so."SinavId", so."OgrenmeCiktisiId", so."SoruNo",
                           ROW_NUMBER() OVER (PARTITION BY so."SinavId", so."SoruNo" ORDER BY oc."SiraNo") AS sira,
                           COUNT(*) OVER (PARTITION BY so."SinavId", so."SoruNo") AS adet
                    FROM "SoruOgrenmeCiktilari" so JOIN "OgrenmeCiktilari" oc ON oc."Id" = so."OgrenmeCiktisiId"
                )
                UPDATE "SoruOgrenmeCiktilari" t
                SET "Duzey" = CASE WHEN s.sira = 1 THEN 1 ELSE 2 END,
                    "Pay" = CASE WHEN s.sira = s.adet THEN 100 - ROUND(100.0 / s.adet, 2) * (s.adet - 1) ELSE ROUND(100.0 / s.adet, 2) END
                FROM s
                WHERE t."SinavId" = s."SinavId" AND t."OgrenmeCiktisiId" = s."OgrenmeCiktisiId" AND t."SoruNo" = s."SoruNo";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Duzey",
                table: "SoruOgrenmeCiktilari");

            migrationBuilder.DropColumn(
                name: "Gerekce",
                table: "SoruOgrenmeCiktilari");

            migrationBuilder.DropColumn(
                name: "Pay",
                table: "SoruOgrenmeCiktilari");

            migrationBuilder.DropColumn(
                name: "YzOnerisi",
                table: "SoruOgrenmeCiktilari");
        }
    }
}
