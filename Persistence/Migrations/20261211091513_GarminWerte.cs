using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GarminDashboard.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261211091513_GarminWerte : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Kein Umbenennen: Die alten Werte bedeuten etwas anderes.
        migrationBuilder.DropColumn(
            name: "TrainingReadiness",
            table: "Nights");

        migrationBuilder.AddColumn<int>(
            name: "HrvNormalFrom",
            table: "Nights",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "DayStress",
            table: "Nights",
            type: "INTEGER",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "DayStress",
            table: "Nights");

        // Kein Umbenennen: Die alten Werte bedeuten etwas anderes.
        migrationBuilder.DropColumn(
            name: "HrvNormalFrom",
            table: "Nights");

        migrationBuilder.AddColumn<int>(
            name: "TrainingReadiness",
            table: "Nights",
            type: "INTEGER",
            nullable: true);
    }
}
