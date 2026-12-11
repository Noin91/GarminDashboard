using GarminDashboard.Services;
using Microsoft.EntityFrameworkCore;

namespace GarminDashboard.Persistence;

/// <summary>Liest und schreibt die Garmin-Daten in SQLite.</summary>
public class GarminStore(IDbContextFactory<GarminDbContext> contexts)
{
    private const int RecentCount = 14;

    /// <returns>Die jüngsten Daten oder null, wenn noch nie synchronisiert wurde.</returns>
    public async Task<GarminSnapshot?> LoadAsync()
    {
        await using var db = await contexts.CreateDbContextAsync();
        if (await db.SyncStates.AsNoTracking().SingleOrDefaultAsync() is not { } state)
        {
            return null;
        }

        var nights = await db.Nights.AsNoTracking()
            .OrderByDescending(n => n.Date).Take(RecentCount).ToListAsync();
        var activities = await db.Activities.AsNoTracking()
            .OrderByDescending(a => a.Start).Take(RecentCount).ToListAsync();
        return new GarminSnapshot(state.FetchedAt, state.IsSampleData, nights, activities);
    }

    /// <summary>Ergänzt neue und aktualisiert vorhandene Einträge. Ältere bleiben erhalten.</summary>
    public async Task SaveAsync(GarminSnapshot data)
    {
        await using var db = await contexts.CreateDbContextAsync();
        foreach (var night in data.Nights)
        {
            await UpsertAsync(db, night, night.Date);
        }
        foreach (var activity in data.Activities)
        {
            await UpsertAsync(db, activity, activity.Id);
        }
        var state = new SyncState { FetchedAt = data.FetchedAt, IsSampleData = data.IsSampleData };
        await UpsertAsync(db, state, state.Id);

        // Ein einziges SaveChanges ist eine Transaktion: alles oder nichts.
        await db.SaveChangesAsync();
    }

    private static async Task UpsertAsync<T>(GarminDbContext db, T item, object key) where T : class
    {
        if (await db.FindAsync<T>(key) is { } existing)
        {
            db.Entry(existing).CurrentValues.SetValues(item);
        }
        else
        {
            db.Add(item);
        }
    }
}
