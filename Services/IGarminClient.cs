namespace GarminDashboard.Services;

public record GarminData(IReadOnlyList<Night> Nights, IReadOnlyList<TrainingActivity> Activities);

public interface IGarminClient
{
    /// <summary>
    /// Holt alle Daten des Zeitraums, beide Tage eingeschlossen.
    /// Trainings wahlweise schon ab einem früheren Tag.
    /// </summary>
    Task<GarminData> GetAsync(
        DateOnly from, DateOnly to, DateOnly? activitiesFrom = null, CancellationToken cancellationToken = default);
}

/// <summary>Fehler mit einer Meldung, die so in der Oberfläche erscheinen darf.</summary>
public class GarminException(string message) : Exception(message);
