using System.Net;
using System.Text.Json;
using GarminDashboard.Persistence;
using GarminDashboard.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GarminDashboard.Tests;

public sealed class CoachChatTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly string _prompt = Path.GetTempFileName();
    private readonly CoachStore _store;
    private readonly TrainingPlanner _planner;
    private readonly FakeClaude _claude;
    private readonly CoachChat _chat;
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Now);

    public CoachChatTests()
    {
        _store = new CoachStore(_database);
        _planner = new TrainingPlanner(new PlanStore(_database));
        _claude = new FakeClaude(_store);
        _chat = CreateChat();
        // Mit HFmax sind Pulsziele erlaubt.
        _store.SaveProfileAsync(new Profile { MaxHeartRate = 190 }).GetAwaiter().GetResult();
    }

    [Fact]
    public async Task Jeder_Tag_hat_sein_eigenes_Gespraech()
    {
        EnqueueOptions();
        Assert.True(await _chat.SuggestAsync(Today));
        Assert.Equal(2, _chat.Turns(Today).Count);
        Assert.Equal(3, (await new DayStore(_database).LoadAsync(Today)).Options.Count);
        // Innerhalb der Anfragekette gehen die Denkblöcke unverändert zurück.
        Assert.Contains("\"signature\":\"abc\"", _claude.Requests[1][1].Content);
        Assert.Contains("tool_result", _claude.Requests[1][2].Content);
        Assert.Equal(("plan", 16_000), (_claude.Sent[0].Model, _claude.Sent[0].MaxTokens));

        _claude.Answers.Enqueue(Text("Gern."));
        Assert.True(await _chat.SendAsync(Today, "Danke"));
        Assert.Equal(4, _chat.Turns(Today).Count);
        Assert.Equal("chat", _claude.Sent[^1].Model);
        // Frühere Nachrichten gehen nur als Text mit, ohne alte Tool-Aufrufe und Denkblöcke.
        Assert.Equal(3, _claude.Requests[^1].Count);
        Assert.DoesNotContain(_claude.Requests[^1], m => m.Content.Contains("tool_") || m.Content.Contains("thinking"));
        Assert.Contains("vorgeschlagene_optionen", _claude.Sent[^1].System[1]);

        _claude.Answers.Enqueue(Text("Hallo."));
        await _chat.SendAsync(Today.AddDays(1), "Und morgen?");
        Assert.Equal(2, _chat.Turns(Today.AddDays(1)).Count);

        var restarted = CreateChat();
        await restarted.LoadAsync(Today);
        Assert.Equal(_chat.Turns(Today), restarted.Turns(Today));
        await using var db = _database.CreateDbContext();
        Assert.Equal(2, db.Conversations.Count());
    }

    [Fact]
    public async Task Das_Gespraech_zum_Tag_kann_den_Plan_nicht_aendern()
    {
        EnqueuePlan();
        Assert.True(await _chat.CreatePlanAsync());
        var before = JsonSerializer.Serialize(_planner.Plan);

        foreach (var tool in new[] { "propose_training_plan", "propose_session_details" })
        {
            _claude.Answers.Enqueue(ToolCall(TrainingPlanTests.PlanJson(Today).ToJsonString(), tool: tool));
        }
        EnqueueOptions();
        Assert.True(await _chat.SendAsync(Today, "Ändere den Plan"));

        Assert.All(_claude.Sent.Skip(2), r => Assert.Equal("propose_day_options", Assert.Single(r.Tools).Name));
        Assert.Equal(before, JsonSerializer.Serialize(_planner.Plan));
    }

    [Fact]
    public async Task Vergangene_Tage_gehen_nicht_an_Claude()
    {
        Assert.False(await _chat.SuggestAsync(Today.AddDays(-1)));
        Assert.Empty(_claude.Requests);
    }

    [Fact]
    public async Task Ungueltiger_Plan_geht_zur_Nachbesserung_zurueck()
    {
        _claude.Answers.Enqueue(ToolCall("""{"weeks":[]}""", tool: "propose_training_plan"));
        EnqueuePlan();

        Assert.True(await _chat.CreatePlanAsync());

        Assert.Contains("\"is_error\":true", _claude.Requests[1][2].Content);
        Assert.NotNull(_planner.Plan);
    }

    [Fact]
    public async Task Fehler_laesst_Gespraech_unveraendert_und_ist_verstaendlich()
    {
        _claude.Answers.Enqueue(Text("Hallo."));
        await _chat.SendAsync(Today, "Hi");

        _claude.Failure = new HttpRequestException("geheimes Detail", null, HttpStatusCode.BadGateway);
        Assert.False(await _chat.SendAsync(Today, "Noch da?"));

        Assert.Equal(2, _chat.Turns(Today).Count);
        Assert.Contains("nicht erreichbar", _chat.Notice(Today));
        Assert.False(_chat.IsBusy);
    }

    [Fact]
    public async Task Plan_bleibt_erhalten_wenn_danach_die_Verbindung_abbricht()
    {
        EnqueuePlan();
        _claude.Answers.TryDequeue(out var plan);
        _claude.Answers.Clear();
        _claude.Answers.Enqueue(plan!);
        _claude.FailWhenEmpty = true;

        Assert.True(await _chat.CreatePlanAsync());

        Assert.NotNull(_planner.Plan);
        Assert.NotNull(_chat.Notice(null));
    }

    [Fact]
    public async Task Abgeschnittener_Plan_wird_nicht_gespeichert()
    {
        _claude.Answers.Enqueue(ToolCall("""{"weeks":[{"number":"Hal""", "max_tokens", "propose_training_plan"));

        Assert.False(await _chat.CreatePlanAsync());

        Assert.Null(_planner.Plan);
        Assert.Contains("abgeschnitten", _chat.Notice(null));
    }

    [Fact]
    public async Task Ohne_Key_kein_Aufruf()
    {
        _claude.Key = false;
        Assert.False(await _chat.CreatePlanAsync());
        Assert.Empty(_claude.Requests);
        Assert.Contains("API-Key", _chat.Notice(null));
    }

    [Fact]
    public async Task Verbrauch_wird_pro_Aufruf_gespeichert_und_berechnet()
    {
        _claude.Answers.Enqueue(Text("Hallo."));
        await _chat.SendAsync(Today, "Hi");

        var usage = Assert.Single(await _store.LoadUsageAsync(DateTime.Now.AddMinutes(-1)));
        Assert.Equal(("chat", 100, 20, 900, 50), (usage.Model, usage.InputTokens, usage.OutputTokens, usage.CacheReadTokens, usage.CacheWriteTokens));
        var price = new ModelPrice { Input = 2, Output = 10, CacheWrite = 2.5m, CacheRead = 0.1m };
        // (100 × 2 + 20 × 10 + 50 × 2,5 + 900 × 0,1) / 1 Mio.
        Assert.Equal(0.000615m, price.CostOf(usage));
    }

    [Fact]
    public async Task Modellwahl_gilt_nur_fuer_bekannte_Modelle()
    {
        Assert.Equal("plan", await _claude.GetModelAsync(planning: true));
        await _store.SaveModelsAsync(new ModelChoice { PlanningModel = "chat", ChatModel = "unbekannt" });
        Assert.Equal("chat", await _claude.GetModelAsync(planning: true));
        Assert.Equal("chat", await _claude.GetModelAsync(planning: false));
    }

    [Fact]
    public async Task Trainingsplan_und_Details_entstehen_in_einer_Anfragekette()
    {
        var start = TrainingPlan.NextMonday(DateOnly.FromDateTime(DateTime.Now));
        _claude.Answers.Enqueue(ToolCall(TrainingPlanTests.PlanJson(start).ToJsonString(), tool: "propose_training_plan"));
        _claude.Answers.Enqueue(Text("Fertig."));

        Assert.True(await _chat.CreatePlanAsync());

        Assert.Equal(start, _planner.Plan!.StartDate);
        Assert.Contains("propose_session_details", _claude.Requests[1][2].Content);
        Assert.All(_claude.Sent, r => Assert.Equal(("plan", 32_000, 2), (r.Model, r.MaxTokens, r.Tools.Count)));
        Assert.Equal(2, (await _store.LoadUsageAsync(DateTime.Now.AddMinutes(-1))).Count);

        Assert.Equal("Fertig.", _chat.PlanSummary);

        var id = _planner.Plan.Sessions.First().Id;
        _claude.Answers.Enqueue(ToolCall($$"""{"sessions":[{"id":{{id}},"steps":[{"type":"Intervall","duration_seconds":3600}]}]}""", tool: "propose_session_details"));
        _claude.Answers.Enqueue(Text("Fertig."));
        Assert.True(await _chat.CreateDetailsAsync(_planner.Plan.Sessions.First()));
        Assert.Single(_planner.Plan.Sessions.First().Steps);
        Assert.False(_chat.IsBusy);
    }

    [Fact]
    public async Task Profil_wird_gespeichert_und_geladen()
    {
        var profile = new Profile { MaxHeartRate = 185, Sports = [Sport.Cycling, Sport.Badminton], FtpTestDate = new DateOnly(2026, 1, 2), Notes = "Freitext" };
        profile.Appointments[6] = "Familie";
        profile.Minutes[2] = 45;
        await _store.SaveProfileAsync(profile);
        profile.Ftp = 220;
        await _store.SaveProfileAsync(profile);

        Assert.Equivalent(profile, await _store.LoadProfileAsync());
    }

    public void Dispose()
    {
        _database.Dispose();
        File.Delete(_prompt);
    }

    private CoachChat CreateChat() => new(_claude, _store, new SeasonStore(_database), new DayStore(_database), _planner,
        new SyncService(null!, new GarminStore(_database), NullLogger<SyncService>.Instance), new AnthropicOptions(), _prompt, NullLogger<CoachChat>.Instance);

    private void EnqueuePlan()
    {
        var start = TrainingPlan.NextMonday(DateOnly.FromDateTime(DateTime.Now));
        _claude.Answers.Enqueue(ToolCall(TrainingPlanTests.PlanJson(start).ToJsonString(), tool: "propose_training_plan"));
        _claude.Answers.Enqueue(Text("Dein Plan steht."));
    }

    private void EnqueueOptions()
    {
        _claude.Answers.Enqueue(ToolCall(DayProposalTests.Json(3).ToJsonString()));
        _claude.Answers.Enqueue(Text("Nimm die erste."));
    }

    private static string[] Text(string text) =>
    [
        Start,
        """{"type":"content_block_start","index":0,"content_block":{"type":"text","text":""}}""",
        $$"""{"type":"content_block_delta","index":0,"delta":{"type":"text_delta","text":{{JsonSerializer.Serialize(text[..2])}} } }""",
        $$"""{"type":"content_block_delta","index":0,"delta":{"type":"text_delta","text":{{JsonSerializer.Serialize(text[2..])}} } }""",
        """{"type":"message_delta","delta":{"stop_reason":"end_turn"},"usage":{"output_tokens":20}}"""
    ];

    private static string[] ToolCall(string input, string stopReason = "tool_use", string tool = "propose_day_options") =>
    [
        Start,
        """{"type":"content_block_start","index":0,"content_block":{"type":"thinking","thinking":"","signature":""}}""",
        """{"type":"content_block_delta","index":0,"delta":{"type":"signature_delta","signature":"abc"}}""",
        $$"""{"type":"content_block_start","index":1,"content_block":{"type":"tool_use","id":"t1","name":"{{tool}}","input":{} } }""",
        $$"""{"type":"content_block_delta","index":1,"delta":{"type":"input_json_delta","partial_json":{{JsonSerializer.Serialize(input)}} } }""",
        $$"""{"type":"message_delta","delta":{"stop_reason":"{{stopReason}}"},"usage":{"output_tokens":20} }"""
    ];

    private const string Start =
        """{"type":"message_start","message":{"usage":{"input_tokens":100,"output_tokens":1,"cache_read_input_tokens":900,"cache_creation_input_tokens":50}}}""";

    /// <summary>Ersetzt die Claude API, es geht keine Anfrage nach außen.</summary>
    private class FakeClaude(CoachStore store) : ClaudeService(new UserSecretsKeyStore("/nicht/vorhanden"), store,
        new AnthropicOptions { PlanningModel = "plan", ChatModel = "chat", Prices = { ["plan"] = new(), ["chat"] = new() } })
    {
        public Queue<string[]> Answers { get; } = new();
        public List<IReadOnlyList<ChatMessage>> Requests { get; } = [];
        public List<ClaudeRequest> Sent { get; } = [];
        public Exception? Failure { get; set; }
        public bool FailWhenEmpty { get; set; }
        public bool Key { get; set; } = true;

        public override bool HasKey => Key;

        public override async IAsyncEnumerable<JsonElement> StreamAsync(ClaudeRequest request,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            Requests.Add([.. request.Messages]);
            Sent.Add(request);
            await Task.Yield();
            if (Failure is not null || (FailWhenEmpty && Answers.Count == 0))
            {
                throw Failure ?? new HttpRequestException();
            }
            foreach (var e in Answers.Dequeue())
            {
                yield return JsonDocument.Parse(e).RootElement;
            }
        }
    }
}
