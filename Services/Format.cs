namespace GarminDashboard.Services;

/// <summary>Einheitliche Darstellung von Werten in Oberfläche und Export.</summary>
public static class Format
{
    public static string Duration(TimeSpan value) => value.TotalHours >= 1
        ? $"{(int)value.TotalHours} h {value.Minutes:00} min"
        : $"{value.Minutes} min";

    public static readonly string[] Weekdays =
        ["Montag", "Dienstag", "Mittwoch", "Donnerstag", "Freitag", "Samstag", "Sonntag"];

    /// <summary>Dauer eines Schritts, bei Bedarf mit Sekunden.</summary>
    public static string StepDuration(TimeSpan value) => value.Seconds == 0
        ? Duration(value)
        : value.TotalMinutes < 1 ? $"{value.Seconds} s" : $"{Duration(value)} {value.Seconds} s";

    public static string SessionStatusName(PlanSessionStatus status) => status switch
    {
        PlanSessionStatus.Planned => "Geplant",
        PlanSessionStatus.CreatedInGarmin => "In Garmin angelegt",
        PlanSessionStatus.Completed => "Absolviert",
        _ => "Ausgelassen"
    };

    public static string SessionDetails(PlanSession session) => string.Join(" · ", new[]
    {
        Duration(TimeSpan.FromMinutes(session.Minutes)),
        session.Zone,
        session.Target is { } target ? Target(target) : "",
        session.Sport == Sport.Badminton ? "Fester Termin" : "",
        session.Optional ? "optional" : ""
    }.Where(part => part.Length > 0));

    public static string Target(StepTarget target)
    {
        var range = target.Min == target.Max ? $"{target.Min}" : $"{target.Min}–{target.Max}";
        return target.Kind switch
        {
            TargetKind.Power => $"{range} W",
            TargetKind.HeartRate => $"{range} bpm",
            _ => $"RPE {range}"
        };
    }

    public static string EventTypeName(EventType type) => type switch
    {
        EventType.Test => "Test",
        EventType.Brevet => "Brevet",
        EventType.Ultra => "Ultradistanz",
        EventType.Hyrox => "Hyrox",
        _ => "Organisatorisches"
    };

    public static string PrecisionName(DatePrecision precision) => precision switch
    {
        DatePrecision.Day => "Tag",
        DatePrecision.Month => "Monat",
        _ => "Saison"
    };

    /// <summary>Zeitraum eines Events, nur so genau wie bekannt.</summary>
    public static string EventDate(SeasonEvent e)
    {
        var pattern = e.DatePrecision == DatePrecision.Day ? "dd.MM.yyyy" : "MMMM yyyy";
        var (from, to) = (e.DateFrom.ToString(pattern), e.DateTo.ToString(pattern));
        var text = from == to ? from : $"{from} bis {to}";
        return e.DatePrecision == DatePrecision.Season ? $"ca. {text}" : text;
    }

    public static string Countdown(SeasonEvent e, DateOnly today)
    {
        var days = e.DateFrom.DayNumber - today.DayNumber;
        if (days <= 0)
        {
            return e.DatePrecision != DatePrecision.Day ? "ab jetzt möglich" : days == 0 ? "heute" : "läuft";
        }
        var weeks = days / 7;
        var text = days == 1 ? "in 1 Tag" : days < 7 ? $"in {days} Tagen" : weeks == 1 ? "in 1 Woche" : $"in {weeks} Wochen";
        // Ohne genaues Datum zählt der früheste Termin.
        return e.DatePrecision == DatePrecision.Day ? text : $"frühestens {text}";
    }

    public static string SportName(Sport sport) => sport switch
    {
        Sport.Cycling => "Rad",
        Sport.Swimming => "Schwimmen",
        Sport.Running => "Laufen",
        Sport.Hiking => "Wandern",
        Sport.Strength => "Kraft",
        Sport.Badminton => "Badminton",
        _ => "Sonstiges"
    };

    public static string SportIcon(Sport sport) => sport switch
    {
        Sport.Cycling => "bike",
        Sport.Swimming => "swimming",
        Sport.Running => "run",
        Sport.Hiking => "trekking",
        Sport.Strength => "barbell",
        Sport.Badminton => "ball-tennis",
        _ => "heartbeat"
    };
}
