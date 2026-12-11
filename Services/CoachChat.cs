using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using GarminDashboard.Persistence;

namespace GarminDashboard.Services;

/// <summary>
/// Alle Anfragen an Claude: der 12-Wochen-Plan und je Trainingstag ein Gespräch.
/// Läuft auch weiter, wenn die Seite verlassen wird.
/// </summary>
public class CoachChat(
    ClaudeService claude,
    CoachStore store,
    SeasonStore seasons,
    DayStore days,
    TrainingPlanner planner,
    SyncService sync,
    AnthropicOptions options,
    string promptPath,
    ILogger<CoachChat> logger)
{
    /// <summary>Antwort, Vorschläge, Details und einige Nachbesserungen.</summary>
    private const int MaxRounds = 6;

    private const int MaxHistoryTurns = 20;

    private enum Mode { CreatePlan, Details, Day }

    private record Conversation(int Id, List<ChatMessage> Messages);

    /// <param name="Date">Trainingstag, null bei Anfragen zum Plan.</param>
    private record Context(Mode Mode, DateOnly? Date, string Model, Season? Season, Profile Profile, DateOnly Today);

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    private readonly Lock _lock = new();
    private readonly ConcurrentDictionary<DateOnly, Conversation> _conversations = new();
    private DateOnly? _noticeDate;
    private string? _notice;

    /// <summary>Gespräch der laufenden Anfrage, solange sie noch nicht gespeichert ist.</summary>
    private IReadOnlyList<ChatTurn> _running = [];

    public bool IsBusy { get; private set; }

    /// <summary>Trainingstag der laufenden Anfrage, null bei Anfragen zum Plan.</summary>
    public DateOnly? BusyDate { get; private set; }

    /// <summary>Was Claude gerade tut, solange noch kein Text kommt.</summary>
    public string Activity { get; private set; } = "";

    /// <summary>Claudes Zusammenfassung zum zuletzt erzeugten Plan, nicht gespeichert.</summary>
    public string PlanSummary { get; private set; } = "";

    /// <summary>Meldet neuen Text oder einen neuen Zustand, auch aus anderen Threads.</summary>
    public event Action? Changed;

    /// <summary>Das Gespräch zu einem Tag. Vorher <see cref="LoadAsync"/> aufrufen.</summary>
    public IReadOnlyList<ChatTurn> Turns(DateOnly date) =>
        IsBusy && BusyDate == date ? _running
        : _conversations.TryGetValue(date, out var conversation) ? ToTurns(conversation.Messages) : [];

    /// <summary>Hinweis zur letzten Antwort, etwa eine Fehlermeldung.</summary>
    /// <param name="date">null für den Plan.</param>
    public string? Notice(DateOnly? date) => _noticeDate == date ? _notice : null;

    public async Task LoadAsync(DateOnly date)
    {
        if (!_conversations.ContainsKey(date))
        {
            var (id, messages) = await store.LoadConversationAsync(date);
            _conversations.TryAdd(date, new Conversation(id, messages));
        }
    }

    /// <summary>Erzeugt einen 12-Wochen-Plan. Ein bisheriger wird erst archiviert, wenn der neue gespeichert ist.</summary>
    public Task<bool> CreatePlanAsync() => RunAsync(
        $"Erstelle meinen Trainingsplan über {TrainingPlan.WeekCount} Wochen ab Montag, " +
        $"{TrainingPlan.NextMonday(Today):yyyy-MM-dd}. " +
        "Erzeuge danach die Schritte für die ersten zwei Wochen.", Mode.CreatePlan);

    /// <summary>Erzeugt die Schritte einer Einheit, die noch keine hat.</summary>
    public Task<bool> CreateDetailsAsync(PlanSession session) => RunAsync(
        "Erzeuge die Schritte für: " + session.Summary, Mode.Details);

    /// <summary>Lässt Claude Optionen für einen Tag vorschlagen. Der Plan bleibt unverändert.</summary>
    public Task<bool> SuggestAsync(DateOnly date) => RunAsync(
        $"Schlage mir Optionen für mein Training am {date.ToString("dddd, d. MMMM", German)} vor.", Mode.Day, date);

    public Task<bool> SendAsync(DateOnly date, string text) => RunAsync(text, Mode.Day, date, planning: false);

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    /// <returns>true, wenn eine Antwort kam. Sonst bleibt das Gespräch unverändert.</returns>
    private async Task<bool> RunAsync(string text, Mode mode, DateOnly? date = null, bool planning = true)
    {
        if (!claude.HasKey)
        {
            SetNotice(date, "Es ist noch kein Claude-API-Key hinterlegt. Trage ihn in den Einstellungen ein.");
            Changed?.Invoke();
            return false;
        }
        // Vergangene Tage lassen sich nur noch ansehen.
        if (date < Today || !TryBegin(date))
        {
            return false;
        }

        List<ChatMessage> added = [UserMessage(text, Block("text", "text", text))];
        var answered = false;
        // Ein gespeicherter Vorschlag zählt auch, wenn danach die Verbindung abbricht.
        var proposed = false;
        try
        {
            IReadOnlyList<ChatMessage> history = [];
            if (date is { } day)
            {
                await LoadAsync(day);
                history = _conversations[day].Messages;
                _running = [.. ToTurns(history), new ChatTurn(true, text), new ChatTurn(false, "")];
            }
            Changed?.Invoke();

            await planner.MatchAsync(sync.Snapshot);
            var context = new Context(mode, date, await claude.GetModelAsync(planning), await seasons.LoadAsync(),
                await store.LoadProfileAsync(), Today);
            string[] system = [await File.ReadAllTextAsync(promptPath), "# Daten\n" + await DataAsync(context)];
            // Für die Anfrage samt Denkblöcken, gespeichert wird ohne: Sie gelten nur
            // innerhalb derselben Anfragekette mit unveränderten Daten.
            List<ChatMessage> sent = [.. ToHistory(history), .. added];

            for (var round = 0; round < MaxRounds && !answered; round++)
            {
                var response = await ReadAsync(new ClaudeRequest(context.Model, MaxTokens(mode), Tools(mode), system, sent,
                    Thorough: mode == Mode.CreatePlan), date);
                if (response.StopReason == "refusal")
                {
                    SetNotice(date, "Claude möchte diese Anfrage nicht beantworten.");
                    break;
                }
                if (response.StopReason == "max_tokens" && response.UsesTool)
                {
                    SetNotice(date, $"Die Antwort war zu lang und wurde abgeschnitten. Erhöhe Anthropic:{MaxTokensName(mode)} in appsettings.json.");
                    break;
                }

                var content = response.Content(withThinking: false);
                if (content.Count == 0)
                {
                    SetNotice(date, proposed ? null : "Claude hat nicht geantwortet. Bitte versuche es noch einmal.");
                    break;
                }
                added.Add(AssistantMessage(response.Text, content));
                sent.Add(AssistantMessage("", response.Content(withThinking: true)));

                if (!response.UsesTool)
                {
                    SetNotice(date, response.StopReason == "max_tokens" ? "Die Antwort wurde wegen der Längenbegrenzung abgeschnitten." : null);
                    answered = true;
                    break;
                }

                List<JsonNode> results = [];
                foreach (var call in content.Where(b => b!["type"]!.GetValue<string>() == "tool_use"))
                {
                    var (answer, succeeded) = await RunToolAsync(call!, context);
                    proposed |= succeeded;
                    var result = Block("tool_result", "tool_use_id", call!["id"]!.GetValue<string>());
                    result["content"] = answer;
                    result["is_error"] = !succeeded;
                    results.Add(result);
                }
                var reply = UserMessage("", [.. results]);
                added.Add(reply);
                sent.Add(reply);
                Changed?.Invoke();
            }

            if (!answered && !proposed && _notice is null)
            {
                SetNotice(date, "Claude hat keinen gültigen Vorschlag geliefert. Bitte versuche es noch einmal.");
            }
        }
        catch (Exception e)
        {
            Fail(date, e);
        }

        try
        {
            if (mode == Mode.CreatePlan && proposed)
            {
                PlanSummary = ToTurns(added).LastOrDefault(t => !t.FromUser)?.Text ?? "";
            }
            if (date is { } day && (answered || proposed))
            {
                await SaveAsync(day, added);
            }
        }
        catch (Exception e)
        {
            Fail(date, e);
        }
        finally
        {
            End();
        }
        return answered || proposed;
    }

    private async Task<ResponseReader> ReadAsync(ClaudeRequest request, DateOnly? date)
    {
        var response = new ResponseReader();
        var shown = date is null ? "" : _running[^1].Text;
        try
        {
            await foreach (var e in claude.StreamAsync(request))
            {
                response.Add(e);
                Activity = response.UsesTool ? "Stellt die Einheiten zusammen …" : "Denkt nach …";
                if (date is not null)
                {
                    _running = [.. _running.SkipLast(1), new ChatTurn(false, Join(shown, response.Text))];
                }
                Changed?.Invoke();
            }
        }
        finally
        {
            await SaveUsageAsync(response.Usage, request.Model);
        }
        return response;
    }

    private async Task SaveAsync(DateOnly date, List<ChatMessage> added)
    {
        // Nach einem Abbruch kann ein Tool-Aufruf ohne Ergebnis am Ende stehen.
        if (added[^1] is { FromUser: false } last && last.Content.Contains("\"tool_use\""))
        {
            added.RemoveAt(added.Count - 1);
        }
        var (id, messages) = _conversations[date];
        if (id == 0)
        {
            id = await store.StartConversationAsync(date);
        }
        await store.AddMessagesAsync(id, added);
        _conversations[date] = new Conversation(id, [.. messages, .. added]);
    }

    private async Task<string> DataAsync(Context context)
    {
        var now = DateTime.Now;
        if (context.Date is not { } date)
        {
            return TrainingContextBuilder.Build(context.Profile, context.Season, sync.Snapshot, now, planner.Plan);
        }
        var monday = TrainingPlan.MondayOf(date);
        return TrainingContextBuilder.BuildDay(context.Profile, context.Season, sync.Snapshot, now, planner.Plan,
            await days.LoadAsync(date), await days.LoadOverridesAsync(monday, monday.AddDays(6)));
    }

    private int MaxTokens(Mode mode) => mode switch
    {
        Mode.CreatePlan => options.PlanMaxTokens,
        _ => options.DayMaxTokens
    };

    private static string MaxTokensName(Mode mode) => mode switch
    {
        Mode.CreatePlan => nameof(AnthropicOptions.PlanMaxTokens),
        _ => nameof(AnthropicOptions.DayMaxTokens)
    };

    /// <summary>Nur die nötigen Tools: Im Gespräch zu einem Tag kann Claude den Plan nicht ändern.</summary>
    private static IReadOnlyList<ClaudeTool> Tools(Mode mode) => mode switch
    {
        Mode.CreatePlan => [PlanProposal.PlanTool, PlanProposal.DetailsTool],
        Mode.Details => [PlanProposal.DetailsTool],
        _ => [DayProposal.Tool]
    };

    private async Task<(string Answer, bool Succeeded)> RunToolAsync(JsonNode call, Context context)
    {
        var name = call["name"]?.GetValue<string>();
        var input = JsonSerializer.SerializeToElement(call["input"]);
        if (!Tools(context.Mode).Any(t => t.Name == name))
        {
            return ("Dieses Tool gibt es hier nicht.", false);
        }
        if (name == PlanProposal.PlanTool.Name)
        {
            return await planner.CreateAsync(input, context.Model, context.Season, context.Profile, context.Today);
        }
        if (name == PlanProposal.DetailsTool.Name)
        {
            return await planner.AddDetailsAsync(input, context.Profile, context.Today);
        }

        var date = context.Date!.Value;
        var (proposed, error) = DayProposal.Parse(input, new DayProposal.Rules(date, context.Season, context.Profile,
            DayValues.Of(sync.Snapshot, date).Readiness, planner.Plan?.SessionsOn(date) ?? []));
        if (proposed is null)
        {
            return ($"Nicht gespeichert. {error}", false);
        }
        await days.SaveOptionsAsync(date, proposed);
        return ("Gespeichert. Die Optionen sind jetzt als Karten zu sehen.", true);
    }

    private async Task SaveUsageAsync(ApiUsage usage, string model)
    {
        // Ohne Tokens kam gar keine Antwort zustande.
        if (usage.InputTokens + usage.CacheReadTokens + usage.CacheWriteTokens + usage.OutputTokens > 0)
        {
            usage.At = DateTime.Now;
            usage.Model = model;
            await store.AddUsageAsync(usage);
        }
    }

    private bool TryBegin(DateOnly? date)
    {
        lock (_lock)
        {
            if (IsBusy)
            {
                return false;
            }
            (_running, BusyDate, IsBusy) = ([], date, true);
        }
        SetNotice(date, null);
        PlanSummary = date is null ? "" : PlanSummary;
        Activity = "Denkt nach …";
        return true;
    }

    private void End()
    {
        IsBusy = false;
        Changed?.Invoke();
    }

    private void SetNotice(DateOnly? date, string? text) => (_noticeDate, _notice) = (date, text);

    private void Fail(DateOnly? date, Exception e)
    {
        // Nur den Typ loggen: Meldungen können Inhalte der Anfrage enthalten.
        logger.LogWarning("Claude-Anfrage fehlgeschlagen: {Type}", e.GetType().Name);
        SetNotice(date, ClaudeService.ErrorMessage(e));
    }

    /// <summary>
    /// Frühere Nachrichten als reiner Text: Plan und Optionen stehen im Datenpaket,
    /// alte Tool-Aufrufe wären nur teuer und überholt.
    /// </summary>
    private static IEnumerable<ChatMessage> ToHistory(IEnumerable<ChatMessage> messages) => ToTurns(messages)
        .TakeLast(MaxHistoryTurns).SkipWhile(t => !t.FromUser)
        .Select(t => new ChatMessage { FromUser = t.FromUser, Content = new JsonArray(Block("text", "text", t.Text)).ToJsonString() });

    private static List<ChatTurn> ToTurns(IEnumerable<ChatMessage> messages)
    {
        List<ChatTurn> turns = [];
        foreach (var message in messages.Where(m => m.Text.Length > 0))
        {
            // Text vor und nach einem Tool-Aufruf gehört zu derselben Antwort.
            if (!message.FromUser && turns.Count > 0 && !turns[^1].FromUser)
            {
                turns[^1] = new ChatTurn(false, Join(turns[^1].Text, message.Text));
            }
            else
            {
                turns.Add(new ChatTurn(message.FromUser, message.Text));
            }
        }
        return turns;
    }

    private static string Join(string first, string second) =>
        first.Length == 0 || second.Length == 0 ? first + second : $"{first}\n\n{second}";

    private static JsonObject Block(string type, string name, string value) => new() { ["type"] = type, [name] = value };

    private static ChatMessage UserMessage(string text, params JsonNode[] blocks) =>
        new() { FromUser = true, Text = text, Content = new JsonArray(blocks).ToJsonString() };

    private static ChatMessage AssistantMessage(string text, JsonArray content) =>
        new() { Text = text, Content = content.ToJsonString() };
}
