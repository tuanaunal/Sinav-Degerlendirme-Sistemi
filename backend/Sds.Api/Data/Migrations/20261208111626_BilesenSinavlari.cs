using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class BilesenSinavlari : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Sinavlar_DersId_Tur",
                table: "Sinavlar");

            migrationBuilder.AddColumn<string>(
                name: "BilesenAdi",
                table: "Sinavlar",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BilesenId",
                table: "Sinavlar",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Sinavlar_BilesenId",
                table: "Sinavlar",
                column: "BilesenId",
                unique: true,
                filter: "\"SilinmeTarihi\" IS NULL AND \"BilesenId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Sinavlar_DersId_Tur",
                table: "Sinavlar",
                columns: new[] { "DersId", "Tur" },
                unique: true,
                filter: "\"SilinmeTarihi\" IS NULL AND \"BilesenId\" IS NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_Sinavlar_DegerlendirmeBilesenleri_BilesenId",
                table: "Sinavlar",
                column: "BilesenId",
                principalTable: "DegerlendirmeBilesenleri",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Sinavlar_DegerlendirmeBilesenleri_BilesenId",
                table: "Sinavlar");

            migrationBuilder.DropIndex(
                name: "IX_Sinavlar_BilesenId",
                table: "Sinavlar");

            migrationBuilder.DropIndex(
                name: "IX_Sinavlar_DersId_Tur",
                table: "Sinavlar");

            migrationBuilder.DropColumn(
                name: "BilesenAdi",
                table: "Sinavlar");

            migrationBuilder.DropColumn(
                name: "BilesenId",
                table: "Sinavlar");

            migrationBuilder.CreateIndex(
                name: "IX_Sinavlar_DersId_Tur",
                table: "Sinavlar",
                columns: new[] { "DersId", "Tur" },
                unique: true,
                filter: "\"SilinmeTarihi\" IS NULL");
        }
    }
}
