using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class KarmaSinav : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Klasik",
                table: "SinavSorulari",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "KlasikNotlarYuklendi",
                table: "Sinavlar",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "KlasikSoruSayisi",
                table: "Sinavlar",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Klasik",
                table: "SinavSorulari");

            migrationBuilder.DropColumn(
                name: "KlasikNotlarYuklendi",
                table: "Sinavlar");

            migrationBuilder.DropColumn(
                name: "KlasikSoruSayisi",
                table: "Sinavlar");
        }
    }
}
