using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class FakulteKapsami : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FakulteId",
                table: "OptikSablonlari",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FakulteId",
                table: "KuralSurumleri",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_OptikSablonlari_FakulteId",
                table: "OptikSablonlari",
                column: "FakulteId");

            migrationBuilder.CreateIndex(
                name: "IX_KuralSurumleri_FakulteId",
                table: "KuralSurumleri",
                column: "FakulteId");

            migrationBuilder.AddForeignKey(
                name: "FK_KuralSurumleri_Fakulteler_FakulteId",
                table: "KuralSurumleri",
                column: "FakulteId",
                principalTable: "Fakulteler",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_OptikSablonlari_Fakulteler_FakulteId",
                table: "OptikSablonlari",
                column: "FakulteId",
                principalTable: "Fakulteler",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_KuralSurumleri_Fakulteler_FakulteId",
                table: "KuralSurumleri");

            migrationBuilder.DropForeignKey(
                name: "FK_OptikSablonlari_Fakulteler_FakulteId",
                table: "OptikSablonlari");

            migrationBuilder.DropIndex(
                name: "IX_OptikSablonlari_FakulteId",
                table: "OptikSablonlari");

            migrationBuilder.DropIndex(
                name: "IX_KuralSurumleri_FakulteId",
                table: "KuralSurumleri");

            migrationBuilder.DropColumn(
                name: "FakulteId",
                table: "OptikSablonlari");

            migrationBuilder.DropColumn(
                name: "FakulteId",
                table: "KuralSurumleri");
        }
    }
}
