using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GarminDashboard.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261211131256_Saison : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameColumn(
            name: "Goal",
            table: "Profiles",
            newName: "Notes");

        migrationBuilder.CreateTable(
            name: "Seasons",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Motto = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Seasons", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "SeasonEvent",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Type = table.Column<string>(type: "TEXT", nullable: false),
                Priority = table.Column<string>(type: "TEXT", nullable: false),
                Optional = table.Column<bool>(type: "INTEGER", nullable: false),
                DateFrom = table.Column<DateOnly>(type: "TEXT", nullable: false),
                DateTo = table.Column<DateOnly>(type: "TEXT", nullable: false),
                DatePrecision = table.Column<string>(type: "TEXT", nullable: false),
                DistanceKm = table.Column<double>(type: "REAL", nullable: true),
                ElevationM = table.Column<double>(type: "REAL", nullable: true),
                Organizer = table.Column<string>(type: "TEXT", nullable: false),
                Notes = table.Column<string>(type: "TEXT", nullable: false),
                Done = table.Column<DateOnly>(type: "TEXT", nullable: true),
                SeasonId = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SeasonEvent", x => x.Id);
                table.ForeignKey(
                    name: "FK_SeasonEvent_Seasons_SeasonId",
                    column: x => x.SeasonId,
                    principalTable: "Seasons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "SeasonPhase",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                From = table.Column<DateOnly>(type: "TEXT", nullable: false),
                To = table.Column<DateOnly>(type: "TEXT", nullable: false),
                Focus = table.Column<string>(type: "TEXT", nullable: false),
                SeasonId = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SeasonPhase", x => x.Id);
                table.ForeignKey(
                    name: "FK_SeasonPhase_Seasons_SeasonId",
                    column: x => x.SeasonId,
                    principalTable: "Seasons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "SeasonRule",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Key = table.Column<string>(type: "TEXT", nullable: false),
                Text = table.Column<string>(type: "TEXT", nullable: false),
                Weekday = table.Column<string>(type: "TEXT", nullable: true),
                EasyShare = table.Column<double>(type: "REAL", nullable: true),
                Threshold = table.Column<double>(type: "REAL", nullable: true),
                SeasonId = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SeasonRule", x => x.Id);
                table.ForeignKey(
                    name: "FK_SeasonRule_Seasons_SeasonId",
                    column: x => x.SeasonId,
                    principalTable: "Seasons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "SeasonTarget",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Metric = table.Column<string>(type: "TEXT", nullable: false),
                Label = table.Column<string>(type: "TEXT", nullable: false),
                Start = table.Column<double>(type: "REAL", nullable: true),
                Current = table.Column<double>(type: "REAL", nullable: true),
                GoalMin = table.Column<double>(type: "REAL", nullable: true),
                GoalMax = table.Column<double>(type: "REAL", nullable: true),
                ByDate = table.Column<DateOnly>(type: "TEXT", nullable: true),
                SeasonId = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SeasonTarget", x => x.Id);
                table.ForeignKey(
                    name: "FK_SeasonTarget_Seasons_SeasonId",
                    column: x => x.SeasonId,
                    principalTable: "Seasons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_SeasonEvent_SeasonId",
            table: "SeasonEvent",
            column: "SeasonId");

        migrationBuilder.CreateIndex(
            name: "IX_SeasonPhase_SeasonId",
            table: "SeasonPhase",
            column: "SeasonId");

        migrationBuilder.CreateIndex(
            name: "IX_SeasonRule_SeasonId",
            table: "SeasonRule",
            column: "SeasonId");

        migrationBuilder.CreateIndex(
            name: "IX_SeasonTarget_SeasonId",
            table: "SeasonTarget",
            column: "SeasonId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "SeasonEvent");

        migrationBuilder.DropTable(
            name: "SeasonPhase");

        migrationBuilder.DropTable(
            name: "SeasonRule");

        migrationBuilder.DropTable(
            name: "SeasonTarget");

        migrationBuilder.DropTable(
            name: "Seasons");

        migrationBuilder.RenameColumn(
            name: "Notes",
            table: "Profiles",
            newName: "Goal");
    }
}
