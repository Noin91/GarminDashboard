using GarminDashboard.Services;
using Microsoft.EntityFrameworkCore;

namespace GarminDashboard.Persistence;

/// <summary>Liest und schreibt den Saisonplan in SQLite.</summary>
public class SeasonStore(IDbContextFactory<GarminDbContext> contexts)
{
    public async Task<Season?> LoadAsync()
    {
        await using var db = await contexts.CreateDbContextAsync();
        return await db.Seasons.AsNoTracking()
            .Include(s => s.Phases.OrderBy(p => p.From))
            .Include(s => s.Events.OrderBy(e => e.DateFrom).ThenBy(e => e.Priority).ThenBy(e => e.Id))
            .Include(s => s.Targets.OrderBy(t => t.Id))
            .Include(s => s.Rules.OrderBy(r => r.Id))
            .AsSplitQuery().SingleOrDefaultAsync();
    }

    /// <summary>Ersetzt den bisherigen Saisonplan vollständig.</summary>
    public async Task ReplaceAsync(Season season)
    {
        await using var db = await contexts.CreateDbContextAsync();
        db.Seasons.RemoveRange(await db.Seasons.ToListAsync());
        db.Seasons.Add(season);
        await db.SaveChangesAsync();
    }

    public async Task SaveMottoAsync(int seasonId, string motto)
    {
        await using var db = await contexts.CreateDbContextAsync();
        await db.Seasons.Where(s => s.Id == seasonId).ExecuteUpdateAsync(set => set.SetProperty(s => s.Motto, motto));
    }

    /// <summary>Legt einen Eintrag an oder ändert ihn.</summary>
    public async Task SaveAsync(SeasonItem item)
    {
        await using var db = await contexts.CreateDbContextAsync();
        db.Update((object)item);
        await db.SaveChangesAsync();
    }

    public async Task DeleteAsync(SeasonItem item)
    {
        await using var db = await contexts.CreateDbContextAsync();
        db.Remove((object)item);
        await db.SaveChangesAsync();
    }
}
