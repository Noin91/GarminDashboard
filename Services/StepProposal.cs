using System.Text.Json;

namespace GarminDashboard.Services;

/// <summary>Gemeinsame Bausteine der Tools: Schritte, Schema und Prüfung.</summary>
internal static class StepProposal
{
    private const int MaxSteps = 20;

    private static readonly Dictionary<string, StepType> StepTypes = new()
    {
        ["Aufwärmen"] = StepType.WarmUp,
        ["Intervall"] = StepType.Interval,
        ["Erholung"] = StepType.Recovery,
        ["Abkühlen"] = StepType.CoolDown,
        ["Wiederholen"] = StepType.Repeat
    };

    public static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public record StepInput(string? Type, int? DurationSeconds, TargetInput? Target, string? Note, int? Count, List<StepInput>? Steps);
    public record TargetInput(string? Unit, int? Min, int? Max);

    public class InvalidProposalException(string message) : Exception(message);

    public static List<WorkoutStep> ToSteps(List<StepInput>? inputs, string name, bool allowRepeat)
    {
        Require(inputs is { Count: > 0 and <= MaxSteps }, $"„{name}“: 1 bis {MaxSteps} Schritte erwartet.");
        return inputs!.Select(step =>
        {
            Require(step is not null && StepTypes.ContainsKey(step.Type ?? ""), $"„{name}“: unbekannter Schritt-Typ.");
            var type = StepTypes[step!.Type!];
            if (type == StepType.Repeat)
            {
                Require(allowRepeat, $"„{name}“: Wiederholen darf nicht verschachtelt sein.");
                Require(step.Count is >= 2 and <= 50, $"„{name}“: Wiederholen braucht count von 2 bis 50.");
                return WorkoutStep.Repeat(step.Count!.Value, [.. ToSteps(step.Steps, name, allowRepeat: false)]);
            }

            Require(step.DurationSeconds is >= 5 and <= 43_200, $"„{name}“: duration_seconds muss zwischen 5 und 43200 liegen.");
            return new WorkoutStep(type, TimeSpan.FromSeconds(step.DurationSeconds!.Value))
            {
                Target = step.Target is { } t ? ToTarget(t.Unit, t.Min, t.Max, name) : null,
                Note = Text(step.Note, 300)
            };
        }).ToList();
    }

    public static string TypeName(StepType type) => StepTypes.Single(t => t.Value == type).Key;

    public static StepTarget ToTarget(string? unit, int? min, int? max, string name)
    {
        var (kind, lowest, highest) = unit?.ToLowerInvariant() switch
        {
            "bpm" => (TargetKind.HeartRate, 40, 230),
            "watt" => (TargetKind.Power, 20, 2000),
            "rpe" => (TargetKind.Rpe, 1, 10),
            _ => throw new InvalidProposalException($"„{name}“: Ziel nur in bpm, watt oder rpe.")
        };
        Require(min >= lowest && max <= highest && min <= max,
            $"„{name}“: Ziel mit min und max zwischen {lowest} und {highest} {unit} erwartet.");
        return new StepTarget(kind, min!.Value, max!.Value);
    }

    public static string? Text(string? value, int maxLength)
    {
        var text = value?.Trim();
        return string.IsNullOrEmpty(text) ? null : text.Length <= maxLength ? text : text[..maxLength];
    }

    public static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidProposalException(message);
        }
    }

    public static object Object(object properties, params string[] required) =>
        new { type = "object", properties, required, additionalProperties = false };

    public static Dictionary<string, JsonElement> ToSchema(object root) =>
        JsonSerializer.SerializeToElement(root).EnumerateObject().ToDictionary(p => p.Name, p => p.Value);

    public static object StepSchema()
    {
        var text = new { type = "string" };
        var number = new { type = "integer" };
        var target = Object(new { unit = new { type = "string", @enum = new[] { "bpm", "watt", "rpe" } }, min = number, max = number },
            "unit", "min", "max");
        var duration = new { type = "integer", description = "Dauer in Sekunden" };
        var simpleStep = Object(new
        {
            type = new { type = "string", @enum = StepTypes.Keys.Where(k => k != "Wiederholen").ToArray() },
            duration_seconds = duration,
            target,
            note = text
        }, "type", "duration_seconds");
        return Object(new
        {
            type = new { type = "string", @enum = StepTypes.Keys.ToArray() },
            duration_seconds = duration,
            target,
            note = text,
            count = new { type = "integer", description = "Nur bei Wiederholen: Anzahl der Durchgänge" },
            steps = new { type = "array", description = "Nur bei Wiederholen: die wiederholten Schritte", items = simpleStep }
        }, "type");
    }
}
