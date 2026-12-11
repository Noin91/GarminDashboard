using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GarminDashboard.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261211132719_Trainingsplan : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "TrainingPlans",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                StartDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                Model = table.Column<string>(type: "TEXT", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TrainingPlans", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PlanWeek",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                TrainingPlanId = table.Column<int>(type: "INTEGER", nullable: false),
                Number = table.Column<int>(type: "INTEGER", nullable: false),
                Start = table.Column<DateOnly>(type: "TEXT", nullable: false),
                Phase = table.Column<string>(type: "TEXT", nullable: false),
                Focus = table.Column<string>(type: "TEXT", nullable: false),
                Recovery = table.Column<bool>(type: "INTEGER", nullable: false),
                TargetHours = table.Column<double>(type: "REAL", nullable: false),
                TargetTss = table.Column<int>(type: "INTEGER", nullable: true),
                Note = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlanWeek", x => x.Id);
                table.ForeignKey(
                    name: "FK_PlanWeek_TrainingPlans_TrainingPlanId",
                    column: x => x.TrainingPlanId,
                    principalTable: "TrainingPlans",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PlanSession",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                PlanWeekId = table.Column<int>(type: "INTEGER", nullable: false),
                Date = table.Column<DateOnly>(type: "TEXT", nullable: false),
                Sport = table.Column<string>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Minutes = table.Column<int>(type: "INTEGER", nullable: false),
                Zone = table.Column<string>(type: "TEXT", nullable: false),
                TargetKind = table.Column<string>(type: "TEXT", nullable: true),
                TargetMin = table.Column<int>(type: "INTEGER", nullable: true),
                TargetMax = table.Column<int>(type: "INTEGER", nullable: true),
                KeySession = table.Column<bool>(type: "INTEGER", nullable: false),
                Optional = table.Column<bool>(type: "INTEGER", nullable: false),
                Description = table.Column<string>(type: "TEXT", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                ActivityId = table.Column<string>(type: "TEXT", nullable: true),
                MatchRejected = table.Column<bool>(type: "INTEGER", nullable: false),
                Steps = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlanSession", x => x.Id);
                table.ForeignKey(
                    name: "FK_PlanSession_PlanWeek_PlanWeekId",
                    column: x => x.PlanWeekId,
                    principalTable: "PlanWeek",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PlanSession_PlanWeekId",
            table: "PlanSession",
            column: "PlanWeekId");

        migrationBuilder.CreateIndex(
            name: "IX_PlanWeek_TrainingPlanId",
            table: "PlanWeek",
            column: "TrainingPlanId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PlanSession");

        migrationBuilder.DropTable(
            name: "PlanWeek");

        migrationBuilder.DropTable(
            name: "TrainingPlans");
    }
}
