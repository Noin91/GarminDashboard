using System.Text.Json;
using GarminDashboard.Persistence;

namespace GarminDashboard.Services;

/// <summary>Der aktive 12-Wochen-Plan, für die Anzeige im Speicher gehalten.</summary>
public class TrainingPlanner(PlanStore store)
{
    private const int DetailWeeks = 2;

    /// <summary>Kürzere Aktivitäten gelten nicht als die geplante Einheit.</summary>
    private const double MinMatchShare = 0.5;

    private readonly SemaphoreSlim _changing = new(1, 1);

    public TrainingPlan? Plan { get; private set; }

    public async Task LoadAsync() => Plan = await store.LoadActiveAsync();

    /// <returns>Antwort an Claude. Bei Erfolg mit den Einheiten, für die noch Schritte fehlen.</returns>
    public async Task<(string Answer, bool Succeeded)> CreateAsync(JsonElement input, string model, Season? season, Profile profile, DateOnly today)
    {
        var (plan, error) = PlanProposal.ParsePlan(input, TrainingPlan.NextMonday(today), season);
        error ??= plan!.Sessions.Select(s => TargetZones.Problem(s, profile)).FirstOrDefault(p => p is not null);
        if (plan is null || error is not null)
        {
            return ($"Nicht gespeichert. {error}", false);
        }

        plan.CreatedAt = DateTime.Now;
        plan.Model = model;
        await LockedAsync(() => store.ActivateAsync(plan));

        var open = Plan!.Weeks.Where(w => w.Number <= DetailWeeks).SelectMany(w => w.Sessions)
            .Where(s => s.NeedsDetails).OrderBy(s => s.Date).ToList();
        var answer = "Plan gespeichert.";
        return (open.Count == 0 ? answer
            : $"{answer} Rufe jetzt propose_session_details für diese Einheiten auf:\n" +
              string.Join("\n", open.Select(s => s.Summary)), true);
    }

    public async Task<(string Answer, bool Succeeded)> AddDetailsAsync(JsonElement input, Profile profile, DateOnly today)
    {
        var (details, error) = PlanProposal.ParseDetails(input);
        if (details is not null)
        {
            error = "Es gibt keinen aktiven Plan.";
            await LockedAsync(() => store.ChangeActiveAsync(plan =>
            {
                var sessions = plan.Sessions.Where(s => details.ContainsKey(s.Id)).ToList();
                error = sessions.Count < details.Count ? "Eine id gehört zu keiner Einheit des Plans."
                    : sessions.FirstOrDefault(s => !s.CanChange(today)) is { } fixedSession ? Unchangeable(fixedSession)
                    : sessions.Any(s => s.Steps.Count > 0) ? "Eine Einheit hat schon Schritte."
                    : null;
                if (error is not null)
                {
                    return false;
                }
                foreach (var session in sessions)
                {
                    session.Steps = details[session.Id];
                }
                error = sessions.Select(s => TargetZones.Problem(s, profile)).FirstOrDefault(p => p is not null);
                return error is null;
            }));
        }
        return error is null ? ($"Schritte für {details!.Count} Einheiten gespeichert.", true) : ($"Nicht gespeichert. {error}", false);
    }

    /// <summary>Ändert eine Einheit von Hand. Passen die Schritte nicht mehr, werden sie verworfen.</summary>
    /// <param name="unit">bpm, watt oder rpe, leer für kein Ziel.</param>
    /// <returns>null oder eine Fehlermeldung.</returns>
    public async Task<string?> EditAsync(int sessionId, DateOnly date, int? minutes, string unit, int? min, int? max, Profile profile)
    {
        string? error = "Die Einheit gibt es nicht mehr.";
        await LockedAsync(() => store.ChangeActiveAsync(plan =>
        {
            if (plan.Sessions.FirstOrDefault(s => s.Id == sessionId) is { } session)
            {
                error = Edit(plan, session, date, minutes, unit, min, max, profile);
            }
            return error is null;
        }));
        return error;
    }

    public Task SetStatusAsync(int sessionId, PlanSessionStatus status) => LockedAsync(() => store.ChangeActiveAsync(plan =>
    {
        if (plan.Sessions.FirstOrDefault(s => s.Id == sessionId) is not { } session)
        {
            return false;
        }
        if (status != PlanSessionStatus.Completed && session.ActivityId is not null)
        {
            session.ActivityId = null;
            session.MatchRejected = true;
        }
        session.Status = status;
        return true;
    }));

    /// <summary>Passt die Ziele kommender Einheiten an das Profil an, etwa nach einem FTP-Test.</summary>
    public Task UpdateTargetsAsync(Profile profile, DateOnly today) => LockedAsync(() => store.ChangeActiveAsync(plan =>
        // Count statt Any: Jede Einheit soll umgerechnet werden.
        plan.Sessions.Where(s => s.CanChange(today)).Count(s => TargetZones.Update(s, profile)) > 0));

    /// <summary>Ordnet Garmin-Aktivitäten geplanten Einheiten desselben Tages und Sports zu.</summary>
    public async Task MatchAsync(GarminSnapshot? data)
    {
        if (data is null || Plan is null)
        {
            return;
        }
        await LockedAsync(() => store.ChangeActiveAsync(plan =>
        {
            var used = plan.Sessions.Select(s => s.ActivityId).OfType<string>().ToHashSet();
            var changed = false;
            foreach (var session in plan.Sessions.Where(s => s is { ActivityId: null, MatchRejected: false }
                && s.Status != PlanSessionStatus.Skipped).OrderByDescending(s => s.Minutes))
            {
                var match = data.Activities
                    .Where(a => DateOnly.FromDateTime(a.Start) == session.Date && a.Sport == session.Sport && !used.Contains(a.Id)
                        && a.Duration.TotalMinutes >= session.Minutes * MinMatchShare)
                    .MaxBy(a => a.Duration);
                if (match is not null)
                {
                    used.Add(match.Id);
                    session.ActivityId = match.Id;
                    session.Status = PlanSessionStatus.Completed;
                    changed = true;
                }
            }
            return changed;
        }));
    }

    private static string? Edit(TrainingPlan plan, PlanSession session, DateOnly date, int? minutes, string unit, int? min, int? max, Profile profile)
    {
        if (session.IsDone)
        {
            return "Setze zuerst den Status zurück.";
        }
        if (plan.WeekOf(date) is not { } week)
        {
            return $"Das Datum muss zwischen {plan.StartDate:dd.MM.yyyy} und {plan.EndDate:dd.MM.yyyy} liegen.";
        }
        if (minutes is not (>= 5 and <= 1440))
        {
            return "Die Dauer muss zwischen 5 und 1440 Minuten liegen.";
        }
        StepTarget? target;
        try
        {
            target = unit.Length == 0 ? null : StepProposal.ToTarget(unit, min, max, session.Name);
        }
        catch (StepProposal.InvalidProposalException e)
        {
            return e.Message;
        }

        var targetChanged = target != session.Target;
        var contentChanged = targetChanged || minutes != session.Minutes;
        if (!contentChanged && date == session.Date)
        {
            return null;
        }
        if (contentChanged)
        {
            session.Steps = [];
        }
        session.ManualTarget |= targetChanged;
        if (date != session.Date)
        {
            // Am neuen Tag darf wieder eine Aktivität zugeordnet werden.
            session.MatchRejected = false;
            var oldWeek = plan.WeekOf(session.Date)!;
            if (oldWeek != week)
            {
                oldWeek.Sessions.Remove(session);
                week.Sessions.Add(session);
            }
        }
        (session.Date, session.Minutes) = (date, minutes.Value);
        (session.TargetKind, session.TargetMin, session.TargetMax) = (target?.Kind, target?.Min, target?.Max);
        if (session.Status == PlanSessionStatus.CreatedInGarmin)
        {
            // In Garmin steht noch der alte Stand.
            session.Status = PlanSessionStatus.Planned;
        }
        return TargetZones.Problem(session, profile);
    }

    private static string Unchangeable(PlanSession session) =>
        $"Die Einheit {session.Id} ist vergangen oder erledigt und bleibt unverändert.";

    private async Task LockedAsync(Func<Task> change)
    {
        await _changing.WaitAsync();
        try
        {
            await change();
            await LoadAsync();
        }
        finally
        {
            _changing.Release();
        }
    }
}
