using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GarminDashboard.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261211104534_Distanz : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "Distance",
            table: "Activities",
            type: "INTEGER",
            nullable: true);

        // Letzten Sync zurückdatieren: Der nächste holt dann alle Trainings
        // und ergänzt die Distanz der schon gespeicherten.
        migrationBuilder.Sql("UPDATE SyncStates SET FetchedAt = datetime('now', 'localtime', '-90 days')");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Distance",
            table: "Activities");
    }
}
