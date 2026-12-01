using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class YardimciEgitmen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Gorev",
                table: "DersEgitmenleri",
                type: "integer",
                nullable: false,
                defaultValue: 2);

            // Mevcut eğitmenler: her dersin en eski atanmış (en küçük kullanıcı numaralı) eğitmeni sorumlu, diğerleri yardımcı olur
            migrationBuilder.Sql("""
                UPDATE "DersEgitmenleri" e SET "Gorev" = 1
                WHERE e."KullaniciId" = (SELECT min(x."KullaniciId") FROM "DersEgitmenleri" x WHERE x."DersId" = e."DersId");
                """);

            migrationBuilder.CreateIndex(
                name: "IX_DersEgitmenleri_TekSorumlu",
                table: "DersEgitmenleri",
                column: "DersId",
                unique: true,
                filter: "\"Gorev\" = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DersEgitmenleri_TekSorumlu",
                table: "DersEgitmenleri");

            migrationBuilder.DropColumn(
                name: "Gorev",
                table: "DersEgitmenleri");
        }
    }
}
