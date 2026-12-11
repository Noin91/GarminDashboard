using System.Globalization;
using System.Text.Json;
using static GarminDashboard.Services.StepProposal;

namespace GarminDashboard.Services;

/// <summary>Die Tools für den 12-Wochen-Plan: Schemas für Claude und Prüfung der Antworten.</summary>
public static class PlanProposal
{
    private const int MaxSessionsPerWeek = 14;

    // Alle Felder sind Pflicht: Strikte Schemas erlauben nur wenige optionale.
    public static ClaudeTool PlanTool { get; } = new("propose_training_plan",
        $"Speichert einen neuen Trainingsplan über genau {TrainingPlan.WeekCount} Wochen, ohne Schritte. " +
        "Nur für einen ganz neuen Plan. Ruhetage nicht als Einheit anlegen.",
        ToSchema(StepProposal.Object(new { weeks = new { type = "array", items = WeekSchema() } }, "weeks")));

    public static ClaudeTool DetailsTool { get; } = new("propose_session_details",
        "Speichert die Schritte zu Einheiten des Trainingsplans, die noch keine haben. Alle Einheiten gemeinsam in einem Aufruf.",
        ToSchema(StepProposal.Object(new
        {
            sessions = new
            {
                type = "array",
                items = StepProposal.Object(new
                {
                    id = new { type = "integer" },
                    steps = new { type = "array", items = StepSchema() }
                }, "id", "steps")
            }
        }, "sessions")));

    private record PlanInput(List<WeekInput>? Weeks);
    private record WeekInput(int? Number, string? Phase, string? Focus, bool? Recovery, double? TargetHours, int? TargetTss,
        List<SessionInput>? Sessions);
    private record SessionInput(string? Date, string? Sport, string? Name, int? Minutes, string? Zone,
        string? TargetUnit, int? TargetMin, int? TargetMax, bool? KeySession, bool? Optional, string? Description);
    private record DetailsInput(List<DetailInput>? Sessions);
    private record DetailInput(int? Id, List<StepInput>? Steps);

    /// <returns>Den geprüften Plan oder eine Fehlerbeschreibung, mit der Claude nachbessern kann.</returns>
    public static (TrainingPlan? Plan, string? Error) ParsePlan(JsonElement input, DateOnly start, Season? season) => Try(() =>
    {
        var weeks = Read<PlanInput>(input).Weeks ?? [];
        Require(weeks.Count == TrainingPlan.WeekCount, $"Genau {TrainingPlan.WeekCount} Wochen erwartet.");
        return new TrainingPlan
        {
            StartDate = start,
            Weeks = weeks.Select((week, i) => ToWeek(week, i + 1, start.AddDays(7 * i), season)).ToList()
        };
    });

    /// <returns>Schritte je Einheit.</returns>
    public static (Dictionary<int, List<WorkoutStep>>? Details, string? Error) ParseDetails(JsonElement input) => Try(() =>
    {
        var sessions = Read<DetailsInput>(input).Sessions ?? [];
        Require(sessions.Count > 0, "Keine Einheiten übergeben.");
        Require(sessions.All(s => s?.Id is not null) && sessions.DistinctBy(s => s.Id).Count() == sessions.Count,
            "Jede Einheit braucht eine eigene id.");
        return sessions.ToDictionary(s => s.Id!.Value, s => ToSteps(s.Steps, $"Einheit {s.Id}", allowRepeat: true));
    });

    private static PlanWeek ToWeek(WeekInput? week, int number, DateOnly start, Season? season)
    {
        Require(week?.Number == number, $"Die Wochen müssen von 1 bis {TrainingPlan.WeekCount} durchnummeriert sein.");
        Require(week!.TargetHours is >= 0 and <= 60, $"Woche {number}: target_hours muss zwischen 0 und 60 liegen.");
        Require(week.TargetTss is >= 0 and <= 3000, $"Woche {number}: target_tss muss zwischen 0 und 3000 liegen.");
        Require(week.Sessions is { Count: <= MaxSessionsPerWeek }, $"Woche {number}: höchstens {MaxSessionsPerWeek} Einheiten.");
        return new PlanWeek
        {
            Number = number,
            Start = start,
            Phase = Text(week.Phase, 80) ?? "",
            Focus = Text(week.Focus, 300) ?? "",
            Recovery = week.Recovery ?? false,
            TargetHours = week.TargetHours!.Value,
            TargetTss = week.TargetTss,
            Sessions = week.Sessions!.Select(s => ToSession(s, start, start.AddDays(6), season)).ToList()
        };
    }

    private static PlanSession ToSession(SessionInput? input, DateOnly first, DateOnly last, Season? season)
    {
        var name = Text(input?.Name, 80) ?? throw new InvalidProposalException("Eine Einheit hat keinen Namen.");
        var sports = Enum.GetValues<Sport>();
        var sport = Array.FindIndex(sports, s => Format.SportName(s).Equals(input!.Sport, StringComparison.OrdinalIgnoreCase));
        Require(sport >= 0, $"„{name}“: unbekannte Sportart.");
        Require(DateOnly.TryParseExact(input!.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            && date >= first && date <= last, $"„{name}“: Das Datum muss zwischen {first:yyyy-MM-dd} und {last:yyyy-MM-dd} liegen.");
        // Der Ruhetag aus dem Saisonplan gilt immer, nicht nur laut Prompt.
        Require(season?.Rules.Any(r => r.Key == "rest_day" && r.Weekday == date.DayOfWeek) != true,
            $"„{name}“ am {date:yyyy-MM-dd} liegt auf dem Ruhetag.");
        Require(input.Minutes is >= 5 and <= 1440, $"„{name}“: minutes muss zwischen 5 und 1440 liegen.");

        var target = "keins".Equals(input.TargetUnit, StringComparison.OrdinalIgnoreCase)
            ? null
            : ToTarget(input.TargetUnit, input.TargetMin, input.TargetMax, name);

        return new PlanSession
        {
            Date = date,
            Sport = sports[sport],
            Name = name,
            Minutes = input.Minutes!.Value,
            Zone = Text(input.Zone, 40) ?? "",
            TargetKind = target?.Kind,
            TargetMin = target?.Min,
            TargetMax = target?.Max,
            KeySession = input.KeySession ?? false,
            Optional = input.Optional ?? false,
            Description = Text(input.Description, 500) ?? ""
        };
    }

    internal static T Read<T>(JsonElement input) where T : class =>
        input.Deserialize<T>(Json) ?? throw new InvalidProposalException("Die Angaben fehlen.");

    internal static (T? Result, string? Error) Try<T>(Func<T> parse) where T : class
    {
        try
        {
            return (parse(), null);
        }
        catch (InvalidProposalException e)
        {
            return (null, e.Message);
        }
        catch (JsonException)
        {
            return (null, "Die Angaben passen nicht zum Schema.");
        }
    }

    private static object SessionSchema()
    {
        var properties = new Dictionary<string, object>();
        properties["date"] = new { type = "string", description = "JJJJ-MM-TT" };
        properties["sport"] = new { type = "string", @enum = Enum.GetValues<Sport>().Select(Format.SportName).ToArray() };
        properties["name"] = new { type = "string" };
        properties["minutes"] = new { type = "integer" };
        properties["zone"] = new { type = "string", description = "Intensität, kurz, zum Beispiel GA1" };
        properties["target_unit"] = new { type = "string", @enum = new[] { "bpm", "watt", "rpe", "keins" } };
        properties["target_min"] = new { type = "integer", description = "0 bei keins" };
        properties["target_max"] = new { type = "integer", description = "0 bei keins" };
        properties["key_session"] = new { type = "boolean" };
        properties["optional"] = new { type = "boolean" };
        properties["description"] = new { type = "string", description = "Höchstens ein kurzer Satz" };
        return StepProposal.Object(properties, [.. properties.Keys]);
    }

    private static object WeekSchema() => StepProposal.Object(new
    {
        number = new { type = "integer" },
        phase = new { type = "string" },
        focus = new { type = "string", description = "Ein kurzer Satz" },
        recovery = new { type = "boolean", description = "Erholungswoche" },
        target_hours = new { type = "number", description = "Summe der Einheiten ohne optionale" },
        target_tss = new { type = "integer" },
        sessions = new { type = "array", items = SessionSchema() }
    }, "number", "phase", "focus", "recovery", "target_hours", "target_tss", "sessions");
}
