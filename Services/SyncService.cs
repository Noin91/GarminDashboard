using System.Data.Common;
using System.Net;
using GarminDashboard.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GarminDashboard.Services;

/// <summary>Holt Daten von Garmin, speichert sie und hält den letzten Stand bereit.</summary>
public class SyncService(IGarminClient client, GarminStore store, ILogger<SyncService> logger)
{
    private const int FirstSyncDays = 90;
    private const int RegularDays = 7;

    /// <summary>Früh genug für alle Trainings, die Garmin gespeichert hat.</summary>
    private static readonly DateOnly AllActivities = new(2010, 1, 1);

    private readonly SemaphoreSlim _running = new(1, 1);

    public GarminSnapshot? Snapshot { get; private set; }

    /// <summary>Lädt den gespeicherten Stand, einmalig beim Start.</summary>
    public async Task LoadAsync() => Snapshot = await store.LoadAsync();

    /// <summary>
    /// Erster Sync 90 Tage, danach 7 Tage, weil Garmin Werte nachträglich korrigiert.
    /// Nach einer längeren Pause entsprechend mehr, damit keine Lücke bleibt.
    /// </summary>
    public static DateOnly GetStart(DateTime? lastSync, DateOnly today)
    {
        var earliest = today.AddDays(1 - FirstSyncDays);
        if (lastSync is not { } last)
        {
            return earliest;
        }
        var regular = today.AddDays(1 - RegularDays);
        var sinceLast = DateOnly.FromDateTime(last);
        var start = sinceLast < regular ? sinceLast : regular;
        return start < earliest ? earliest : start;
    }

    /// <returns>null bei Erfolg, sonst eine Meldung für die Oberfläche.</returns>
    public async Task<string?> SyncAsync()
    {
        await _running.WaitAsync();
        try
        {
            var now = DateTime.Now;
            var today = DateOnly.FromDateTime(now);
            var start = GetStart(Snapshot?.FetchedAt, today);
            // Trainings sind wenige Anfragen, deshalb beim großen Abruf gleich alle.
            DateOnly? activitiesFrom = start == today.AddDays(1 - FirstSyncDays) ? AllActivities : null;
            var data = await client.GetAsync(start, today, activitiesFrom);
            await store.SaveAsync(new GarminSnapshot(now, data.Nights, data.Activities));
            Snapshot = await store.LoadAsync();
            return null;
        }
        catch (Exception e) when (e is DbUpdateException or DbException)
        {
            // Nur den Typ loggen: Die Meldung könnte Gesundheitsdaten enthalten.
            logger.LogError("Speichern fehlgeschlagen: {Type}", e.GetType().Name);
            return "Die Daten ließen sich nicht speichern. Bitte prüfe, ob noch Speicherplatz frei ist.";
        }
        catch (GarminException e)
        {
            logger.LogWarning("Synchronisation fehlgeschlagen: {Message}", e.Message);
            return e.Message;
        }
        catch (HttpRequestException e)
        {
            // Nur Status und Fehlerart loggen: Die Meldung könnte sensible Details enthalten.
            logger.LogWarning("Synchronisation fehlgeschlagen, Status {Status}, Art {Error}, Ursache {Cause}",
                e.StatusCode, e.HttpRequestError, e.InnerException?.GetType().Name);
            return e.StatusCode switch
            {
                HttpStatusCode.Unauthorized => "Garmin hat den API-Key abgelehnt. Vielleicht ist er abgelaufen oder wurde gelöscht.",
                HttpStatusCode.Forbidden => "Garmin erlaubt den Zugriff auf diese Daten nicht.",
                HttpStatusCode.TooManyRequests => "Zu viele Anfragen an Garmin. Bitte warte ein paar Minuten.",
                null => "Garmin ist nicht erreichbar. Bitte prüfe deine Internetverbindung.",
                _ => $"Garmin meldet einen Fehler ({(int)e.StatusCode}). Bitte versuche es später noch einmal."
            };
        }
        catch (TaskCanceledException)
        {
            logger.LogWarning("Synchronisation fehlgeschlagen: Zeitüberschreitung");
            return "Garmin antwortet nicht. Bitte versuche es später noch einmal.";
        }
        finally
        {
            _running.Release();
        }
    }
}
