using GarminDashboard.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace GarminDashboard.Tests;

public class ChatMigrationTests
{
    [Fact]
    public void Gespraeche_eines_Plans_werden_ohne_Duplikate_zusammengelegt()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var db = new GarminDbContext(new DbContextOptionsBuilder<GarminDbContext>().UseSqlite(connection).Options);
        var migrator = db.GetService<IMigrator>();
        migrator.Migrate(db.Database.GetMigrations().Single(m => m.EndsWith("_Trainingsplan")));
        db.Database.ExecuteSqlRaw("""
            INSERT INTO TrainingPlans VALUES (1,'2026-01-10 10:00:00','2026-01-12','m','Archived'), (2,'2026-02-10 10:00:00','2026-02-16','m','Active');
            INSERT INTO Conversations VALUES (1,'2026-01-01 08:00:00'), (2,'2026-01-10 10:01:00'), (3,'2026-01-11 08:00:00'), (4,'2026-02-10 10:01:00');
            INSERT INTO ChatMessages(Id,ConversationId,FromUser,Text,Content) VALUES
                (1,1,1,'vorher','a'), (2,2,1,'Frage','b'), (3,2,1,'Frage','b'), (4,2,0,'Antwort','c'),
                (5,3,1,'Frage','b'), (6,3,0,'Neu','d'), (7,4,1,'Plan 2','e');
            """);

        migrator.Migrate();

        Assert.Equal([(1, null), (2, 1), (4, (int?)2)], db.Conversations.OrderBy(c => c.Id).Select(c => new { c.Id, c.TrainingPlanId })
            .AsEnumerable().Select(c => (c.Id, c.TrainingPlanId)));
        // Nur die direkte Wiederholung verschwindet, dieselbe Frage später bleibt.
        Assert.Equal([2, 4, 5, 6], db.ChatMessages.Where(m => m.ConversationId == 2).OrderBy(m => m.Id).Select(m => m.Id));
    }
}
