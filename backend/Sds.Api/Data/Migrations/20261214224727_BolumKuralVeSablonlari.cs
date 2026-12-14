using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class BolumKuralVeSablonlari : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OptikSablonlari_Ad",
                table: "OptikSablonlari");

            migrationBuilder.AddColumn<int>(
                name: "BolumId",
                table: "OptikSablonlari",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BolumId",
                table: "KuralSurumleri",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_OptikSablonlari_BolumId_Ad",
                table: "OptikSablonlari",
                columns: new[] { "BolumId", "Ad" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_KuralSurumleri_BolumId",
                table: "KuralSurumleri",
                column: "BolumId");

            migrationBuilder.AddForeignKey(
                name: "FK_KuralSurumleri_Bolumler_BolumId",
                table: "KuralSurumleri",
                column: "BolumId",
                principalTable: "Bolumler",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_OptikSablonlari_Bolumler_BolumId",
                table: "OptikSablonlari",
                column: "BolumId",
                principalTable: "Bolumler",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_KuralSurumleri_Bolumler_BolumId",
                table: "KuralSurumleri");

            migrationBuilder.DropForeignKey(
                name: "FK_OptikSablonlari_Bolumler_BolumId",
                table: "OptikSablonlari");

            migrationBuilder.DropIndex(
                name: "IX_OptikSablonlari_BolumId_Ad",
                table: "OptikSablonlari");

            migrationBuilder.DropIndex(
                name: "IX_KuralSurumleri_BolumId",
                table: "KuralSurumleri");

            migrationBuilder.DropColumn(
                name: "BolumId",
                table: "OptikSablonlari");

            migrationBuilder.DropColumn(
                name: "BolumId",
                table: "KuralSurumleri");

            migrationBuilder.CreateIndex(
                name: "IX_OptikSablonlari_Ad",
                table: "OptikSablonlari",
                column: "Ad",
                unique: true);
        }
    }
}
