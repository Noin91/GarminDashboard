namespace GarminDashboard.Services;

/// <summary>Ein Abruf. Fehlende Werte sind null und werden nie geschätzt.</summary>
public record GarminSnapshot(
    DateTime FetchedAt,
    bool IsSampleData,
    int? TrainingReadiness,
    IReadOnlyList<Night> Nights,
    IReadOnlyList<TrainingActivity> Activities)
{
    private const int MinNightsForAverage = 3;

    /// <summary>Die letzten sieben Nächte, älteste zuerst.</summary>
    public IReadOnlyList<Night> LastSevenNights { get; } =
        Nights.OrderBy(n => n.Date).TakeLast(7).ToList();

    public Night? LastNight => LastSevenNights.LastOrDefault();

    public TrainingActivity? LastActivity => Activities.MaxBy(a => a.Start);

    /// <summary>7-Tage-Schnitt der HFV einschließlich letzter Nacht, ab drei Messwerten.</summary>
    public double? HrvAverage
    {
        get
        {
            var values = LastSevenNights.Where(n => n.Hrv is not null).Select(n => n.Hrv!.Value).ToList();
            return values.Count >= MinNightsForAverage ? values.Average() : null;
        }
    }
}

/// <param name="Date">Tag des Aufwachens.</param>
public record Night(DateOnly Date)
{
    public DateTime? FellAsleep { get; init; }
    public DateTime? WokeUp { get; init; }
    public TimeSpan? Duration { get; init; }
    public TimeSpan? Deep { get; init; }
    public TimeSpan? Light { get; init; }
    public TimeSpan? Rem { get; init; }
    public TimeSpan? Awake { get; init; }
    public int? RestlessMoments { get; init; }
    public int? SleepScore { get; init; }
    public int? Stress { get; init; }
    public int? Hrv { get; init; }
    public string? HrvStatus { get; init; }
    public int? BodyBatteryMorning { get; init; }
    public int? BodyBatteryCharged { get; init; }
}

public enum Sport { Cycling, Strength, Badminton, Other }

public record TrainingActivity(DateTime Start, Sport Sport, string Name, TimeSpan Duration)
{
    public int? AveragePower { get; init; }
    public int? NormalizedPower { get; init; }
    public int? AverageHeartRate { get; init; }
    public int? MaxHeartRate { get; init; }
    public int? Cadence { get; init; }
    public IReadOnlyList<Interval> Intervals { get; init; } = [];
}

public record Interval(string Name, TimeSpan Duration, int? AveragePower, int? AverageHeartRate);
