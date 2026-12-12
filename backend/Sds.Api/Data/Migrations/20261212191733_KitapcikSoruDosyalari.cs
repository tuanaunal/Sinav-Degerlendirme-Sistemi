using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class KitapcikSoruDosyalari : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SoruDosyalari_SinavId",
                table: "SoruDosyalari");

            // Bugüne kadar yüklenen dosyalar A kitapçığınındır
            migrationBuilder.AddColumn<char>(
                name: "Kitapcik",
                table: "SoruDosyalari",
                type: "character(1)",
                nullable: false,
                defaultValue: 'A');

            migrationBuilder.CreateIndex(
                name: "IX_SoruDosyalari_SinavId_Kitapcik",
                table: "SoruDosyalari",
                columns: new[] { "SinavId", "Kitapcik" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SoruDosyalari_SinavId_Kitapcik",
                table: "SoruDosyalari");

            migrationBuilder.DropColumn(
                name: "Kitapcik",
                table: "SoruDosyalari");

            migrationBuilder.CreateIndex(
                name: "IX_SoruDosyalari_SinavId",
                table: "SoruDosyalari",
                column: "SinavId",
                unique: true);
        }
    }
}
