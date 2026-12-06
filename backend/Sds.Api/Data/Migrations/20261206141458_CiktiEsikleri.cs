using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class CiktiEsikleri : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Mevcut sürümler eski sabit değerleri alır: çıktı ve program çıktısı eşiği %50, en az 5 öğrenci
            migrationBuilder.AddColumn<int>(
                name: "CiktiBasariEsigi",
                table: "KuralSurumleri",
                type: "integer",
                nullable: false,
                defaultValue: 50);

            migrationBuilder.AddColumn<int>(
                name: "CiktiMinimumOgrenci",
                table: "KuralSurumleri",
                type: "integer",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<int>(
                name: "ProgramCiktisiEsigi",
                table: "KuralSurumleri",
                type: "integer",
                nullable: false,
                defaultValue: 50);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CiktiBasariEsigi",
                table: "KuralSurumleri");

            migrationBuilder.DropColumn(
                name: "CiktiMinimumOgrenci",
                table: "KuralSurumleri");

            migrationBuilder.DropColumn(
                name: "ProgramCiktisiEsigi",
                table: "KuralSurumleri");
        }
    }
}
