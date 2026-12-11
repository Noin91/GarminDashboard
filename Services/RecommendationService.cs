namespace GarminDashboard.Services;

public enum Rating { Unknown, Good, Medium, Bad }

public record Recommendation(Rating Rating, string Title, string Reason);

/// <summary>Leitet die Tagesempfehlung aus Bereitschaft, HFV und Schlafdauer ab.</summary>
public class RecommendationService
{
    private const double NormalHrvFactor = 0.9;
    private static readonly TimeSpan GoodSleep = TimeSpan.FromHours(7);
    private static readonly TimeSpan ShortSleep = TimeSpan.FromHours(6);

    public Recommendation Get(int? readiness, int? hrv, double? hrvAverage, TimeSpan? sleep)
    {
        bool? hrvNormal = hrv is null || hrvAverage is null ? null : hrv >= hrvAverage * NormalHrvFactor;

        return readiness is { } value
            ? FromReadiness(value, hrvNormal)
            : FromHrvAndSleep(hrvNormal, sleep);
    }

    private static Recommendation FromReadiness(int readiness, bool? hrvNormal) => (readiness, hrvNormal) switch
    {
        (< 30, _) => Rest($"Deine Bereitschaft ist nach eigener Einschätzung mit {readiness} niedrig."),
        (<= 50, _) => Easy($"Deine Bereitschaft liegt nach eigener Einschätzung mit {readiness} im mittleren Bereich."),
        (_, true) => Intense($"Deine Bereitschaft ist nach eigener Einschätzung mit {readiness} gut und die HFV liegt im Normalbereich."),
        (_, false) => Easy($"Deine Bereitschaft ist nach eigener Einschätzung mit {readiness} gut, aber die HFV liegt unter deinem Normalbereich."),
        (_, null) => Easy($"Deine Bereitschaft ist nach eigener Einschätzung mit {readiness} gut, aber für die HFV fehlen Vergleichswerte.")
    };

    private static Recommendation FromHrvAndSleep(bool? hrvNormal, TimeSpan? sleep)
    {
        const string hint = "Eigene Einschätzung nur aus HFV und Schlafdauer: ";

        return (hrvNormal, sleep) switch
        {
            (null, null) => new(Rating.Unknown, "Keine Empfehlung möglich", "HFV und Schlafdauer sind nicht verfügbar."),
            (true, { } s) when s >= GoodSleep => Intense(hint + "Beides ist gut."),
            (false, { } s) when s < ShortSleep => Rest(hint + "Die HFV ist niedrig und der Schlaf war kurz."),
            (null, _) => Easy(hint + "Für die HFV fehlen Vergleichswerte."),
            (_, null) => Easy(hint + "Die Schlafdauer fehlt."),
            (false, _) => Easy(hint + "Die HFV liegt unter deinem Normalbereich."),
            (true, _) => Easy(hint + "Der Schlaf war kürzer als sieben Stunden.")
        };
    }

    private static Recommendation Intense(string reason) => new(Rating.Good, "Intensive Einheit möglich", reason);
    private static Recommendation Easy(string reason) => new(Rating.Medium, "GA1 oder Ruhetag", reason);
    private static Recommendation Rest(string reason) => new(Rating.Bad, "Ruhetag", reason);
}
