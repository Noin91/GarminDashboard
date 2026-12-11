using System.Text.Json;
using GarminDashboard.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace GarminDashboard.Persistence;

/// <summary>Stand der letzten Synchronisation, immer genau eine Zeile.</summary>
public class SyncState
{
    public const int SingleId = 1;

    public int Id { get; set; } = SingleId;
    public DateTime FetchedAt { get; set; }
    public bool IsSampleData { get; set; }
}

public class GarminDbContext(DbContextOptions<GarminDbContext> options) : DbContext(options)
{
    public DbSet<Night> Nights => Set<Night>();
    public DbSet<TrainingActivity> Activities => Set<TrainingActivity>();
    public DbSet<SyncState> SyncStates => Set<SyncState>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configuration)
    {
        // Dauern als Sekunden, damit SQLite damit rechnen und sortieren kann.
        configuration.Properties<TimeSpan>().HaveConversion<SecondsConverter>();
        configuration.Properties<Sport>().HaveConversion<string>();
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Night>().HasKey(n => n.Date);
        model.Entity<SyncState>().Property(s => s.Id).ValueGeneratedNever();

        var activity = model.Entity<TrainingActivity>();
        activity.HasKey(a => a.Id);
        activity.HasIndex(a => a.Start);
        // Intervalle werden nur zusammen mit ihrer Aktivität gelesen, deshalb JSON.
        activity.Property(a => a.Intervals).HasConversion(
            list => ToJson(list),
            json => FromJson(json),
            new ValueComparer<IReadOnlyList<Interval>>(
                (a, b) => ToJson(a) == ToJson(b),
                list => ToJson(list).GetHashCode(),
                list => list));
    }

    private static string ToJson(IReadOnlyList<Interval>? list) =>
        JsonSerializer.Serialize(list, JsonSerializerOptions.Default);

    private static IReadOnlyList<Interval> FromJson(string json) =>
        JsonSerializer.Deserialize<List<Interval>>(json, JsonSerializerOptions.Default) ?? [];

    private class SecondsConverter() : ValueConverter<TimeSpan, long>(
        value => (long)value.TotalSeconds,
        seconds => TimeSpan.FromSeconds(seconds));
}
