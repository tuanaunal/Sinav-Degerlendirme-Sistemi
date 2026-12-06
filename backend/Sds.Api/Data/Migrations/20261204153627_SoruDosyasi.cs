using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class SoruDosyasi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SoruDosyalari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SinavId = table.Column<int>(type: "integer", nullable: false),
                    DosyaAdi = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    MimeTuru = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Icerik = table.Column<byte[]>(type: "bytea", nullable: false),
                    YuklemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    YukleyenAdi = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    OneriJson = table.Column<string>(type: "text", nullable: true),
                    OneriCagriId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SoruDosyalari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SoruDosyalari_Sinavlar_SinavId",
                        column: x => x.SinavId,
                        principalTable: "Sinavlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SoruMetinleri",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SinavId = table.Column<int>(type: "integer", nullable: false),
                    SoruNo = table.Column<int>(type: "integer", nullable: false),
                    Metin = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    SeceneklerJson = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SoruMetinleri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SoruMetinleri_Sinavlar_SinavId",
                        column: x => x.SinavId,
                        principalTable: "Sinavlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SoruDosyalari_SinavId",
                table: "SoruDosyalari",
                column: "SinavId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SoruMetinleri_SinavId_SoruNo",
                table: "SoruMetinleri",
                columns: new[] { "SinavId", "SoruNo" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SoruDosyalari");

            migrationBuilder.DropTable(
                name: "SoruMetinleri");
        }
    }
}
