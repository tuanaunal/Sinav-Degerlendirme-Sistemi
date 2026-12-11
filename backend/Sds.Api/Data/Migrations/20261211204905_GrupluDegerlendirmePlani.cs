using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class GrupluDegerlendirmePlani : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AraGrupAgirligi",
                table: "Dersler",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Grup",
                table: "DegerlendirmeBilesenleri",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AraGrupAgirligi",
                table: "Dersler");

            migrationBuilder.DropColumn(
                name: "Grup",
                table: "DegerlendirmeBilesenleri");
        }
    }
}
