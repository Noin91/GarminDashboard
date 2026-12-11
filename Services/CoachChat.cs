using System.Text;

namespace GarminDashboard.Services;

/// <summary>Ein Gespräch mit Claude, gilt bis zum Neuladen der Seite.</summary>
public class CoachChat(
    ClaudeService claude,
    ClaudeExportService export,
    SyncService sync,
    TrainingPlan plan,
    IWebHostEnvironment environment,
    ILogger<CoachChat> logger)
{
    private readonly List<ChatTurn> _turns = [];

    public IReadOnlyList<ChatTurn> Turns => _turns;
    public bool IsBusy { get; private set; }
    public long TokensUsed { get; private set; }

    /// <summary>Hinweis zur letzten Antwort, etwa eine Fehlermeldung.</summary>
    public string? Notice { get; private set; }

    public void Clear()
    {
        if (!IsBusy)
        {
            _turns.Clear();
            Notice = null;
        }
    }

    /// <returns>true, wenn eine Antwort kam. Sonst bleibt der Verlauf unverändert.</returns>
    public async Task<bool> SendAsync(string text, Action changed, CancellationToken cancellationToken)
    {
        if (IsBusy)
        {
            return false;
        }

        IsBusy = true;
        Notice = null;
        var start = _turns.Count;
        _turns.Add(new ChatTurn(true, text));
        var history = _turns.ToList();
        _turns.Add(new ChatTurn(false, ""));

        var succeeded = false;
        try
        {
            var answer = new StringBuilder();
            string? stopReason = null;
            await foreach (var chunk in claude.StreamAsync(await BuildSystemAsync(), history, cancellationToken))
            {
                TokensUsed += chunk.InputTokens + chunk.OutputTokens;
                stopReason = chunk.StopReason ?? stopReason;
                if (chunk.Text is not null)
                {
                    answer.Append(chunk.Text);
                    _turns[^1] = new ChatTurn(false, answer.ToString());
                    changed();
                }
            }

            succeeded = stopReason != "refusal" && answer.Length > 0;
            Notice = stopReason switch
            {
                "refusal" => "Claude möchte diese Frage nicht beantworten.",
                "max_tokens" => "Die Antwort wurde wegen der Längenbegrenzung abgeschnitten.",
                _ => succeeded ? null : "Claude hat nicht geantwortet. Bitte versuche es noch einmal."
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Seite verlassen: nichts anzuzeigen.
        }
        catch (Exception e)
        {
            // Nur den Typ loggen: Meldungen können Inhalte der Anfrage enthalten.
            logger.LogWarning("Claude-Anfrage fehlgeschlagen: {Type}", e.GetType().Name);
            Notice = ClaudeService.ErrorMessage(e);
        }
        finally
        {
            if (!succeeded)
            {
                _turns.RemoveRange(start, _turns.Count - start);
            }
            IsBusy = false;
        }
        return succeeded;
    }

    private async Task<IReadOnlyList<string>> BuildSystemAsync()
    {
        var prompt = await File.ReadAllTextAsync(Path.Combine(environment.ContentRootPath, "Prompts", "coach.md"));
        var data = sync.Snapshot is { } snapshot
            ? export.Build(snapshot)
            : "Es wurden noch keine Garmin-Daten synchronisiert.";

        var text = new StringBuilder();
        text.Append($"Heute ist {DateTime.Now:dddd, d. MMMM yyyy}.\n\n{data}\n\n");
        text.Append($"# Trainingsplan (erfundene Beispieldaten, HFmax {MockTrainingPlan.SampleMaxHeartRate} angenommen)\n");
        foreach (var w in plan.Workouts)
        {
            text.Append($"- {w.Date:ddd dd.MM.}: {Format.SportName(w.Sport)}, {w.Name}, {Format.Duration(w.Duration)}, " +
                        $"Status {Format.StatusName(w.Status)}. {w.Reason}\n");
        }
        return [prompt, text.ToString()];
    }
}
