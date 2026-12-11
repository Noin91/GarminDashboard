using System.Text.Json;
using System.Text.Json.Nodes;
using GarminDashboard.Persistence;
using GarminDashboard.Services;
using Xunit;

namespace GarminDashboard.Tests;

public sealed class TrainingPlanTests : IDisposable
{
    /// <summary>Ein Donnerstag, der Plan beginnt am 19.01.</summary>
    private static readonly DateOnly Today = new(2026, 1, 15);
    private static readonly DateOnly Start = new(2026, 1, 19);
    private static readonly Profile Profile = new() { MaxHeartRate = 190 };
    private readonly TestDatabase _database = new();
    private readonly TrainingPlanner _planner;

    public TrainingPlanTests() => _planner = new TrainingPlanner(new PlanStore(_database));

    public void Dispose() => _database.Dispose();

    /// <summary>Gültiger Plan: je Woche Rad am Dienstag und Badminton am Mittwoch.</summary>
    public static JsonObject PlanJson(DateOnly start) => new()
    {
        ["weeks"] = new JsonArray([.. Enumerable.Range(0, 12).Select(i => (JsonNode)new JsonObject
        {
            ["number"] = i + 1, ["phase"] = "Basis", ["focus"] = "Grundlage", ["recovery"] = i % 4 == 3,
            ["target_hours"] = 5.5, ["target_tss"] = 250,
            ["sessions"] = new JsonArray(
                Session(start.AddDays(7 * i + 1), "Rad", "GA1", 60), Session(start.AddDays(7 * i + 2), "Badminton", "Badminton", 90))
        })])
    };

    private static JsonObject Session(DateOnly date, string sport, string name, int minutes)
    {
        return new JsonObject
        {
            ["date"] = date.ToString("yyyy-MM-dd"), ["sport"] = sport, ["name"] = name, ["minutes"] = minutes, ["zone"] = "GA1",
            ["target_unit"] = "bpm", ["target_min"] = 110, ["target_max"] = 130, ["key_session"] = false,
            ["optional"] = false, ["description"] = ""
        };
    }

    private static JsonElement Element(JsonNode node) => JsonSerializer.SerializeToElement(node);

    private static JsonElement Details(params int[] ids) => Element(new JsonObject
    {
        ["sessions"] = new JsonArray([.. ids.Select(id => (JsonNode)new JsonObject
        {
            ["id"] = id, ["steps"] = new JsonArray(new JsonObject { ["type"] = "Intervall", ["duration_seconds"] = 3600 })
        })])
    });

    private async Task<List<PlanSession>> CreateAsync()
    {
        var (answer, succeeded) = await _planner.CreateAsync(Element(PlanJson(Start)), "modell", null, Profile, Today);
        Assert.True(succeeded, answer);
        return _planner.Plan!.Sessions.ToList();
    }

    [Theory]
    [InlineData(2026, 1, 15, 2026, 1, 19)]
    [InlineData(2026, 1, 18, 2026, 1, 19)]
    [InlineData(2026, 1, 19, 2026, 1, 19)]
    public void Plan_beginnt_am_naechsten_Montag(int y, int m, int d, int y2, int m2, int d2) =>
        Assert.Equal(new DateOnly(y2, m2, d2), TrainingPlan.NextMonday(new DateOnly(y, m, d)));

    [Fact]
    public async Task Neuer_Plan_archiviert_den_alten()
    {
        var sessions = await CreateAsync();
        Assert.Equal(24, sessions.Count);
        Assert.Equal((Start, "modell"), (_planner.Plan!.StartDate, _planner.Plan.Model));
        var first = _planner.Plan.Id;

        await CreateAsync();

        Assert.NotEqual(first, _planner.Plan!.Id);
        await using var db = _database.CreateDbContext();
        Assert.Equal([PlanStatus.Archived, PlanStatus.Active], db.TrainingPlans.OrderBy(p => p.Id).Select(p => p.Status).ToList());
        Assert.Equal(48, db.Set<PlanSession>().Count());
    }

    [Fact]
    public async Task Details_werden_nur_fuer_die_ersten_zwei_Wochen_ohne_feste_Termine_verlangt()
    {
        var (answer, _) = await _planner.CreateAsync(Element(PlanJson(Start)), "modell", null, Profile, Today);
        Assert.Equal(2, answer.Split('\n').Count(line => line.StartsWith("id ")));
        Assert.DoesNotContain("Badminton", answer);
    }

    [Fact]
    public async Task Ungueltiger_Plan_laesst_den_alten_aktiv()
    {
        await CreateAsync();
        var id = _planner.Plan!.Id;
        var season = new Season { Rules = [new SeasonRule { Key = "rest_day", Weekday = DayOfWeek.Tuesday }] };

        var (answer, succeeded) = await _planner.CreateAsync(Element(PlanJson(Start)), "modell", season, Profile, Today);

        Assert.False(succeeded);
        Assert.Contains("Ruhetag", answer);
        Assert.Equal(id, _planner.Plan!.Id);
    }

    [Theory]
    [InlineData("\"number\":12", "\"number\":13")]
    [InlineData("2026-01-20", "2026-01-27")]
    [InlineData("\"Rad\"", "\"Quidditch\"")]
    [InlineData("\"minutes\":60", "\"minutes\":0")]
    [InlineData("\"target_min\":110", "\"target_min\":200")]
    [InlineData("\"target_unit\":\"bpm\"", "\"target_unit\":\"egal\"")]
    [InlineData("\"target_hours\":5.5", "\"target_hours\":500")]
    public void Ungueltige_Plaene_werden_abgelehnt(string from, string to)
    {
        // Umlautfreie Ausgabe reicht hier, ersetzt wird nur ASCII.
        var json = PlanJson(Start).ToJsonString().Replace(from, to);
        var (plan, error) = PlanProposal.ParsePlan(JsonDocument.Parse(json).RootElement, Start, null);
        Assert.Null(plan);
        Assert.NotNull(error);
    }

    [Fact]
    public void Plan_braucht_genau_zwoelf_Wochen()
    {
        var json = PlanJson(Start);
        json["weeks"]!.AsArray().RemoveAt(11);
        Assert.Contains("12", PlanProposal.ParsePlan(Element(json), Start, null).Error);
    }

    [Fact]
    public void Strikte_Schemas_bleiben_unter_der_Grenze_der_API()
    {
        static int Optional(JsonElement schema)
        {
            var count = 0;
            if (schema.ValueKind == JsonValueKind.Object)
            {
                if (schema.TryGetProperty("properties", out var properties) && schema.TryGetProperty("required", out var required))
                {
                    Assert.False(schema.GetProperty("additionalProperties").GetBoolean());
                    count += properties.EnumerateObject().Count() - required.GetArrayLength();
                }
                count += schema.EnumerateObject().Sum(p => Optional(p.Value));
            }
            return count;
        }
        static int All(params ClaudeTool[] tools) => tools.Sum(t => Optional(JsonSerializer.SerializeToElement(t.Schema)));

        Assert.Equal(0, All(PlanProposal.PlanTool));
        Assert.InRange(All(PlanProposal.PlanTool, PlanProposal.DetailsTool), 1, 24);
        Assert.InRange(All(DayProposal.Tool), 1, 24);
    }

    [Fact]
    public async Task Details_werden_gespeichert_und_fremde_ids_abgelehnt()
    {
        var sessions = await CreateAsync();
        Assert.False((await _planner.AddDetailsAsync(Details(sessions[0].Id, 9999), Profile, Today)).Succeeded);
        Assert.All(_planner.Plan!.Sessions, s => Assert.Empty(s.Steps));

        Assert.True((await _planner.AddDetailsAsync(Details(sessions[0].Id), Profile, Today)).Succeeded);
        Assert.Equal(60, Assert.Single(_planner.Plan!.Sessions.First().Steps).Duration.TotalMinutes);
    }

    private Task<string?> EditAsync(PlanSession s, DateOnly? date = null, int? minutes = null, string unit = "bpm", int? min = 110, int? max = 130) =>
        _planner.EditAsync(s.Id, date ?? s.Date, minutes ?? s.Minutes, unit, min, max, Profile);

    [Fact]
    public async Task Verschieben_von_Hand_behaelt_die_Schritte()
    {
        var session = (await CreateAsync())[0];
        await _planner.AddDetailsAsync(Details(session.Id), Profile, Today);

        Assert.Null(await EditAsync(session, date: Start.AddDays(8)));

        var plan = _planner.Plan!;
        Assert.DoesNotContain(plan.Weeks[0].Sessions, s => s.Id == session.Id);
        var moved = plan.Weeks[1].Sessions.Single(s => s.Id == session.Id);
        Assert.Equal(Start.AddDays(8), moved.Date);
        Assert.Single(moved.Steps);
        Assert.False(moved.ManualTarget);
    }

    [Fact]
    public async Task Geaenderter_Inhalt_verwirft_Schritte_und_Garmin_Status()
    {
        var session = (await CreateAsync())[0];
        await _planner.AddDetailsAsync(Details(session.Id), Profile, Today);
        await _planner.SetStatusAsync(session.Id, PlanSessionStatus.CreatedInGarmin);

        Assert.Null(await EditAsync(session, minutes: 45, unit: "", min: null, max: null));

        var changed = _planner.Plan!.Sessions.First();
        Assert.Equal((45, PlanSessionStatus.Planned), (changed.Minutes, changed.Status));
        Assert.Empty(changed.Steps);

        // Ein von Hand gesetztes Ziel rechnet die App nicht wieder um.
        await _planner.UpdateTargetsAsync(Profile, Today);
        Assert.Null(_planner.Plan!.Sessions.First().Target);
    }

    [Fact]
    public async Task Ungueltige_Eingaben_von_Hand_speichern_nichts()
    {
        var session = (await CreateAsync())[0];
        Assert.NotNull(await EditAsync(session, date: Start.AddDays(-1)));
        Assert.NotNull(await EditAsync(session, minutes: 2));
        Assert.NotNull(await EditAsync(session, min: 140));
        Assert.NotNull(await EditAsync(session, max: 195));
        Assert.Contains("Watt", await EditAsync(session, unit: "watt", min: 150, max: 160));
        await _planner.SetStatusAsync(session.Id, PlanSessionStatus.Completed);
        Assert.NotNull(await EditAsync(session, minutes: 50));
        Assert.Equal((session.Date, 60), (_planner.Plan!.Sessions.First().Date, _planner.Plan.Sessions.First().Minutes));
    }

    [Fact]
    public async Task Schritte_gibt_es_nur_fuer_kommende_Einheiten_ohne_Schritte()
    {
        var sessions = await CreateAsync();
        await _planner.SetStatusAsync(sessions[4].Id, PlanSessionStatus.Completed);
        foreach (var id in new[] { sessions[0].Id, sessions[4].Id })
        {
            Assert.False((await _planner.AddDetailsAsync(Details(id), Profile, Start.AddDays(7))).Succeeded);
        }
        Assert.True((await _planner.AddDetailsAsync(Details(sessions[0].Id), Profile, Today)).Succeeded);
        Assert.False((await _planner.AddDetailsAsync(Details(sessions[0].Id), Profile, Today)).Succeeded);
    }

    [Fact]
    public async Task Garmin_Aktivitaet_wird_zugeordnet_und_bleibt_nach_Widerspruch_getrennt()
    {
        var session = (await CreateAsync())[0];
        TrainingActivity Ride(string id, int minutes) => new(id, session.Date.ToDateTime(new(18, 0)), Sport.Cycling, "", TimeSpan.FromMinutes(minutes));

        await _planner.MatchAsync(new GarminSnapshot(DateTime.Now, [], [Ride("kurz", 10)]));
        Assert.Equal(PlanSessionStatus.Planned, _planner.Plan!.Sessions.First().Status);

        var data = new GarminSnapshot(DateTime.Now, [], [Ride("kurz", 10), Ride("lang", 55)]);
        await _planner.MatchAsync(data);
        Assert.Equal((PlanSessionStatus.Completed, "lang"), (_planner.Plan!.Sessions.First().Status, _planner.Plan.Sessions.First().ActivityId));

        await _planner.SetStatusAsync(session.Id, PlanSessionStatus.Skipped);
        await _planner.SetStatusAsync(session.Id, PlanSessionStatus.Planned);
        await _planner.MatchAsync(data);
        Assert.Equal(PlanSessionStatus.Planned, _planner.Plan!.Sessions.First().Status);
    }

    [Fact]
    public void Wochenumfang_zaehlt_nur_die_Woche_und_nennt_fehlende_TSS()
    {
        TrainingActivity Ride(int day, double? tss) => new($"{day}", Start.AddDays(day).ToDateTime(new(18, 0)), Sport.Cycling, "", TimeSpan.FromMinutes(90)) { TrainingStressScore = tss };
        var actual = WeekActual.Of([Ride(-1, 50), Ride(0, 60.4), Ride(6, null), Ride(7, 50)], Start);
        Assert.Equal(new WeekActual(3, 2, 90, 60, 1), actual);
    }

    [Fact]
    public async Task Datenpaket_enthaelt_Plan_und_Historie()
    {
        await CreateAsync();
        var ride = new TrainingActivity("x", new(2026, 1, 6, 18, 0, 0), Sport.Cycling, "", TimeSpan.FromMinutes(90));
        var json = JsonNode.Parse(TrainingContextBuilder.Build(new Profile(), null, new GarminSnapshot(DateTime.Now, [], [ride]),
            Today.ToDateTime(new(7, 0)), _planner.Plan))!;

        Assert.Equal(12, json["trainingsplan"]!["wochen"]!.AsArray().Count);
        Assert.Equal(24, json["trainingsplan"]!["sessions"]!.AsArray().Count);
        var history = json["wochen_historie"]!.AsArray();
        Assert.Equal(12, history.Count);
        Assert.Equal("""{"ab":"2026-01-05","stunden":1.5,"einheiten":1,"laengste_min":90}""", history[^1]!.ToJsonString());
        Assert.Equal(0, (int)history[0]!["einheiten"]!);
    }
}
