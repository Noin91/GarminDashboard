using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GarminDashboard.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261211141212_Trainingstag : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "ManualTarget",
            table: "PlanSession",
            type: "INTEGER",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<int>(
            name: "HrvNormalTo",
            table: "Nights",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<DateOnly>(
            name: "Date",
            table: "Conversations",
            type: "TEXT",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "DayOverrides",
            columns: table => new
            {
                Date = table.Column<DateOnly>(type: "TEXT", nullable: false),
                TrainingPlanId = table.Column<int>(type: "INTEGER", nullable: true),
                PlanSessionId = table.Column<int>(type: "INTEGER", nullable: true),
                Planned = table.Column<string>(type: "TEXT", nullable: false),
                Option = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DayOverrides", x => x.Date);
            });

        migrationBuilder.CreateTable(
            name: "TrainingDays",
            columns: table => new
            {
                Date = table.Column<DateOnly>(type: "TEXT", nullable: false),
                Sleep = table.Column<int>(type: "INTEGER", nullable: true),
                Legs = table.Column<int>(type: "INTEGER", nullable: true),
                Motivation = table.Column<int>(type: "INTEGER", nullable: true),
                Notes = table.Column<string>(type: "TEXT", nullable: false),
                Options = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TrainingDays", x => x.Date);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Conversations_Date",
            table: "Conversations",
            column: "Date",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "DayOverrides");

        migrationBuilder.DropTable(
            name: "TrainingDays");

        migrationBuilder.DropIndex(
            name: "IX_Conversations_Date",
            table: "Conversations");

        migrationBuilder.DropColumn(
            name: "ManualTarget",
            table: "PlanSession");

        migrationBuilder.DropColumn(
            name: "HrvNormalTo",
            table: "Nights");

        migrationBuilder.DropColumn(
            name: "Date",
            table: "Conversations");
    }
}
