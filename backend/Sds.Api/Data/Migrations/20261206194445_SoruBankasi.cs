using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class SoruBankasi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BankaSorulari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DersKodu = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    BolumId = table.Column<int>(type: "integer", nullable: false),
                    Tur = table.Column<int>(type: "integer", nullable: false),
                    Metin = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    Parmakizi = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    SeceneklerJson = table.Column<string>(type: "text", nullable: true),
                    DogruCevap = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    Konu = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    Notlar = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    OlusturanAdi = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankaSorulari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BankaSorulari_Bolumler_BolumId",
                        column: x => x.BolumId,
                        principalTable: "Bolumler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SoruKullanimlari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BankaSorusuId = table.Column<int>(type: "integer", nullable: false),
                    SinavId = table.Column<int>(type: "integer", nullable: false),
                    SoruNo = table.Column<int>(type: "integer", nullable: false),
                    EklemeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SoruKullanimlari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SoruKullanimlari_BankaSorulari_BankaSorusuId",
                        column: x => x.BankaSorusuId,
                        principalTable: "BankaSorulari",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SoruKullanimlari_Sinavlar_SinavId",
                        column: x => x.SinavId,
                        principalTable: "Sinavlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BankaSorulari_BolumId",
                table: "BankaSorulari",
                column: "BolumId");

            migrationBuilder.CreateIndex(
                name: "IX_BankaSorulari_DersKodu_Parmakizi",
                table: "BankaSorulari",
                columns: new[] { "DersKodu", "Parmakizi" });

            migrationBuilder.CreateIndex(
                name: "IX_SoruKullanimlari_BankaSorusuId",
                table: "SoruKullanimlari",
                column: "BankaSorusuId");

            migrationBuilder.CreateIndex(
                name: "IX_SoruKullanimlari_SinavId_SoruNo",
                table: "SoruKullanimlari",
                columns: new[] { "SinavId", "SoruNo" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SoruKullanimlari");

            migrationBuilder.DropTable(
                name: "BankaSorulari");
        }
    }
}
