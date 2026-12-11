using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GarminDashboard.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261211103349_Trainingskalorien : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "Calories",
            table: "Activities",
            type: "INTEGER",
            nullable: true);

        // Letzten Sync zurückdatieren: Der nächste holt dann wieder 90 Tage
        // und ergänzt die Kalorien der schon gespeicherten Trainings.
        migrationBuilder.Sql("UPDATE SyncStates SET FetchedAt = datetime('now', 'localtime', '-90 days')");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Calories",
            table: "Activities");
    }
}
