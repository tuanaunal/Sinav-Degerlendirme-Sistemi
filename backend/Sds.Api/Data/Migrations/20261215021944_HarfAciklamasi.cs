using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class HarfAciklamasi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Aciklama",
                table: "HarfNotuAraliklari",
                type: "text",
                nullable: false,
                defaultValue: "");

            // Mevcut sürümlerin harflerine Selçuk Üniversitesi yönetmeliğindeki anlamları yazılır; aralık ve katsayılar değişmez
            migrationBuilder.Sql("""
                UPDATE "HarfNotuAraliklari" SET "Aciklama" = CASE "Harf"
                    WHEN 'AA' THEN 'Mükemmel' WHEN 'BA' THEN 'Çok İyi' WHEN 'BB' THEN 'İyi' WHEN 'CB' THEN 'Orta' WHEN 'CC' THEN 'Yeterli'
                    WHEN 'DC' THEN 'Şartlı Geçer' WHEN 'DD' THEN 'Şartlı Geçer' WHEN 'FF' THEN 'Derste Başarısız' ELSE '' END
                WHERE "Aciklama" = '';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Aciklama",
                table: "HarfNotuAraliklari");
        }
    }
}
