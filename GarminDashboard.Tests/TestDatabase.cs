using GarminDashboard.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace GarminDashboard.Tests;

/// <summary>Leere SQLite-Datenbank in einem eigenen Ordner.</summary>
internal sealed class TestDatabase : IDbContextFactory<GarminDbContext>, IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory().FullName;
    private readonly DbContextOptions<GarminDbContext> _options;

    public TestDatabase()
    {
        _options = new DbContextOptionsBuilder<GarminDbContext>()
            .UseSqlite($"Data Source={Path.Combine(_folder, "test.db")};Pooling=False").Options;
        using var db = CreateDbContext();
        db.Database.Migrate();
    }

    public GarminDbContext CreateDbContext() => new(_options);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }
}
