namespace GarminDashboard.Services;

public enum PlanStatus { Active, Archived }

public enum PlanSessionStatus { Planned, CreatedInGarmin, Completed, Skipped }

/// <summary>Trainingsplan über zwölf Wochen. Höchstens einer ist aktiv, ältere bleiben archiviert.</summary>
public class TrainingPlan
{
    public const int WeekCount = 12;

    public int Id { get; set; }
    public DateTime CreatedAt { get; set; }

    /// <summary>Immer ein Montag.</summary>
    public DateOnly StartDate { get; set; }
    public string Model { get; set; } = "";
    public PlanStatus Status { get; set; }
    public List<PlanWeek> Weeks { get; set; } = [];

    public DateOnly EndDate => StartDate.AddDays(WeekCount * 7 - 1);

    public IEnumerable<PlanSession> Sessions => Weeks.SelectMany(w => w.Sessions).OrderBy(s => s.Date).ThenBy(s => s.Id);

    /// <summary>Die Einheiten eines Tages ohne ausgelassene.</summary>
    public IReadOnlyList<PlanSession> SessionsOn(DateOnly date) =>
        Sessions.Where(s => s.Date == date && s.Status != PlanSessionStatus.Skipped).ToList();

    public PlanWeek? WeekOf(DateOnly date) => Weeks.FirstOrDefault(w => w.Start <= date && date <= w.End);

    public static DateOnly MondayOf(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    /// <summary>Der nächste Montag, an einem Montag dieser selbst.</summary>
    public static DateOnly NextMonday(DateOnly today) => MondayOf(today.AddDays(6));
}

public class PlanWeek
{
    public int Id { get; set; }
    public int TrainingPlanId { get; set; }
    public int Number { get; set; }
    public DateOnly Start { get; set; }
    public string Phase { get; set; } = "";
    public string Focus { get; set; } = "";
    public bool Recovery { get; set; }
    public double TargetHours { get; set; }
    public int? TargetTss { get; set; }

    /// <summary>Nur noch in älteren Plänen gefüllt und nicht mehr angezeigt.</summary>
    public string Note { get; set; } = "";
    public List<PlanSession> Sessions { get; set; } = [];

    public DateOnly End => Start.AddDays(6);
}

public class PlanSession
{
    public int Id { get; set; }
    public int PlanWeekId { get; set; }
    public DateOnly Date { get; set; }
    public Sport Sport { get; set; }
    public string Name { get; set; } = "";
    public int Minutes { get; set; }

    /// <summary>Intensität, zum Beispiel „GA1“ oder „Sweet Spot“.</summary>
    public string Zone { get; set; } = "";
    public TargetKind? TargetKind { get; set; }
    public int? TargetMin { get; set; }
    public int? TargetMax { get; set; }

    /// <summary>Ziel von Hand gesetzt, nicht mehr automatisch umrechnen.</summary>
    public bool ManualTarget { get; set; }

    public bool KeySession { get; set; }
    public bool Optional { get; set; }
    public string Description { get; set; } = "";
    public PlanSessionStatus Status { get; set; }

    /// <summary>Verknüpfte Garmin-Aktivität.</summary>
    public string? ActivityId { get; set; }

    /// <summary>Automatische Zuordnung von Hand aufgehoben, nicht erneut zuordnen.</summary>
    public bool MatchRejected { get; set; }

    /// <summary>Leer, solange keine Details erzeugt sind.</summary>
    public IReadOnlyList<WorkoutStep> Steps { get; set; } = [];

    public StepTarget? Target => (TargetKind, TargetMin, TargetMax) is ({ } kind, { } min, { } max) ? new(kind, min, max) : null;

    /// <summary>Feste Termine wie Badminton brauchen keine Schritte.</summary>
    public bool NeedsDetails => Sport != Sport.Badminton;

    public bool IsDone => Status is PlanSessionStatus.Completed or PlanSessionStatus.Skipped;

    /// <summary>Nur für kommende, nicht erledigte Einheiten gibt es neue Schritte und umgerechnete Ziele.</summary>
    public bool CanChange(DateOnly today) => Date >= today && !IsDone;

    public bool IsFtpTest => Name.Contains("FTP", StringComparison.OrdinalIgnoreCase)
        && Name.Contains("test", StringComparison.OrdinalIgnoreCase);

    public string Summary => $"id {Id}, {Date:yyyy-MM-dd}, {Format.SportName(Sport)}, {Name}, {Minutes} min, Zone {Zone}"
        + (Target is { } target ? $", Ziel {Format.Target(target)}" : "");
}

/// <summary>Tatsächlicher Umfang einer Woche.</summary>
/// <param name="Tss">null, wenn für keine Einheit ein TSS vorliegt.</param>
public record WeekActual(double Hours, int Count, int? LongestMinutes, int? Tss, int CountWithTss)
{
    public static WeekActual Of(IEnumerable<TrainingActivity> activities, DateOnly monday)
    {
        var week = activities.Where(a => DateOnly.FromDateTime(a.Start) is var day && day >= monday && day < monday.AddDays(7)).ToList();
        var tss = week.Where(a => a.TrainingStressScore is not null).Select(a => a.TrainingStressScore!.Value).ToList();
        return new WeekActual(
            week.Sum(a => a.Duration.TotalHours),
            week.Count,
            week.Count > 0 ? (int)week.Max(a => a.Duration.TotalMinutes) : null,
            tss.Count > 0 ? (int)Math.Round(tss.Sum()) : null,
            tss.Count);
    }
}
