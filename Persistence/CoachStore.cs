using GarminDashboard.Services;
using Microsoft.EntityFrameworkCore;

namespace GarminDashboard.Persistence;

/// <summary>Liest und schreibt Profil, Modellwahl, Chat und Verbrauch in SQLite.</summary>
public class CoachStore(IDbContextFactory<GarminDbContext> contexts)
{
    public async Task<Profile> LoadProfileAsync()
    {
        await using var db = await contexts.CreateDbContextAsync();
        return await db.Profiles.AsNoTracking().SingleOrDefaultAsync() ?? new Profile();
    }

    public async Task SaveProfileAsync(Profile profile)
    {
        await using var db = await contexts.CreateDbContextAsync();
        db.Entry(profile).State = await db.Profiles.AnyAsync() ? EntityState.Modified : EntityState.Added;
        await db.SaveChangesAsync();
    }

    public async Task<ModelChoice> LoadModelsAsync()
    {
        await using var db = await contexts.CreateDbContextAsync();
        return await db.ModelChoices.AsNoTracking().SingleOrDefaultAsync() ?? new ModelChoice();
    }

    public async Task SaveModelsAsync(ModelChoice choice)
    {
        await using var db = await contexts.CreateDbContextAsync();
        db.Entry(choice).State = await db.ModelChoices.AnyAsync() ? EntityState.Modified : EntityState.Added;
        await db.SaveChangesAsync();
    }

    /// <returns>Das Gespräch zum Trainingstag, Id 0 wenn es noch keins gibt.</returns>
    public async Task<(int Id, List<ChatMessage> Messages)> LoadConversationAsync(DateOnly date)
    {
        await using var db = await contexts.CreateDbContextAsync();
        var id = await db.Conversations.Where(c => c.Date == date).MaxAsync(c => (int?)c.Id) ?? 0;
        return (id, await db.ChatMessages.AsNoTracking()
            .Where(m => m.ConversationId == id).OrderBy(m => m.Id).ToListAsync());
    }

    public async Task<int> StartConversationAsync(DateOnly date)
    {
        await using var db = await contexts.CreateDbContextAsync();
        var conversation = new Conversation { StartedAt = DateTime.Now, Date = date };
        db.Add(conversation);
        await db.SaveChangesAsync();
        return conversation.Id;
    }

    public async Task AddMessagesAsync(int conversationId, IReadOnlyList<ChatMessage> messages)
    {
        await using var db = await contexts.CreateDbContextAsync();
        foreach (var message in messages)
        {
            message.ConversationId = conversationId;
            db.Add(message);
            // Einzeln speichern, damit die Ids sicher der Reihenfolge entsprechen.
            await db.SaveChangesAsync();
        }
    }

    public async Task AddUsageAsync(ApiUsage usage)
    {
        await using var db = await contexts.CreateDbContextAsync();
        db.Add(usage);
        await db.SaveChangesAsync();
    }

    public async Task<List<ApiUsage>> LoadUsageAsync(DateTime from)
    {
        await using var db = await contexts.CreateDbContextAsync();
        return await db.ApiUsages.AsNoTracking().Where(u => u.At >= from).ToListAsync();
    }
}
