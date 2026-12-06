using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class IyilestirmeOnerileri : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "IyilestirmeOnerileri",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SinavId = table.Column<int>(type: "integer", nullable: false),
                    Sira = table.Column<int>(type: "integer", nullable: false),
                    Tur = table.Column<int>(type: "integer", nullable: false),
                    Baslik = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Metin = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    DayanaklarJson = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    OgretimElemaniYazdi = table.Column<bool>(type: "boolean", nullable: false),
                    YzCagriId = table.Column<long>(type: "bigint", nullable: true),
                    Model = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Tutarli = table.Column<bool>(type: "boolean", nullable: false),
                    TutarlilikNotu = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Durum = table.Column<int>(type: "integer", nullable: false),
                    DuzenlenmisMetin = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    KararVeren = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    KararTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IyilestirmeOnerileri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IyilestirmeOnerileri_Sinavlar_SinavId",
                        column: x => x.SinavId,
                        principalTable: "Sinavlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_IyilestirmeOnerileri_SinavId_Sira",
                table: "IyilestirmeOnerileri",
                columns: new[] { "SinavId", "Sira" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "IyilestirmeOnerileri");
        }
    }
}
