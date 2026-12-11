using System.Text.Json;
using System.Text.Json.Nodes;
using GarminDashboard.Persistence;
using GarminDashboard.Services;
using Xunit;

namespace GarminDashboard.Tests;

public sealed class DayProposalTests
{
    /// <summary>Ein Freitag.</summary>
    private static readonly DateOnly Friday = new(2026, 1, 23);
    private static readonly Profile Profile = new() { MaxHeartRate = 190 };
    private static readonly Season Season = new()
    {
        Rules =
        [
            new SeasonRule { Key = "rest_day", Weekday = DayOfWeek.Friday },
            new SeasonRule { Key = "readiness_floor", Threshold = 40 }
        ]
    };

    /// <summary>Mehrere Pausen, die an jedem Tag erlaubt sind.</summary>
    public static JsonObject Json(int count) => new()
    {
        ["options"] = new JsonArray([.. Enumerable.Range(1, count).Select(i => (JsonNode)Option("Pause", "pause", null, $"Pause {i}"))])
    };

    private static JsonObject Option(string sport, string intensity, (string Unit, int Min, int Max)? target, string title = "Option", bool asPlanned = false) => new()
    {
        ["title"] = title, ["reason"] = "Grund", ["as_planned"] = asPlanned, ["sport"] = sport, ["intensity"] = intensity, ["week_impact"] = "Keine",
        ["steps"] = target is not { } t ? [] : new JsonArray(new JsonObject
        {
            ["type"] = "Wiederholen", ["count"] = 2, ["steps"] = new JsonArray(new JsonObject
            {
                ["type"] = "Intervall", ["duration_seconds"] = 1200,
                ["target"] = new JsonObject { ["unit"] = t.Unit, ["min"] = t.Min, ["max"] = t.Max }
            })
        })
    };

    private static (IReadOnlyList<DayOption>? Options, string? Error) Parse(JsonObject option, DateOnly? date = null, int? readiness = 70,
        Season? season = null, params PlanSession[] planned)
    {
        var json = Json(1);
        json["options"]!.AsArray().Add(option);
        return DayProposal.Parse(JsonSerializer.SerializeToElement(json),
            new DayProposal.Rules(date ?? Friday.AddDays(-1), season ?? Season, Profile, readiness, planned));
    }

    private static JsonObject Ride(string intensity, int max, bool asPlanned = false) => Option("Rad", intensity, ("bpm", 110, max), asPlanned: asPlanned);

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void Es_gibt_zwei_bis_drei_Optionen(int count, bool valid)
    {
        var (options, error) = DayProposal.Parse(JsonSerializer.SerializeToElement(Json(count)), new(Friday, Season, Profile, null, []));
        Assert.Equal(valid, options is not null);
        Assert.Equal(valid, error is null);
    }

    [Fact]
    public void Option_enthaelt_das_vollstaendige_Workout()
    {
        var option = Parse(Ride("intensiv", 165)).Options![1];
        Assert.Equal((Sport.Cycling, DayIntensity.Hard, TimeSpan.FromMinutes(40)), (option.Sport!.Value, option.Intensity, option.Duration));
        Assert.Equal("Rad · 40 min · Intensiv", option.Details);
        Assert.Equal(165, option.Steps[0].Steps[0].Target!.Max);
    }

    [Fact]
    public void Am_Ruhetag_ist_nur_Pause_erlaubt() =>
        Assert.Contains("Ruhetag", Parse(Ride("locker", 130), Friday).Error);

    [Fact]
    public void Bei_niedriger_Bereitschaft_nur_locker()
    {
        Assert.NotNull(Parse(Ride("intensiv", 165), readiness: 39).Error);
        Assert.Null(Parse(Ride("locker", 142), readiness: 39).Error);
        // Als locker bezeichnet, aber mit hohem Puls.
        Assert.NotNull(Parse(Ride("locker", 165), readiness: 39).Error);
        Assert.Null(Parse(Ride("intensiv", 165), readiness: 40).Error);
        // Ohne eigene Regel gilt 30, ohne Wert entscheidet Claude.
        Assert.Null(Parse(Ride("intensiv", 165), readiness: 30, season: new Season()).Error);
        Assert.NotNull(Parse(Ride("intensiv", 165), readiness: 29, season: new Season()).Error);
        Assert.Null(Parse(Ride("intensiv", 165), readiness: null).Error);
    }

    [Fact]
    public void Wie_geplant_nur_wenn_es_so_geplant_ist()
    {
        Assert.NotNull(Parse(Ride("locker", 130, asPlanned: true)).Error);
        Assert.Null(Parse(Ride("locker", 130, asPlanned: true), planned: new PlanSession { Sport = Sport.Cycling }).Error);
    }

    [Fact]
    public void Unpassende_Angaben_werden_abgelehnt()
    {
        Assert.NotNull(Parse(Option("Rad", "locker", ("watt", 100, 120))).Error);
        Assert.NotNull(Parse(Option("Rad", "locker", null)).Error);
        Assert.NotNull(Parse(Option("Pause", "locker", null)).Error);
        Assert.NotNull(Parse(Option("Rad", "pause", ("bpm", 100, 120))).Error);
        Assert.NotNull(Parse(Option("Quidditch", "locker", ("bpm", 100, 120))).Error);
    }
}

public sealed class TrainingDayTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 1, 20);
    private static readonly DayOption Option = new("Locker", "Grund", "Keine", false, Sport.Cycling, DayIntensity.Easy,
        [WorkoutStep.Repeat(2, new WorkoutStep(StepType.Interval, TimeSpan.FromMinutes(10)) { Target = new(TargetKind.HeartRate, 110, 130) })]);

    private readonly TestDatabase _database = new();
    private readonly DayStore _store;

    public TrainingDayTests() => _store = new DayStore(_database);

    public void Dispose() => _database.Dispose();

    private static TrainingPlan Plan(int id) => new()
    {
        Id = id, StartDate = new(2026, 1, 19),
        Weeks = [new PlanWeek { Number = 1, Start = new(2026, 1, 19), Sessions =
        [
            new PlanSession { Id = 7, Date = Day, Sport = Sport.Cycling, Name = "Sweet Spot", Minutes = 60, KeySession = true },
            new PlanSession { Id = 8, Date = Day, Sport = Sport.Badminton, Name = "Badminton", Minutes = 90 },
            new PlanSession { Id = 9, Date = Day.AddDays(2), Sport = Sport.Running, Name = "Lauf", Minutes = 30 }
        ] }]
    };

    [Fact]
    public async Task Selbstcheck_und_Optionen_ueberschreiben_sich_nicht()
    {
        var day = await _store.LoadAsync(Day);
        (day.Sleep, day.Notes) = (4, " Beine schwer ");
        await Task.WhenAll(_store.SaveCheckAsync(day), _store.SaveOptionsAsync(Day, [Option]));

        var loaded = await _store.LoadAsync(Day);
        Assert.Equal((4, "Beine schwer"), (loaded.Sleep, loaded.Notes));
        Assert.Equivalent(Option, Assert.Single(loaded.Options));
        Assert.False((await _store.LoadAsync(Day.AddDays(1))).HasCheck);
    }

    [Fact]
    public async Task Auswahl_merkt_sich_den_Plan_und_laesst_sich_aufheben()
    {
        var plan = Plan(1);
        await _store.SelectAsync(DayOverride.Create(Day, Option with { Title = "Alt" }, plan));
        await _store.SelectAsync(DayOverride.Create(Day, Option, plan));

        var selected = await _store.LoadOverrideAsync(Day, plan);
        Assert.Equal((1, 7, "Sweet Spot + Badminton"), (selected!.TrainingPlanId, selected.PlanSessionId, selected.Planned));
        Assert.Equivalent(Option, selected.Option);
        // Für einen neuen Plan derselben Woche gilt sie nicht mehr.
        Assert.Null(await _store.LoadOverrideAsync(Day, Plan(2)));
        Assert.NotNull(await _store.LoadOverrideAsync(Day, null));

        await _store.UnselectAsync(Day);
        Assert.Null(await _store.LoadOverrideAsync(Day, plan));
    }

    [Fact]
    public void Datenpaket_des_Tages_ist_vollstaendig()
    {
        var day = new TrainingDay { Date = Day, Legs = 2, Notes = "Beine schwer", Options = [Option] };
        var later = new DayOverride { Date = Day.AddDays(2), TrainingPlanId = 1, Planned = "Lauf", Option = Option };
        var season = new Season { Rules = [new SeasonRule { Text = "Freitag Ruhetag", Weekday = DayOfWeek.Friday }] };
        var json = JsonNode.Parse(TrainingContextBuilder.BuildDay(new Profile { MaxHeartRate = 190 }, season, SampleData.Create(),
            Day.ToDateTime(new(7, 0)), Plan(1), day, [later]))!;

        Assert.Equal("Dienstag, 2026-01-20", (string?)json["tag"]);
        Assert.Equal((56, 53), ((int)json["tageswerte"]!["nacht"]!["hfv_nacht"]!, (int)json["tageswerte"]!["nacht"]!["hfv_7_tage"]!));
        Assert.Equal("""{"beine":2,"freitext":"Beine schwer"}""", json["selbstcheck_1_schlecht_5_sehr_gut"]!.ToJsonString());
        Assert.Equal(2, json["einheiten_letzte_3_tage"]!.AsArray().Count);
        Assert.Equal(2, json["geplant"]!.AsArray().Count);
        Assert.Equal("""[{"anzahl":2,"schritte":[{"dauer_s":600,"typ":"Intervall","ziel":"110–130 bpm"}],"typ":"Wiederholen"}]""",
            Sorted(json["vorgeschlagene_optionen"]![0]!["schritte"]!));
        Assert.Equal("Lauf", (string?)Assert.Single(json["restliche_woche"]!.AsArray())!["name"]);
        Assert.Equal("Lauf", (string?)json["restliche_woche_gewaehlt"]![0]!["statt"]);
        Assert.Equal("Freitag", (string?)json["season"]!["rules"]![0]!["wochentag"]);
    }

    private static string Sorted(JsonNode node)
    {
        JsonNode Sort(JsonNode n) => n switch
        {
            JsonObject o => new JsonObject(o.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => KeyValuePair.Create(p.Key, (JsonNode?)Sort(p.Value!)))),
            JsonArray a => new JsonArray([.. a.Select(i => Sort(i!))]),
            _ => n.DeepClone()
        };
        return Sort(node).ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    }
}
