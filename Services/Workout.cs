namespace GarminDashboard.Services;

public enum WorkoutStatus { Proposed, Accepted, CreatedInGarmin, Completed, Discarded }

public enum StepType { WarmUp, Interval, Recovery, CoolDown, Repeat }

public enum TargetKind { HeartRate, Power }

public record StepTarget(TargetKind Kind, int Min, int Max);

/// <summary>Schritt im Aufbau des Garmin-Workout-Editors.</summary>
public record WorkoutStep(StepType Type, TimeSpan Duration)
{
    public StepTarget? Target { get; init; }
    public int? Cadence { get; init; }
    public string? Note { get; init; }

    /// <summary>Nur bei <see cref="StepType.Repeat"/>: Anzahl und wiederholte Schritte.</summary>
    public int Count { get; init; } = 1;
    public IReadOnlyList<WorkoutStep> Steps { get; init; } = [];

    public TimeSpan TotalDuration => Type == StepType.Repeat
        ? Count * Steps.Aggregate(TimeSpan.Zero, (sum, s) => sum + s.TotalDuration)
        : Duration;

    public static WorkoutStep Repeat(int count, params WorkoutStep[] steps) =>
        new(StepType.Repeat, TimeSpan.Zero) { Count = count, Steps = steps };
}

public record Workout(
    string Name,
    Sport Sport,
    DateOnly Date,
    WorkoutStatus Status,
    string Reason,
    IReadOnlyList<WorkoutStep> Steps)
{
    public TimeSpan Duration => Steps.Aggregate(TimeSpan.Zero, (sum, s) => sum + s.TotalDuration);
}
