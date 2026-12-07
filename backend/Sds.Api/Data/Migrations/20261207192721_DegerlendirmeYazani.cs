using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class DegerlendirmeYazani : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "DegerlendirmeTarihi",
                table: "Sinavlar",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DegerlendirmeYazan",
                table: "Sinavlar",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DegerlendirmeTarihi",
                table: "Sinavlar");

            migrationBuilder.DropColumn(
                name: "DegerlendirmeYazan",
                table: "Sinavlar");
        }
    }
}
