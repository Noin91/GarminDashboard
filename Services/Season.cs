namespace GarminDashboard.Services;

/// <summary>Der Saisonplan, nur lokal in SQLite. Es gibt höchstens einen.</summary>
public class Season
{
    public int Id { get; set; }
    public string Motto { get; set; } = "";
    public List<SeasonPhase> Phases { get; set; } = [];
    public List<SeasonEvent> Events { get; set; } = [];
    public List<SeasonTarget> Targets { get; set; } = [];
    public List<SeasonRule> Rules { get; set; } = [];

    public SeasonPhase? CurrentPhase(DateOnly today) =>
        Phases.Where(p => p.From <= today && p.To >= today).MaxBy(p => p.From);

    public SeasonPhase? NextPhase(DateOnly today) => Phases.Where(p => p.From > today).MinBy(p => p.From);

    /// <summary>Offene Events, deren Zeitraum noch nicht vorbei ist, das nächste zuerst.</summary>
    public IEnumerable<SeasonEvent> Upcoming(DateOnly today) => Events
        .Where(e => e.Done is null && e.DateTo >= today).OrderBy(e => e.DateFrom).ThenBy(e => e.Priority);

    public SeasonEvent? NextGoal(DateOnly today) => Upcoming(today).FirstOrDefault(e => !e.Optional);

    public SeasonEvent? NextMainGoal(DateOnly today) =>
        Upcoming(today).FirstOrDefault(e => e is { Optional: false, Priority: EventPriority.A });
}

public abstract class SeasonItem
{
    public int Id { get; set; }
    public int SeasonId { get; set; }

    /// <summary>Entwurf zum Bearbeiten, damit Abbrechen nichts verändert.</summary>
    public SeasonItem Copy() => (SeasonItem)MemberwiseClone();
}

public class SeasonPhase : SeasonItem
{
    public string Name { get; set; } = "";
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public string Focus { get; set; } = "";
}

public enum EventType { Test, Brevet, Ultra, Hyrox, Admin }

public enum EventPriority { A, B, C }

public enum DatePrecision { Day, Month, Season }

public class SeasonEvent : SeasonItem
{
    public string Name { get; set; } = "";
    public EventType Type { get; set; }
    public EventPriority Priority { get; set; } = EventPriority.B;
    public bool Optional { get; set; }
    public DateOnly DateFrom { get; set; }
    public DateOnly DateTo { get; set; }
    public DatePrecision DatePrecision { get; set; }
    public double? DistanceKm { get; set; }
    public double? ElevationM { get; set; }
    public string Organizer { get; set; } = "";
    public string Notes { get; set; } = "";

    /// <summary>Erledigt am.</summary>
    public DateOnly? Done { get; set; }

    /// <summary>Volle Wochen bis zum frühesten Termin, 0 wenn er begonnen hat.</summary>
    public int WeeksUntil(DateOnly today) => Math.Max(0, DateFrom.DayNumber - today.DayNumber) / 7;
}

public class SeasonTarget : SeasonItem
{
    public string Metric { get; set; } = "";
    public string Label { get; set; } = "";

    /// <summary>Ausgangswert, gegen den der Fortschritt zählt.</summary>
    public double? Start { get; set; }
    public double? Current { get; set; }
    public double? GoalMin { get; set; }
    public double? GoalMax { get; set; }
    public DateOnly? ByDate { get; set; }

    /// <summary>Anteil des Wegs vom Ausgangswert zum Zielbereich, 0 bis 1.</summary>
    public double? Progress
    {
        get
        {
            if (Current is not { } current || (GoalMin ?? GoalMax) is null)
            {
                return null;
            }
            if ((GoalMin is null || current >= GoalMin) && (GoalMax is null || current <= GoalMax))
            {
                return 1;
            }
            // Das nähere Ende des Zielbereichs, vom Ausgangswert aus gesehen.
            if (Start is not { } start)
            {
                return null;
            }
            var goal = GoalMax is { } max && (GoalMin is null || start > max) ? max : GoalMin!.Value;
            return start == goal ? 0 : Math.Clamp((current - start) / (goal - start), 0, 1);
        }
    }
}

public class SeasonRule : SeasonItem
{
    public string Key { get; set; } = "";
    public string Text { get; set; } = "";
    public DayOfWeek? Weekday { get; set; }

    /// <summary>Anteil lockerer Einheiten, 0 bis 1.</summary>
    public double? EasyShare { get; set; }
    public double? Threshold { get; set; }
}

/// <summary>Prüfungen, die beim Import und beim Bearbeiten gelten.</summary>
public static class SeasonCheck
{
    public static IEnumerable<string> Problems(SeasonItem item)
    {
        switch (item)
        {
            case SeasonPhase p:
                if (Missing(p.Name)) yield return "Der Name fehlt.";
                if (p.From > p.To) yield return "Das Ende liegt vor dem Anfang.";
                break;
            case SeasonEvent e:
                if (Missing(e.Name)) yield return "Der Name fehlt.";
                if (e.DateFrom > e.DateTo) yield return "Das Ende liegt vor dem Anfang.";
                if (e.DistanceKm is <= 0) yield return "Die Distanz muss größer als 0 sein.";
                if (e.ElevationM is < 0) yield return "Die Höhenmeter dürfen nicht negativ sein.";
                break;
            case SeasonTarget t:
                if (Missing(t.Label)) yield return "Die Bezeichnung fehlt.";
                if (t.GoalMin > t.GoalMax) yield return "Das Mindestziel liegt über dem Höchstziel.";
                break;
            case SeasonRule r:
                if (Missing(r.Text)) yield return "Der Text fehlt.";
                if (r.EasyShare is < 0 or > 1) yield return "Der lockere Anteil muss zwischen 0 und 1 liegen, zum Beispiel 0,8.";
                if (r.Threshold is < 0 or > 100) yield return "Die Schwelle muss zwischen 0 und 100 liegen.";
                break;
        }
    }

    private static bool Missing(string text) => string.IsNullOrWhiteSpace(text);
}
