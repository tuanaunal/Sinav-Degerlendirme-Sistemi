using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Bologna : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "Akts",
                table: "Dersler",
                type: "numeric(4,1)",
                precision: 4,
                scale: 1,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Secmeli",
                table: "Dersler",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "TeorikSaat",
                table: "Dersler",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UygulamaSaat",
                table: "Dersler",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ProgramCiktilari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BolumId = table.Column<int>(type: "integer", nullable: false),
                    SiraNo = table.Column<int>(type: "integer", nullable: false),
                    Aciklama = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramCiktilari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProgramCiktilari_Bolumler_BolumId",
                        column: x => x.BolumId,
                        principalTable: "Bolumler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CiktiKatkilari",
                columns: table => new
                {
                    OgrenmeCiktisiId = table.Column<int>(type: "integer", nullable: false),
                    ProgramCiktisiId = table.Column<int>(type: "integer", nullable: false),
                    Duzey = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CiktiKatkilari", x => new { x.OgrenmeCiktisiId, x.ProgramCiktisiId });
                    table.CheckConstraint("CK_CiktiKatkilari_Duzey", "\"Duzey\" BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_CiktiKatkilari_OgrenmeCiktilari_OgrenmeCiktisiId",
                        column: x => x.OgrenmeCiktisiId,
                        principalTable: "OgrenmeCiktilari",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CiktiKatkilari_ProgramCiktilari_ProgramCiktisiId",
                        column: x => x.ProgramCiktisiId,
                        principalTable: "ProgramCiktilari",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CiktiKatkilari_ProgramCiktisiId",
                table: "CiktiKatkilari",
                column: "ProgramCiktisiId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramCiktilari_BolumId_SiraNo",
                table: "ProgramCiktilari",
                columns: new[] { "BolumId", "SiraNo" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CiktiKatkilari");

            migrationBuilder.DropTable(
                name: "ProgramCiktilari");

            migrationBuilder.DropColumn(
                name: "Akts",
                table: "Dersler");

            migrationBuilder.DropColumn(
                name: "Secmeli",
                table: "Dersler");

            migrationBuilder.DropColumn(
                name: "TeorikSaat",
                table: "Dersler");

            migrationBuilder.DropColumn(
                name: "UygulamaSaat",
                table: "Dersler");
        }
    }
}
