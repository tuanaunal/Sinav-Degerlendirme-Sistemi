using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class DegerlendirmeYzTaslagi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "DegerlendirmeYzCagriId",
                table: "Sinavlar",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DegerlendirmeYzModeli",
                table: "Sinavlar",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DegerlendirmeYzCagriId",
                table: "Sinavlar");

            migrationBuilder.DropColumn(
                name: "DegerlendirmeYzModeli",
                table: "Sinavlar");
        }
    }
}
