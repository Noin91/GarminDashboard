using System.Net;

namespace GarminDashboard.Services;

/// <summary>Holt Daten und hält den letzten Stand vorerst nur im Arbeitsspeicher.</summary>
public class SyncService(IGarminClient client, ILogger<SyncService> logger)
{
    public GarminSnapshot? Snapshot { get; private set; }

    /// <returns>null bei Erfolg, sonst eine Meldung für die Oberfläche.</returns>
    public async Task<string?> SyncAsync()
    {
        try
        {
            Snapshot = await client.GetSnapshotAsync();
            return null;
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
    }
}
