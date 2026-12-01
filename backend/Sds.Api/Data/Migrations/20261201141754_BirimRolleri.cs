using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class BirimRolleri : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FakulteId",
                table: "Kullanicilar",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Kullanicilar_FakulteId",
                table: "Kullanicilar",
                column: "FakulteId");

            migrationBuilder.AddForeignKey(
                name: "FK_Kullanicilar_Fakulteler_FakulteId",
                table: "Kullanicilar",
                column: "FakulteId",
                principalTable: "Fakulteler",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Kullanicilar_Fakulteler_FakulteId",
                table: "Kullanicilar");

            migrationBuilder.DropIndex(
                name: "IX_Kullanicilar_FakulteId",
                table: "Kullanicilar");

            migrationBuilder.DropColumn(
                name: "FakulteId",
                table: "Kullanicilar");
        }
    }
}
