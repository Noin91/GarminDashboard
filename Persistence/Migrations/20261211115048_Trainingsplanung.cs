using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GarminDashboard.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261211115048_Trainingsplanung : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<double>(
            name: "IntensityFactor",
            table: "Activities",
            type: "REAL",
            nullable: true);

        migrationBuilder.AddColumn<double>(
            name: "TrainingStressScore",
            table: "Activities",
            type: "REAL",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "ApiUsages",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                At = table.Column<DateTime>(type: "TEXT", nullable: false),
                Model = table.Column<string>(type: "TEXT", nullable: false),
                InputTokens = table.Column<long>(type: "INTEGER", nullable: false),
                OutputTokens = table.Column<long>(type: "INTEGER", nullable: false),
                CacheReadTokens = table.Column<long>(type: "INTEGER", nullable: false),
                CacheWriteTokens = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ApiUsages", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ChatMessages",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                ConversationId = table.Column<int>(type: "INTEGER", nullable: false),
                FromUser = table.Column<bool>(type: "INTEGER", nullable: false),
                Text = table.Column<string>(type: "TEXT", nullable: false),
                Content = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ChatMessages", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Conversations",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                StartedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Conversations", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ModelChoices",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false),
                PlanningModel = table.Column<string>(type: "TEXT", nullable: true),
                ChatModel = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ModelChoices", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Profiles",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false),
                MaxHeartRate = table.Column<int>(type: "INTEGER", nullable: true),
                Ftp = table.Column<int>(type: "INTEGER", nullable: true),
                FtpTestDate = table.Column<DateOnly>(type: "TEXT", nullable: true),
                Sports = table.Column<string>(type: "TEXT", nullable: false),
                Appointments = table.Column<string>(type: "TEXT", nullable: false),
                Minutes = table.Column<string>(type: "TEXT", nullable: false),
                Goal = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Profiles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Workouts",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Sport = table.Column<string>(type: "TEXT", nullable: false),
                Date = table.Column<DateOnly>(type: "TEXT", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                Reason = table.Column<string>(type: "TEXT", nullable: false),
                Steps = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Workouts", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ApiUsages_At",
            table: "ApiUsages",
            column: "At");

        migrationBuilder.CreateIndex(
            name: "IX_ChatMessages_ConversationId",
            table: "ChatMessages",
            column: "ConversationId");

        // Letzten Sync zurückdatieren, aber nie nach vorn: Der nächste ergänzt
        // IF und TSS der letzten 14 Tage.
        migrationBuilder.Sql(
            "UPDATE SyncStates SET FetchedAt = min(FetchedAt, datetime('now', 'localtime', '-14 days'))");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ApiUsages");

        migrationBuilder.DropTable(
            name: "ChatMessages");

        migrationBuilder.DropTable(
            name: "Conversations");

        migrationBuilder.DropTable(
            name: "ModelChoices");

        migrationBuilder.DropTable(
            name: "Profiles");

        migrationBuilder.DropTable(
            name: "Workouts");

        migrationBuilder.DropColumn(
            name: "IntensityFactor",
            table: "Activities");

        migrationBuilder.DropColumn(
            name: "TrainingStressScore",
            table: "Activities");
    }
}
