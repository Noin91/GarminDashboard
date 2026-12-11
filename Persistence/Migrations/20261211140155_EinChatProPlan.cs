using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GarminDashboard.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261211140155_EinChatProPlan : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Workouts");

        migrationBuilder.AddColumn<int>(
            name: "TrainingPlanId",
            table: "Conversations",
            type: "INTEGER",
            nullable: true);

        // Jedes Gespräch dem Plan zuordnen, der damals aktiv war. Gespeichert wird es erst nach dem Plan.
        migrationBuilder.Sql("""
            UPDATE Conversations SET TrainingPlanId = (
                SELECT p.Id FROM TrainingPlans p WHERE p.CreatedAt <= Conversations.StartedAt
                ORDER BY p.CreatedAt DESC, p.Id DESC LIMIT 1)
            """);
        // Mehrere Gespräche zum selben Plan zusammenlegen.
        migrationBuilder.Sql("""
            UPDATE ChatMessages SET ConversationId = (
                SELECT MIN(k.Id) FROM Conversations k JOIN Conversations c ON c.TrainingPlanId = k.TrainingPlanId
                WHERE c.Id = ChatMessages.ConversationId)
            WHERE ConversationId IN (SELECT Id FROM Conversations WHERE TrainingPlanId IS NOT NULL)
            """);
        migrationBuilder.Sql("""
            DELETE FROM Conversations WHERE TrainingPlanId IS NOT NULL
            AND Id NOT IN (SELECT MIN(Id) FROM Conversations WHERE TrainingPlanId IS NOT NULL GROUP BY TrainingPlanId)
            """);
        // Direkt aufeinanderfolgende gleiche Nachrichten sind Duplikate, denn Fragen und Antworten wechseln sich ab.
        migrationBuilder.Sql("""
            DELETE FROM ChatMessages WHERE Id IN (
                SELECT m.Id FROM ChatMessages m JOIN ChatMessages p ON p.Id = (
                    SELECT MAX(q.Id) FROM ChatMessages q WHERE q.ConversationId = m.ConversationId AND q.Id < m.Id)
                WHERE p.FromUser = m.FromUser AND p.Content = m.Content)
            """);

        migrationBuilder.CreateIndex(
            name: "IX_Conversations_TrainingPlanId",
            table: "Conversations",
            column: "TrainingPlanId",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Conversations_TrainingPlanId",
            table: "Conversations");

        migrationBuilder.DropColumn(
            name: "TrainingPlanId",
            table: "Conversations");

        migrationBuilder.CreateTable(
            name: "Workouts",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Date = table.Column<DateOnly>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Reason = table.Column<string>(type: "TEXT", nullable: false),
                Sport = table.Column<string>(type: "TEXT", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                Steps = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Workouts", x => x.Id);
            });
    }
}
