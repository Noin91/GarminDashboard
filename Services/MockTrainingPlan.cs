namespace GarminDashboard.Services;

/// <summary>
/// Erfundener Trainingsplan für die Entwicklung. Ohne FTP-Test laufen die Ziele
/// über den Puls, gerechnet mit einer ausgedachten HFmax.
/// </summary>
public class MockTrainingPlan
{
    public const int SampleMaxHeartRate = 190;

    public IReadOnlyList<Workout> GetWorkouts(DateOnly today) =>
    [
        new("Grundlage GA1", Sport.Cycling, today.AddDays(-1), WorkoutStatus.Completed,
            "Ruhige Einheit für die Grundlagenausdauer.",
            [
                Step(StepType.WarmUp, 10, 50, 60),
                Step(StepType.Interval, 85, 60, 75, 85, "Gleichmäßig fahren, Unterhaltung sollte möglich sein."),
                Step(StepType.CoolDown, 10, 50, 60)
            ]),

        new("Erholung", Sport.Cycling, today, WorkoutStatus.CreatedInGarmin,
            "Lockeres Ausrollen nach der langen Einheit gestern.",
            [
                Step(StepType.WarmUp, 5, 50, 55),
                Step(StepType.Interval, 30, 50, 60, 90, "Bewusst locker bleiben."),
                Step(StepType.CoolDown, 5, 50, 55)
            ]),

        new("Sweet Spot 2 × 15", Sport.Cycling, today.AddDays(1), WorkoutStatus.Accepted,
            "Nach dem Erholungstag ist Platz für einen intensiven Reiz.",
            [
                Step(StepType.WarmUp, 15, 55, 70),
                WorkoutStep.Repeat(2,
                    Step(StepType.Interval, 15, 83, 88, 88, "Puls steigt verzögert, nicht zu hart beginnen."),
                    Step(StepType.Recovery, 5, 50, 60)),
                Step(StepType.CoolDown, 10, 50, 60)
            ]),

        new("Grundlage GA1", Sport.Cycling, today.AddDays(2), WorkoutStatus.Proposed,
            "Lange ruhige Einheit als Ausgleich zum Sweet Spot.",
            [
                Step(StepType.WarmUp, 10, 50, 60),
                Step(StepType.Interval, 100, 60, 75, 85),
                Step(StepType.CoolDown, 10, 50, 60)
            ]),

        new("Sweet Spot 3 × 12", Sport.Cycling, today.AddDays(3), WorkoutStatus.Discarded,
            "Verworfen: zu wenig Abstand zur letzten intensiven Einheit.",
            [
                Step(StepType.WarmUp, 15, 55, 70),
                WorkoutStep.Repeat(3,
                    Step(StepType.Interval, 12, 83, 88, 88),
                    Step(StepType.Recovery, 4, 50, 60)),
                Step(StepType.CoolDown, 10, 50, 60)
            ]),

        new("FTP-Rampentest", Sport.Cycling, today.AddDays(5), WorkoutStatus.Proposed,
            "Es ist noch kein FTP-Test eingetragen. Danach laufen die Ziele über Watt.",
            [
                Step(StepType.WarmUp, 10, 50, 65),
                WorkoutStep.Repeat(20,
                    new WorkoutStep(StepType.Interval, TimeSpan.FromMinutes(1))
                    {
                        Note = "Jede Minute 20 W mehr, bis es nicht mehr geht. Dann abbrechen."
                    }),
                Step(StepType.CoolDown, 10, 50, 60)
            ]),

        new("Ganzkörper", Sport.Strength, today.AddDays(4), WorkoutStatus.Accepted,
            "Krafteinheit am Tag ohne Ausdauerbelastung.",
            [
                Step(StepType.WarmUp, 10, 50, 60),
                WorkoutStep.Repeat(4,
                    Exercise(8, "Kniebeuge, Rudern und Bankdrücken im Zirkel, je 8 Wiederholungen."),
                    Pause(2))
            ]),

        new("Badminton Doppel", Sport.Badminton, today.AddDays(6), WorkoutStatus.Proposed,
            "Intervallreiz mit vielen Richtungswechseln.",
            [
                Step(StepType.WarmUp, 15, 50, 65),
                WorkoutStep.Repeat(3,
                    Exercise(20, "Spielen, ohne festes Pulsziel."),
                    Pause(5)),
                Step(StepType.CoolDown, 5, 50, 60)
            ]),

        new("Technik und Ausdauer", Sport.Swimming, today.AddDays(7), WorkoutStatus.Proposed,
            "Gelenkschonende Ausdauer nach dem Badminton.",
            [
                Exercise(10, "Locker einschwimmen.", StepType.WarmUp),
                WorkoutStep.Repeat(6,
                    Exercise(4, "Kraul, auf ruhige Atmung achten."),
                    Pause(1)),
                Exercise(5, "Locker ausschwimmen.", StepType.CoolDown)
            ]),

        new("Lockerer Dauerlauf", Sport.Running, today.AddDays(8), WorkoutStatus.Proposed,
            "Kurze Laufeinheit als Abwechslung zum Rad.",
            [
                Step(StepType.WarmUp, 5, 50, 60),
                Step(StepType.Interval, 30, 60, 75),
                Step(StepType.CoolDown, 5, 50, 60)
            ]),

        new("Tageswanderung", Sport.Hiking, today.AddDays(9), WorkoutStatus.Proposed,
            "Lange, sehr ruhige Belastung an der frischen Luft.",
            [
                Step(StepType.Interval, 180, 50, 65, note: "Pausen nach Bedarf.")
            ])
    ];

    private static WorkoutStep Exercise(int minutes, string note, StepType type = StepType.Interval) =>
        new(type, TimeSpan.FromMinutes(minutes)) { Note = note };

    private static WorkoutStep Pause(int minutes) => new(StepType.Recovery, TimeSpan.FromMinutes(minutes));

    private static WorkoutStep Step(
        StepType type, int minutes, int minPercent, int maxPercent, int? cadence = null, string? note = null) =>
        new(type, TimeSpan.FromMinutes(minutes))
        {
            Target = new(TargetKind.HeartRate, Bpm(minPercent), Bpm(maxPercent)),
            Cadence = cadence,
            Note = note
        };

    private static int Bpm(int percent) =>
        (int)Math.Round(SampleMaxHeartRate * percent / 100.0, MidpointRounding.AwayFromZero);
}
