namespace GarminDashboard.Services;

/// <summary>
/// Verwaltet die API-Keys außerhalb des Projektordners.
/// Ein Key wird weder geloggt noch an den Browser zurückgegeben.
/// </summary>
public abstract class ApiKeyStore
{
    public const string GarminKey = "Garmin:ApiKey";
    protected const string ClaudeKey = "Anthropic:ApiKey";

    /// <summary>Wo die Keys liegen, für Hinweise in der Oberfläche.</summary>
    public abstract string Place { get; }

    public abstract string? Read(string name = ClaudeKey);

    /// <summary>Speichert den Claude-Key.</summary>
    /// <exception cref="IOException">Der Key ließ sich nicht speichern.</exception>
    public abstract void Save(string key);

    /// <summary>Entfernt den Claude-Key.</summary>
    public abstract void Delete();
}
