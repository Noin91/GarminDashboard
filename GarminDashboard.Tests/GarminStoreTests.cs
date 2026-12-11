using GarminDashboard.Persistence;
using GarminDashboard.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GarminDashboard.Tests;

public sealed class GarminStoreTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 1, 20, 6, 24, 0);
    private readonly string _folder = Directory.CreateTempSubdirectory().FullName;
    private readonly GarminStore _store;

    public GarminStoreTests()
    {
        var factory = new Factory(new DbContextOptionsBuilder<GarminDbContext>()
            .UseSqlite($"Data Source={Path.Combine(_folder, "test.db")};Pooling=False").Options);
        using var db = factory.CreateDbContext();
        db.Database.Migrate();
        _store = new GarminStore(factory);
    }

    [Fact]
    public async Task Ohne_Synchronisation_gibt_es_keine_Daten() => Assert.Null(await _store.LoadAsync());

    [Fact]
    public async Task Alle_Werte_ueberstehen_Speichern_und_Laden()
    {
        var data = await new MockGarminClient().GetSnapshotAsync();
        await _store.SaveAsync(data);
        var loaded = (await _store.LoadAsync())!;

        Assert.Equal(data.FetchedAt, loaded.FetchedAt);
        Assert.Equal(data.LastSevenNights, loaded.LastSevenNights);
        var export = new ClaudeExportService();
        Assert.Equal(export.Build(data), export.Build(loaded));
    }

    [Fact]
    public async Task Erneutes_Synchronisieren_aktualisiert_statt_zu_verdoppeln()
    {
        var day = new DateOnly(2026, 1, 20);
        await _store.SaveAsync(Snapshot(new Night(day) { Hrv = 50 }));
        await _store.SaveAsync(Snapshot(new Night(day) { Hrv = 55 }));

        Assert.Equal(55, Assert.Single((await _store.LoadAsync())!.Nights).Hrv);
    }

    [Fact]
    public async Task Aeltere_Naechte_bleiben_erhalten_zaehlen_aber_nicht_zur_Woche()
    {
        await _store.SaveAsync(Snapshot(new Night(new DateOnly(2026, 1, 13)) { Hrv = 40 }));
        await _store.SaveAsync(Snapshot(new Night(new DateOnly(2026, 1, 20)) { Hrv = 55 }));

        var loaded = (await _store.LoadAsync())!;
        Assert.Equal(2, loaded.Nights.Count);
        Assert.Equal(new DateOnly(2026, 1, 20), Assert.Single(loaded.LastSevenNights).Date);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }

    private static GarminSnapshot Snapshot(Night night) => new(Now, false, [night], []);

    private class Factory(DbContextOptions<GarminDbContext> options) : IDbContextFactory<GarminDbContext>
    {
        public GarminDbContext CreateDbContext() => new(options);
    }
}
