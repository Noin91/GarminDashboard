using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GarminDashboard.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261211085248_Start : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Activities",
            columns: table => new
            {
                Id = table.Column<string>(type: "TEXT", nullable: false),
                Start = table.Column<DateTime>(type: "TEXT", nullable: false),
                Sport = table.Column<string>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Duration = table.Column<long>(type: "INTEGER", nullable: false),
                AveragePower = table.Column<int>(type: "INTEGER", nullable: true),
                NormalizedPower = table.Column<int>(type: "INTEGER", nullable: true),
                AverageHeartRate = table.Column<int>(type: "INTEGER", nullable: true),
                MaxHeartRate = table.Column<int>(type: "INTEGER", nullable: true),
                Cadence = table.Column<int>(type: "INTEGER", nullable: true),
                Intervals = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Activities", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Nights",
            columns: table => new
            {
                Date = table.Column<DateOnly>(type: "TEXT", nullable: false),
                FellAsleep = table.Column<DateTime>(type: "TEXT", nullable: true),
                WokeUp = table.Column<DateTime>(type: "TEXT", nullable: true),
                Duration = table.Column<long>(type: "INTEGER", nullable: true),
                Deep = table.Column<long>(type: "INTEGER", nullable: true),
                Light = table.Column<long>(type: "INTEGER", nullable: true),
                Rem = table.Column<long>(type: "INTEGER", nullable: true),
                Awake = table.Column<long>(type: "INTEGER", nullable: true),
                RestlessMoments = table.Column<int>(type: "INTEGER", nullable: true),
                SleepScore = table.Column<int>(type: "INTEGER", nullable: true),
                Stress = table.Column<int>(type: "INTEGER", nullable: true),
                Hrv = table.Column<int>(type: "INTEGER", nullable: true),
                HrvStatus = table.Column<string>(type: "TEXT", nullable: true),
                BodyBatteryMorning = table.Column<int>(type: "INTEGER", nullable: true),
                BodyBatteryCharged = table.Column<int>(type: "INTEGER", nullable: true),
                TrainingReadiness = table.Column<int>(type: "INTEGER", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Nights", x => x.Date);
            });

        migrationBuilder.CreateTable(
            name: "SyncStates",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false),
                FetchedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                IsSampleData = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SyncStates", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Activities_Start",
            table: "Activities",
            column: "Start");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Activities");

        migrationBuilder.DropTable(
            name: "Nights");

        migrationBuilder.DropTable(
            name: "SyncStates");
    }
}
