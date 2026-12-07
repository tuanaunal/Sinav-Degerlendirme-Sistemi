using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class CopKutusuVeKvkk : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Sinavlar_DersId_Tur",
                table: "Sinavlar");

            migrationBuilder.DropIndex(
                name: "IX_Dersler_Kod_AkademikYil_Donem_OgretimTuru",
                table: "Dersler");

            migrationBuilder.AddColumn<string>(
                name: "SilenAdi",
                table: "Sinavlar",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SilinmeTarihi",
                table: "Sinavlar",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AnonimlestirmeTarihi",
                table: "Ogrenciler",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SilenAdi",
                table: "Dersler",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SilinmeTarihi",
                table: "Dersler",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Sinavlar_DersId_Tur",
                table: "Sinavlar",
                columns: new[] { "DersId", "Tur" },
                unique: true,
                filter: "\"SilinmeTarihi\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Dersler_Kod_AkademikYil_Donem_OgretimTuru",
                table: "Dersler",
                columns: new[] { "Kod", "AkademikYil", "Donem", "OgretimTuru" },
                unique: true,
                filter: "\"SilinmeTarihi\" IS NULL");

            // KVKK: not geçmişi değiştirilemez; tek istisna öğrenci kimliğinin (numara + ad) anonim değerlere çevrilmesidir.
            // Diğer tüm sütunlar aynı kalmak zorundadır; silme her zaman yasaktır.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION not_degisikligi_degistirilemez() RETURNS trigger AS $$
                BEGIN
                    IF TG_OP = 'UPDATE'
                       AND NEW."OgrenciNo" = 'ANON-' || lpad(NEW."OgrenciId"::text, 7, '0')
                       AND NEW."AdSoyad" = 'Anonimleştirilmiş Öğrenci'
                       AND (to_jsonb(NEW) - 'OgrenciNo' - 'AdSoyad') = (to_jsonb(OLD) - 'OgrenciNo' - 'AdSoyad') THEN
                        RETURN NEW;
                    END IF;
                    RAISE EXCEPTION 'Not değişikliği kayıtları değiştirilemez veya silinemez.';
                END;
                $$ LANGUAGE plpgsql;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Sinavlar_DersId_Tur",
                table: "Sinavlar");

            migrationBuilder.DropIndex(
                name: "IX_Dersler_Kod_AkademikYil_Donem_OgretimTuru",
                table: "Dersler");

            migrationBuilder.DropColumn(
                name: "SilenAdi",
                table: "Sinavlar");

            migrationBuilder.DropColumn(
                name: "SilinmeTarihi",
                table: "Sinavlar");

            migrationBuilder.DropColumn(
                name: "AnonimlestirmeTarihi",
                table: "Ogrenciler");

            migrationBuilder.DropColumn(
                name: "SilenAdi",
                table: "Dersler");

            migrationBuilder.DropColumn(
                name: "SilinmeTarihi",
                table: "Dersler");

            migrationBuilder.CreateIndex(
                name: "IX_Sinavlar_DersId_Tur",
                table: "Sinavlar",
                columns: new[] { "DersId", "Tur" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Dersler_Kod_AkademikYil_Donem_OgretimTuru",
                table: "Dersler",
                columns: new[] { "Kod", "AkademikYil", "Donem", "OgretimTuru" },
                unique: true);

            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION not_degisikligi_degistirilemez() RETURNS trigger AS $$
                BEGIN
                    RAISE EXCEPTION 'Not değişikliği kayıtları değiştirilemez veya silinemez.';
                END;
                $$ LANGUAGE plpgsql;
                """);
        }
    }
}
