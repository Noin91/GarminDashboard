using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GarminDashboard.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261211101426_OhneBeispieldaten : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "IsSampleData",
            table: "SyncStates");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "IsSampleData",
            table: "SyncStates",
            type: "INTEGER",
            nullable: false,
            defaultValue: false);
    }
}
