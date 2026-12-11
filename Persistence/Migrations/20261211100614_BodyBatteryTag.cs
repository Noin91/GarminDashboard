using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GarminDashboard.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261211100614_BodyBatteryTag : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Bisher eine eigene Berechnung der Nacht, ab jetzt der Tageswert von Garmin.
        migrationBuilder.Sql("UPDATE Nights SET BodyBatteryCharged = NULL");

        migrationBuilder.AddColumn<int>(
            name: "BodyBatteryCurrent",
            table: "Nights",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "BodyBatteryDrained",
            table: "Nights",
            type: "INTEGER",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "BodyBatteryCurrent",
            table: "Nights");

        migrationBuilder.DropColumn(
            name: "BodyBatteryDrained",
            table: "Nights");
    }
}
