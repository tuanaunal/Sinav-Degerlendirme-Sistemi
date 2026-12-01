using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class DegerlendirmePlani : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DegerlendirmeBilesenleri",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DersId = table.Column<int>(type: "integer", nullable: false),
                    Tur = table.Column<int>(type: "integer", nullable: false),
                    Ad = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Agirlik = table.Column<int>(type: "integer", nullable: false),
                    SiraNo = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DegerlendirmeBilesenleri", x => x.Id);
                    table.CheckConstraint("CK_DegerlendirmeBilesenleri_Agirlik", "\"Agirlik\" BETWEEN 1 AND 100");
                    table.ForeignKey(
                        name: "FK_DegerlendirmeBilesenleri_Dersler_DersId",
                        column: x => x.DersId,
                        principalTable: "Dersler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BilesenNotlari",
                columns: table => new
                {
                    BilesenId = table.Column<int>(type: "integer", nullable: false),
                    OgrenciId = table.Column<int>(type: "integer", nullable: false),
                    Puan = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BilesenNotlari", x => new { x.BilesenId, x.OgrenciId });
                    table.CheckConstraint("CK_BilesenNotlari_Puan", "\"Puan\" BETWEEN 0 AND 100");
                    table.ForeignKey(
                        name: "FK_BilesenNotlari_DegerlendirmeBilesenleri_BilesenId",
                        column: x => x.BilesenId,
                        principalTable: "DegerlendirmeBilesenleri",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BilesenNotlari_Ogrenciler_OgrenciId",
                        column: x => x.OgrenciId,
                        principalTable: "Ogrenciler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BilesenNotlari_OgrenciId",
                table: "BilesenNotlari",
                column: "OgrenciId");

            migrationBuilder.CreateIndex(
                name: "IX_DegerlendirmeBilesenleri_DersId_Ad",
                table: "DegerlendirmeBilesenleri",
                columns: new[] { "DersId", "Ad" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BilesenNotlari");

            migrationBuilder.DropTable(
                name: "DegerlendirmeBilesenleri");
        }
    }
}
