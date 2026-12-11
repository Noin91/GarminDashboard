using System.Data.Common;
using System.Net;
using GarminDashboard.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GarminDashboard.Services;

/// <summary>Holt Daten von Garmin, speichert sie und hält den letzten Stand bereit.</summary>
public class SyncService(IGarminClient client, GarminStore store, ILogger<SyncService> logger)
{
    private readonly SemaphoreSlim _running = new(1, 1);

    public GarminSnapshot? Snapshot { get; private set; }

    /// <summary>Lädt den gespeicherten Stand, einmalig beim Start.</summary>
    public async Task LoadAsync() => Snapshot = await store.LoadAsync();

    /// <returns>null bei Erfolg, sonst eine Meldung für die Oberfläche.</returns>
    public async Task<string?> SyncAsync()
    {
        await _running.WaitAsync();
        try
        {
            await store.SaveAsync(await client.GetSnapshotAsync());
            Snapshot = await store.LoadAsync();
            return null;
        }
        catch (Exception e) when (e is DbUpdateException or DbException)
        {
            // Nur den Typ loggen: Die Meldung könnte Gesundheitsdaten enthalten.
            logger.LogError("Speichern fehlgeschlagen: {Type}", e.GetType().Name);
            return "Die Daten ließen sich nicht speichern. Bitte prüfe, ob noch Speicherplatz frei ist.";
        }
        catch (HttpRequestException e)
        {
            // Nur den Statuscode loggen: Die Meldung könnte sensible Details enthalten.
            logger.LogWarning("Synchronisation fehlgeschlagen, Status {Status}", e.StatusCode);
            return e.StatusCode switch
            {
                HttpStatusCode.Unauthorized => "Garmin hat den API-Key abgelehnt. Bitte prüfe den Key in den User Secrets.",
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
