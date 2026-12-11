namespace GarminDashboard.Services;

public enum DayIntensity { Rest, Easy, Hard }

/// <summary>Ein Vorschlag von Claude für das gesamte Training eines Tages.</summary>
/// <param name="AsPlanned">Das Training wie im Plan vorgesehen.</param>
/// <param name="Sport">null bei einer Pause.</param>
public record DayOption(string Title, string Reason, string WeekImpact, bool AsPlanned, Sport? Sport,
    DayIntensity Intensity, IReadOnlyList<WorkoutStep> Steps)
{
    public TimeSpan Duration => Steps.Aggregate(TimeSpan.Zero, (sum, step) => sum + step.TotalDuration);

    public string Details => string.Join(" · ", new[]
    {
        Sport is { } sport ? Format.SportName(sport) : "",
        Duration > TimeSpan.Zero ? Format.Duration(Duration) : "",
        Intensity switch { DayIntensity.Rest => "Pause", DayIntensity.Easy => "Locker", _ => "Intensiv" }
    }.Where(part => part.Length > 0));
}

/// <summary>Selbstcheck und aktuelle Vorschläge eines Tages.</summary>
public class TrainingDay
{
    public DateOnly Date { get; set; }

    // Je 1 (schlecht) bis 5 (sehr gut).
    public int? Sleep { get; set; }
    public int? Legs { get; set; }
    public int? Motivation { get; set; }
    public string Notes { get; set; } = "";

    public IReadOnlyList<DayOption> Options { get; set; } = [];

    public bool HasCheck => Sleep is not null || Legs is not null || Motivation is not null || !string.IsNullOrWhiteSpace(Notes);
}

/// <summary>Die für einen Tag gewählte Option. Der Trainingsplan selbst bleibt unverändert.</summary>
public class DayOverride
{
    public DateOnly Date { get; set; }

    /// <summary>Plan, der an dem Tag galt, null wenn keiner.</summary>
    public int? TrainingPlanId { get; set; }

    /// <summary>Wichtigste geplante Einheit des Tages, null wenn keine geplant war.</summary>
    public int? PlanSessionId { get; set; }

    /// <summary>Was geplant war, als Text. So bleibt es auch nach einer Planänderung nachvollziehbar.</summary>
    public string Planned { get; set; } = "";

    /// <summary>Gewählte Option samt Begründung.</summary>
    public DayOption Option { get; set; } = default!;

    /// <summary>Eine Auswahl zu einem ersetzten Plan gilt nicht für den neuen.</summary>
    public bool AppliesTo(TrainingPlan? plan) => plan?.WeekOf(Date) is null || plan.Id == TrainingPlanId;

    public static DayOverride Create(DateOnly date, DayOption option, TrainingPlan? plan)
    {
        var sessions = plan?.SessionsOn(date) ?? [];
        return new DayOverride
        {
            Date = date,
            TrainingPlanId = plan?.WeekOf(date) is null ? null : plan.Id,
            PlanSessionId = sessions.OrderByDescending(s => s.KeySession).ThenByDescending(s => s.Minutes).FirstOrDefault()?.Id,
            Planned = sessions.Count == 0 ? "kein Training" : string.Join(" + ", sessions.Select(s => s.Name)),
            Option = option
        };
    }
}

/// <summary>Garmin-Werte eines Tages. Fehlende sind null.</summary>
/// <param name="Readiness">Eigene Einschätzung, kein Garmin-Wert.</param>
/// <param name="Recent">Aktivitäten des Tages und der drei Tage davor, die jüngste zuerst.</param>
public record DayValues(Night? Night, double? HrvAverage, int? Readiness, IReadOnlyList<TrainingActivity> Recent)
{
    private const int RecentDays = 3;
    private const int MinNightsForAverage = 3;

    public static DayValues Of(GarminSnapshot? data, DateOnly date)
    {
        var night = data?.Nights.FirstOrDefault(n => n.Date == date);
        var average = data is null ? null : AverageHrv(data.Nights, date);
        return new DayValues(night, average, ReadinessEstimate.Calculate(night, average),
            (data?.Activities ?? []).Where(a => DateOnly.FromDateTime(a.Start) is var day && day <= date && day >= date.AddDays(-RecentDays))
                .OrderByDescending(a => a.Start).ToList());
    }

    /// <summary>Schnitt der sieben Nächte bis zu diesem Tag, ab drei Messwerten.</summary>
    public static double? AverageHrv(IEnumerable<Night> nights, DateOnly date)
    {
        var values = nights.Where(n => n.Date <= date && n.Date > date.AddDays(-7) && n.Hrv is not null).Select(n => n.Hrv!.Value).ToList();
        return values.Count >= MinNightsForAverage ? values.Average() : null;
    }
}
