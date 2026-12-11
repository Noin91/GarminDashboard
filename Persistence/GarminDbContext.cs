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
}

public class GarminDbContext(DbContextOptions<GarminDbContext> options) : DbContext(options)
{
    public DbSet<Night> Nights => Set<Night>();
    public DbSet<TrainingActivity> Activities => Set<TrainingActivity>();
    public DbSet<SyncState> SyncStates => Set<SyncState>();
    public DbSet<Profile> Profiles => Set<Profile>();
    public DbSet<ModelChoice> ModelChoices => Set<ModelChoice>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
    public DbSet<ApiUsage> ApiUsages => Set<ApiUsage>();
    public DbSet<Season> Seasons => Set<Season>();
    public DbSet<TrainingPlan> TrainingPlans => Set<TrainingPlan>();
    public DbSet<TrainingDay> TrainingDays => Set<TrainingDay>();
    public DbSet<DayOverride> DayOverrides => Set<DayOverride>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configuration)
    {
        // Dauern als Sekunden, damit SQLite damit rechnen und sortieren kann.
        configuration.Properties<TimeSpan>().HaveConversion<SecondsConverter>();
        configuration.Properties<Sport>().HaveConversion<string>();
        configuration.Properties<EventType>().HaveConversion<string>();
        configuration.Properties<EventPriority>().HaveConversion<string>();
        configuration.Properties<DatePrecision>().HaveConversion<string>();
        configuration.Properties<PlanStatus>().HaveConversion<string>();
        configuration.Properties<PlanSessionStatus>().HaveConversion<string>();
        configuration.Properties<TargetKind>().HaveConversion<string>();
        configuration.Properties<DayOfWeek>().HaveConversion<string>();
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Night>().HasKey(n => n.Date);
        model.Entity<SyncState>().Property(s => s.Id).ValueGeneratedNever();

        var activity = model.Entity<TrainingActivity>();
        activity.HasKey(a => a.Id);
        activity.HasIndex(a => a.Start);
        // Intervalle werden nur zusammen mit ihrer Aktivität gelesen, deshalb JSON.
        activity.Property(a => a.Intervals).HasConversion(new JsonConverter<Interval>(), new JsonComparer<Interval>());

        model.Entity<Profile>().Property(p => p.Id).ValueGeneratedNever();
        model.Entity<ModelChoice>().Property(c => c.Id).ValueGeneratedNever();
        model.Entity<Conversation>().HasIndex(c => c.TrainingPlanId).IsUnique();
        model.Entity<Conversation>().HasIndex(c => c.Date).IsUnique();
        model.Entity<ChatMessage>().HasIndex(m => m.ConversationId);
        model.Entity<ApiUsage>().HasIndex(u => u.At);

        // Beim Löschen eines Saisonplans verschwinden alle seine Einträge mit.
        var season = model.Entity<Season>();
        season.HasMany(s => s.Phases).WithOne().HasForeignKey(p => p.SeasonId);
        season.HasMany(s => s.Events).WithOne().HasForeignKey(e => e.SeasonId);
        season.HasMany(s => s.Targets).WithOne().HasForeignKey(t => t.SeasonId);
        season.HasMany(s => s.Rules).WithOne().HasForeignKey(r => r.SeasonId);
        var plan = model.Entity<TrainingPlan>();
        plan.HasMany(p => p.Weeks).WithOne().HasForeignKey(w => w.TrainingPlanId);
        plan.Ignore(p => p.Sessions);
        model.Entity<PlanWeek>().HasMany(w => w.Sessions).WithOne().HasForeignKey(s => s.PlanWeekId);
        var session = model.Entity<PlanSession>();
        session.Ignore(s => s.Target);
        session.Property(s => s.Steps).HasConversion(new JsonConverter<WorkoutStep>(), new JsonComparer<WorkoutStep>());

        var day = model.Entity<TrainingDay>();
        day.HasKey(d => d.Date);
        day.Property(d => d.Options).HasConversion(new JsonConverter<DayOption>(), new JsonComparer<DayOption>());
        var selected = model.Entity<DayOverride>();
        selected.HasKey(o => o.Date);
        selected.Property(o => o.Option).HasConversion(
            option => JsonSerializer.Serialize(option, JsonSerializerOptions.Default),
            json => JsonSerializer.Deserialize<DayOption>(json, JsonSerializerOptions.Default)!);

        model.Entity<SeasonTarget>().Ignore(t => t.Progress);
    }

    private static string ToJson<T>(IReadOnlyList<T>? list) =>
        JsonSerializer.Serialize(list, JsonSerializerOptions.Default);

    private static IReadOnlyList<T> FromJson<T>(string json) =>
        JsonSerializer.Deserialize<List<T>>(json, JsonSerializerOptions.Default) ?? [];

    private class JsonConverter<T>() : ValueConverter<IReadOnlyList<T>, string>(
        list => ToJson(list), json => FromJson<T>(json));

    private class JsonComparer<T>() : ValueComparer<IReadOnlyList<T>>(
        (a, b) => ToJson(a) == ToJson(b), list => ToJson(list).GetHashCode(), list => list);

    private class SecondsConverter() : ValueConverter<TimeSpan, long>(
        value => (long)value.TotalSeconds,
        seconds => TimeSpan.FromSeconds(seconds));
}
