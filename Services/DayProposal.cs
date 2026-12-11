using System.Text.Json;
using static GarminDashboard.Services.StepProposal;

namespace GarminDashboard.Services;

/// <summary>Das Tool für Tagesoptionen: Schema für Claude und Prüfung der Antwort.</summary>
public static class DayProposal
{
    private const string Pause = "Pause";
    private const int DefaultReadinessFloor = 30;

    private static readonly Dictionary<string, DayIntensity> Intensities = new()
    {
        ["pause"] = DayIntensity.Rest, ["locker"] = DayIntensity.Easy, ["intensiv"] = DayIntensity.Hard
    };

    public static ClaudeTool Tool { get; } = new("propose_day_options",
        "Schlägt 2 bis 3 Optionen für das Training des besprochenen Tages vor und ersetzt frühere Vorschläge. " +
        "Ändert den Trainingsplan nicht.",
        ToSchema(StepProposal.Object(new
        {
            options = new
            {
                type = "array",
                description = "2 bis 3 Optionen, jede beschreibt das gesamte Training des Tages",
                items = StepProposal.Object(new
                {
                    title = new { type = "string" },
                    reason = new { type = "string", description = "Höchstens zwei kurze Sätze" },
                    as_planned = new { type = "boolean", description = "Nur bei der Option „wie geplant“" },
                    sport = new { type = "string", @enum = Enum.GetValues<Sport>().Select(Format.SportName).Append(Pause).ToArray() },
                    intensity = new { type = "string", @enum = Intensities.Keys.ToArray() },
                    steps = new { type = "array", description = "Vollständiges Workout, leer bei Pause", items = StepSchema() },
                    week_impact = new { type = "string", description = "Auswirkung auf die restliche Woche, ein bis zwei Sätze" }
                }, "title", "reason", "as_planned", "sport", "intensity", "steps", "week_impact")
            }
        }, "options")));

    /// <summary>Was an dem Tag gilt. Die App prüft die Regeln selbst, statt sich auf den Prompt zu verlassen.</summary>
    public record Rules(DateOnly Date, Season? Season, Profile Profile, int? Readiness, IReadOnlyList<PlanSession> Planned)
    {
        public bool IsRestDay => Season?.Rules.Any(r => r.Key == "rest_day" && r.Weekday == Date.DayOfWeek) == true;

        public bool IsLowReadiness => Readiness < (Season?.Rules.FirstOrDefault(r => r.Key == "readiness_floor")?.Threshold ?? DefaultReadinessFloor);
    }

    private record Input(List<OptionInput?>? Options);
    private record OptionInput(string? Title, string? Reason, bool? AsPlanned, string? Sport, string? Intensity,
        List<StepInput>? Steps, string? WeekImpact);

    /// <returns>Die geprüften Optionen oder eine Fehlerbeschreibung, mit der Claude nachbessern kann.</returns>
    public static (IReadOnlyList<DayOption>? Options, string? Error) Parse(JsonElement input, Rules rules) => PlanProposal.Try(() =>
    {
        var inputs = PlanProposal.Read<Input>(input).Options ?? [];
        Require(inputs.Count is 2 or 3, "2 bis 3 Optionen erwartet.");
        var options = inputs.Select(option => ToOption(option, rules)).ToList();
        Require(options.Count(o => o.AsPlanned) <= 1, "Höchstens eine Option darf „wie geplant“ sein.");
        return (IReadOnlyList<DayOption>)options;
    });

    private static DayOption ToOption(OptionInput? input, Rules rules)
    {
        var title = Text(input?.Title, 80) ?? throw new InvalidProposalException("Eine Option hat keinen Titel.");
        var reason = Text(input!.Reason, 500) ?? throw new InvalidProposalException($"„{title}“: reason fehlt.");
        var impact = Text(input.WeekImpact, 500) ?? throw new InvalidProposalException($"„{title}“: week_impact fehlt.");
        Require(Intensities.TryGetValue(input.Intensity?.ToLowerInvariant() ?? "", out var intensity), $"„{title}“: unbekannte intensity.");
        var asPlanned = input.AsPlanned ?? false;

        if (Pause.Equals(input.Sport, StringComparison.OrdinalIgnoreCase))
        {
            Require(intensity == DayIntensity.Rest && input.Steps is null or { Count: 0 }, $"„{title}“: Eine Pause hat intensity pause und keine Schritte.");
            Require(!asPlanned || rules.Planned.Count == 0, $"„{title}“: Eine Pause ist nicht „wie geplant“.");
            return new DayOption(title, reason, impact, asPlanned, null, intensity, []);
        }

        var sports = Enum.GetValues<Sport>();
        var index = Array.FindIndex(sports, s => Format.SportName(s).Equals(input.Sport, StringComparison.OrdinalIgnoreCase));
        Require(index >= 0, $"„{title}“: unbekannte Sportart.");
        Require(intensity != DayIntensity.Rest, $"„{title}“: intensity pause passt nur zu Pause.");
        Require(!rules.IsRestDay, $"„{title}“: Der {rules.Date:dddd} ist laut Saisonplan Ruhetag, nur Pause ist erlaubt.");
        var sport = sports[index];
        Require(!asPlanned || rules.Planned.Any(s => s.Sport == sport), $"„{title}“: Das ist an dem Tag nicht geplant.");

        var steps = ToSteps(input.Steps, title, allowRepeat: true);
        var problem = TargetZones.Problem(new PlanSession { Name = title, Date = rules.Date, Sport = sport, Steps = steps }, rules.Profile);
        Require(problem is null, problem ?? "");
        if (rules.IsLowReadiness)
        {
            Require(intensity == DayIntensity.Easy, $"„{title}“: Bei dieser Bereitschaft ist nur locker oder Pause erlaubt.");
        }
        Require(intensity != DayIntensity.Easy || TargetZones.IsEasy(steps, rules.Profile), $"„{title}“: Die Ziele sind für eine lockere Einheit zu hoch.");
        return new DayOption(title, reason, impact, asPlanned, sport, intensity, steps);
    }
}
