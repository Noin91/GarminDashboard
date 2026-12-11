using GarminDashboard.Services;
using Microsoft.EntityFrameworkCore;

namespace GarminDashboard.Persistence;

/// <summary>Liest und schreibt Selbstcheck, Vorschläge und Auswahl je Tag in SQLite.</summary>
public class DayStore(IDbContextFactory<GarminDbContext> contexts)
{
    // Selbstcheck und Vorschläge können gleichzeitig eintreffen und teilen sich eine Zeile.
    private readonly SemaphoreSlim _saving = new(1, 1);

    public async Task<TrainingDay> LoadAsync(DateOnly date)
    {
        await using var db = await contexts.CreateDbContextAsync();
        return await db.TrainingDays.AsNoTracking().SingleOrDefaultAsync(d => d.Date == date) ?? new TrainingDay { Date = date };
    }

    public Task SaveCheckAsync(TrainingDay check) => ChangeAsync(check.Date, day =>
        (day.Sleep, day.Legs, day.Motivation, day.Notes) = (check.Sleep, check.Legs, check.Motivation, check.Notes.Trim()));

    public Task SaveOptionsAsync(DateOnly date, IReadOnlyList<DayOption> options) => ChangeAsync(date, day => day.Options = options);

    public async Task<List<DayOverride>> LoadOverridesAsync(DateOnly from, DateOnly to)
    {
        await using var db = await contexts.CreateDbContextAsync();
        return await db.DayOverrides.AsNoTracking().Where(o => o.Date >= from && o.Date <= to).OrderBy(o => o.Date).ToListAsync();
    }

    /// <returns>Die Auswahl des Tages, sofern sie zum Plan passt.</returns>
    public async Task<DayOverride?> LoadOverrideAsync(DateOnly date, TrainingPlan? plan) =>
        (await LoadOverridesAsync(date, date)).FirstOrDefault(o => o.AppliesTo(plan));

    public async Task SelectAsync(DayOverride selected)
    {
        await using var db = await contexts.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.DayOverrides.Where(o => o.Date == selected.Date).ExecuteDeleteAsync();
        db.Add(selected);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task UnselectAsync(DateOnly date)
    {
        await using var db = await contexts.CreateDbContextAsync();
        await db.DayOverrides.Where(o => o.Date == date).ExecuteDeleteAsync();
    }

    private async Task ChangeAsync(DateOnly date, Action<TrainingDay> change)
    {
        await _saving.WaitAsync();
        try
        {
            await using var db = await contexts.CreateDbContextAsync();
            var day = await db.TrainingDays.AsTracking().SingleOrDefaultAsync(d => d.Date == date);
            if (day is null)
            {
                day = new TrainingDay { Date = date };
                db.Add(day);
            }
            change(day);
            await db.SaveChangesAsync();
        }
        finally
        {
            _saving.Release();
        }
    }
}
