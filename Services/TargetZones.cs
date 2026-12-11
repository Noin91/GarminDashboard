using System.Text.RegularExpressions;

namespace GarminDashboard.Services;

/// <summary>
/// Legt fest, worin Ziele angegeben werden: Watt nur mit getesteter FTP, sonst Puls aus der HFmax, sonst Anstrengung (RPE).
/// </summary>
public static partial class TargetZones
{
    /// <summary>Einander entsprechende Intensitäten: Anteil der HFmax, Anteil der FTP, RPE.</summary>
    private static readonly (double HeartRate, double Power, double Rpe)[] Scale =
    [
        (0.50, 0.40, 2), (0.60, 0.56, 3), (0.75, 0.75, 4), (0.83, 0.88, 6),
        (0.88, 0.94, 7), (0.93, 1.05, 8), (0.97, 1.20, 9), (1.00, 1.50, 10)
    ];

    /// <summary>Obergrenze von GA1 als Anteil der HFmax, mit etwas Luft fürs Runden.</summary>
    private const double MaxEasy = 0.76;

    private static bool IsEndurance(Sport sport) => sport is Sport.Cycling or Sport.Running or Sport.Swimming or Sport.Hiking;

    public static TargetKind Preferred(Sport sport, Profile profile) =>
        sport == Sport.Cycling && profile.HasTestedFtp ? TargetKind.Power
        : profile.MaxHeartRate is not null ? TargetKind.HeartRate
        : TargetKind.Rpe;

    /// <returns>Warum Ziele der Einheit nicht zum Profil passen, sonst null.</returns>
    public static string? Problem(PlanSession session, Profile profile)
    {
        foreach (var target in Targets(session.Steps).Append(session.Target))
        {
            var problem = target switch
            {
                { Kind: TargetKind.Power } when session.Sport != Sport.Cycling => "Watt gibt es nur beim Radfahren.",
                { Kind: TargetKind.Power } when !profile.HasTestedFtp =>
                    $"Watt ist ohne getestete FTP nicht erlaubt, nutze {(profile.MaxHeartRate is null ? "rpe" : "bpm")}.",
                { Kind: TargetKind.HeartRate } when profile.MaxHeartRate is null => "Puls ist ohne HFmax nicht erlaubt, nutze rpe.",
                { Kind: TargetKind.HeartRate } t when t.Max > profile.MaxHeartRate => $"Der Puls liegt über der HFmax von {profile.MaxHeartRate}.",
                _ => null
            };
            if (problem is not null)
            {
                return $"„{session.Name}“ am {session.Date:yyyy-MM-dd}: {problem}";
            }
        }
        return null;
    }

    /// <summary>Rechnet Ziele in die passende Einheit um und ergänzt fehlende aus der Zone.</summary>
    /// <returns>true, wenn sich etwas geändert hat.</returns>
    public static bool Update(PlanSession session, Profile profile)
    {
        if (session.ManualTarget)
        {
            return false;
        }
        var kind = Preferred(session.Sport, profile);
        var target = session.Target is { } current ? Convert(current, session, profile, kind) : FromZone(session, profile, kind);
        var steps = Convert(session.Steps, session, profile, kind);
        var description = ConvertText(session, profile, kind);
        if (target == session.Target && ReferenceEquals(steps, session.Steps) && description == session.Description)
        {
            return false;
        }

        (session.TargetKind, session.TargetMin, session.TargetMax) = (target?.Kind, target?.Min, target?.Max);
        session.Steps = steps;
        session.Description = description;
        if (session.Status == PlanSessionStatus.CreatedInGarmin)
        {
            // In Garmin stehen noch die alten Ziele.
            session.Status = PlanSessionStatus.Planned;
        }
        return true;
    }

    /// <summary>Ob alle Ziele im Bereich GA1 bleiben. Ziele ohne Bezugswert zählen nicht.</summary>
    public static bool IsEasy(IEnumerable<WorkoutStep> steps, Profile profile) => Targets(steps).All(target =>
        target is null || Reference(target.Kind, profile) is not { } reference
        || Interpolate(target.Max / reference, target.Kind, TargetKind.HeartRate) <= MaxEasy);

    private static double? Reference(TargetKind kind, Profile profile) => kind switch
    {
        TargetKind.Power => profile.Ftp,
        TargetKind.HeartRate => profile.MaxHeartRate,
        _ => 1
    };

    private static IEnumerable<StepTarget?> Targets(IEnumerable<WorkoutStep> steps) =>
        steps.SelectMany(s => Targets(s.Steps).Append(s.Target));

    private static IReadOnlyList<WorkoutStep> Convert(IReadOnlyList<WorkoutStep> steps, PlanSession session, Profile profile, TargetKind kind)
    {
        var converted = steps.Select(step =>
        {
            var target = step.Target is { } t ? Convert(t, session, profile, kind) : null;
            var inner = Convert(step.Steps, session, profile, kind);
            return target == step.Target && ReferenceEquals(inner, step.Steps) ? step : step with { Target = target, Steps = inner };
        }).ToList();
        return converted.Zip(steps).All(pair => ReferenceEquals(pair.First, pair.Second)) ? steps : converted;
    }

    private static StepTarget? Convert(StepTarget target, PlanSession session, Profile profile, TargetKind kind)
    {
        // Bei Kraft oder Badminton ist eine Anstrengung auch mit HFmax sinnvoll.
        if (target.Kind == kind || (target.Kind == TargetKind.Rpe && !IsEndurance(session.Sport)))
        {
            return target;
        }
        // Ohne Bezugswert lässt sich nicht zurückrechnen, dann hilft nur die Zone.
        return Reference(target.Kind, profile) is { } r
            ? FromIntensity(Interpolate(target.Min / r, target.Kind, TargetKind.HeartRate),
                Interpolate(target.Max / r, target.Kind, TargetKind.HeartRate), profile, kind)
            : FromZone(session, profile, kind);
    }

    private static StepTarget? FromZone(PlanSession session, Profile profile, TargetKind kind)
    {
        if (!IsEndurance(session.Sport) || session.IsFtpTest)
        {
            return null;
        }
        bool Is(string zone) => session.Zone.Contains(zone, StringComparison.OrdinalIgnoreCase);
        return Is("Sweet Spot") ? FromIntensity(0.83, 0.88, profile, kind)
            : Is("GA1") || Is("Zone 2") || Is("Z2") ? FromIntensity(0.60, 0.75, profile, kind)
            : null;
    }

    private static StepTarget FromIntensity(double min, double max, Profile profile, TargetKind kind)
    {
        var reference = kind switch
        {
            TargetKind.Power => (double)profile.Ftp!.Value,
            TargetKind.HeartRate => profile.MaxHeartRate!.Value,
            _ => 1
        };
        int Value(double share) => (int)Math.Round(
            Interpolate(share, TargetKind.HeartRate, kind) * reference, MidpointRounding.AwayFromZero);
        return new StepTarget(kind, Value(min), Value(max));
    }

    /// <summary>Ersetzt Angaben in Prozent der FTP, solange es keine getestete gibt.</summary>
    private static string ConvertText(PlanSession session, Profile profile, TargetKind kind) =>
        profile.HasTestedFtp ? session.Description : FtpShare().Replace(session.Description, match =>
        {
            double Share(int group) => Interpolate(int.Parse(match.Groups[group].Value) / 100.0, TargetKind.Power, TargetKind.HeartRate);
            return Format.Target(FromIntensity(Share(1), Share(2), profile, kind));
        });

    private static double Interpolate(double value, TargetKind from, TargetKind to)
    {
        double Of((double HeartRate, double Power, double Rpe) row, TargetKind kind) =>
            kind switch { TargetKind.HeartRate => row.HeartRate, TargetKind.Power => row.Power, _ => row.Rpe };

        value = Math.Clamp(value, Of(Scale[0], from), Of(Scale[^1], from));
        var i = 1;
        while (i < Scale.Length - 1 && value > Of(Scale[i], from))
        {
            i++;
        }
        var (a, b) = (Scale[i - 1], Scale[i]);
        var share = (value - Of(a, from)) / (Of(b, from) - Of(a, from));
        return Of(a, to) + share * (Of(b, to) - Of(a, to));
    }

    [GeneratedRegex(@"(\d{2,3})\s*(?:-|–|bis)\s*(\d{2,3})\s*%\s*(?:der\s+)?FTP")]
    private static partial Regex FtpShare();
}
