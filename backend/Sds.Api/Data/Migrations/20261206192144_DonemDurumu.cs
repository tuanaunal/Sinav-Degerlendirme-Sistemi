using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class DonemDurumu : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Durum",
                table: "AkademikDonemler",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<DateTime>(
                name: "DurumTarihi",
                table: "AkademikDonemler",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DurumuDegistiren",
                table: "AkademikDonemler",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Durum",
                table: "AkademikDonemler");

            migrationBuilder.DropColumn(
                name: "DurumTarihi",
                table: "AkademikDonemler");

            migrationBuilder.DropColumn(
                name: "DurumuDegistiren",
                table: "AkademikDonemler");
        }
    }
}
