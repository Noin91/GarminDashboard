using GarminDashboard.Services;
using Microsoft.EntityFrameworkCore;

namespace GarminDashboard.Persistence;

/// <summary>Liest und schreibt den 12-Wochen-Plan in SQLite.</summary>
public class PlanStore(IDbContextFactory<GarminDbContext> contexts)
{
    public async Task<TrainingPlan?> LoadActiveAsync()
    {
        await using var db = await contexts.CreateDbContextAsync();
        return await ActiveAsync(db, tracked: false);
    }

    /// <summary>Speichert einen neuen aktiven Plan und archiviert den bisherigen.</summary>
    public async Task ActivateAsync(TrainingPlan plan)
    {
        await using var db = await contexts.CreateDbContextAsync();
        foreach (var old in await db.TrainingPlans.Where(p => p.Status == PlanStatus.Active).ToListAsync())
        {
            old.Status = PlanStatus.Archived;
        }
        plan.Status = PlanStatus.Active;
        db.Add(plan);
        await db.SaveChangesAsync();
    }

    /// <summary>Ändert den aktiven Plan. Gespeichert wird nur, wenn <paramref name="change"/> true liefert.</summary>
    public async Task ChangeActiveAsync(Func<TrainingPlan, bool> change)
    {
        await using var db = await contexts.CreateDbContextAsync();
        if (await ActiveAsync(db, tracked: true) is { } plan && change(plan))
        {
            await db.SaveChangesAsync();
        }
    }

    private static Task<TrainingPlan?> ActiveAsync(GarminDbContext db, bool tracked)
    {
        var plans = tracked ? db.TrainingPlans.AsTracking() : db.TrainingPlans.AsNoTracking();
        return plans.Where(p => p.Status == PlanStatus.Active)
            .Include(p => p.Weeks.OrderBy(w => w.Number)).ThenInclude(w => w.Sessions.OrderBy(s => s.Date).ThenBy(s => s.Id))
            .AsSplitQuery().OrderByDescending(p => p.Id).FirstOrDefaultAsync();
    }
}
