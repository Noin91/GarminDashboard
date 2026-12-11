using System.Text.Json.Nodes;
using GarminDashboard.Persistence;
using GarminDashboard.Services;
using Xunit;

namespace GarminDashboard.Tests;

public sealed class SeasonTests : IDisposable
{
    // Erfundener Saisonplan.
    private const string Valid = """
        {
          "version": 1,
          "motto": "Für Spaß",
          "targets": [
            { "metric": "x", "label": "Wert X", "current": 40, "goalMin": 50, "goalMax": 60, "byDate": "2026-12-31" },
            { "metric": "y", "label": "Test Y", "dueBy": "2026-03-31" }
          ],
          "rules": [
            { "key": "rest", "text": "Montag frei", "weekday": "Monday" },
            { "key": "split", "text": "Meist locker", "easyShare": 0.7 },
            { "key": "floor", "text": "Unter 25 Pause", "threshold": 25 }
          ],
          "phases": [
            { "name": "Aufbau", "from": "2026-02-01", "to": "2026-03-31", "focus": "Grundlage" },
            { "name": "Rennen", "from": "2026-04-01", "to": "2026-06-30", "focus": "Lang" }
          ],
          "events": [
            { "name": "Fern", "type": "ultra", "priority": "A", "dateFrom": "2027-09-01", "dateTo": "2027-09-30", "datePrecision": "season", "done": null, "optional": false },
            { "name": "Kann", "type": "brevet", "priority": "A", "dateFrom": "2026-02-01", "dateTo": "2026-02-28", "datePrecision": "month", "distanceKm": 200, "organizer": "Verein", "optional": true },
            { "name": "Klein", "type": "test", "priority": "B", "dateFrom": "2026-02-10", "dateTo": "2026-02-10", "datePrecision": "day", "optional": false },
            { "name": "Haupt", "type": "ultra", "priority": "A", "dateFrom": "2026-05-12", "dateTo": "2026-05-14", "datePrecision": "day", "distanceKm": 500, "elevationM": 4000, "notes": "Los", "optional": false },
            { "name": "Alt", "type": "admin", "priority": "A", "dateFrom": "2026-01-01", "dateTo": "2026-01-31", "datePrecision": "month", "done": "2026-01-05", "optional": false }
          ]
        }
        """;

    private static readonly DateTime Now = new(2026, 1, 20, 7, 0, 0);
    private static readonly DateOnly Today = DateOnly.FromDateTime(Now);
    private readonly TestDatabase _database = new();
    private readonly SeasonStore _store;

    public SeasonTests() => _store = new SeasonStore(_database);

    public void Dispose() => _database.Dispose();

    private static Season Create()
    {
        var (season, errors) = SeasonFile.Parse(Valid);
        Assert.Empty(errors);
        return season!;
    }

    [Fact]
    public async Task Import_Speichern_und_Export_verlieren_nichts()
    {
        await _store.ReplaceAsync(Create());
        var exported = SeasonFile.ToJson((await _store.LoadAsync())!);

        var (again, errors) = SeasonFile.Parse(exported);
        Assert.Empty(errors);
        Assert.Equal(exported, SeasonFile.ToJson(again!));
        Assert.Contains("Für Spaß", exported);
        Assert.Contains("\"organizer\": \"Verein\"", exported);
        Assert.Contains("\"byDate\": \"2026-03-31\"", exported);
        Assert.Contains("\"done\": \"2026-01-05\"", exported);
        Assert.Contains("\"weekday\": \"Monday\"", exported);
    }

    [Fact]
    public async Task Erneuter_Import_ersetzt_den_alten_Plan_vollstaendig()
    {
        await _store.ReplaceAsync(Create());
        await _store.ReplaceAsync(Create());

        await using var db = _database.CreateDbContext();
        Assert.Equal(5, db.Set<SeasonEvent>().Count());
        Assert.Equal(3, db.Set<SeasonRule>().Count());
    }

    [Fact]
    public async Task Eintraege_lassen_sich_anlegen_aendern_und_loeschen()
    {
        await _store.ReplaceAsync(Create());
        var season = (await _store.LoadAsync())!;

        await _store.SaveAsync(new SeasonPhase { SeasonId = season.Id, Name = "Pause", From = new(2026, 7, 1), To = new(2026, 7, 31) });
        var main = (SeasonEvent)season.Events.Single(e => e.Name == "Haupt").Copy();
        main.Done = Today;
        await _store.SaveAsync(main);
        await _store.DeleteAsync(season.Rules[0]);
        await _store.SaveMottoAsync(season.Id, "Neu");

        var loaded = (await _store.LoadAsync())!;
        Assert.Equal(["Aufbau", "Rennen", "Pause"], loaded.Phases.Select(p => p.Name));
        Assert.Equal(Today, loaded.Events.Single(e => e.Name == "Haupt").Done);
        Assert.Equal(2, loaded.Rules.Count);
        Assert.Equal("Neu", loaded.Motto);
    }

    [Theory]
    [InlineData("\"dateTo\": \"2026-05-14\"", "\"dateTo\": \"14.05.2026\"", "Event 4 („Haupt“): „dateTo“ ist kein gültiges Datum")]
    [InlineData("\"dateTo\": \"2026-05-14\"", "\"dateTo\": \"2026-05-01\"", "Event 4 („Haupt“): Das Ende liegt vor dem Anfang.")]
    [InlineData("\"distanceKm\": 500", "\"distanceKm\": \"500\"", "„distanceKm“ muss eine Zahl sein.")]
    [InlineData("\"type\": \"test\"", "\"type\": \"party\"", "Event 3 („Klein“): „type“ fehlt oder ist unbekannt.")]
    [InlineData("\"type\": \"test\"", "\"type\": \"1\"", "„type“ fehlt oder ist unbekannt.")]
    [InlineData("\"distanceKm\": 500", "\"distanz\": 500", "Das Feld „distanz“ ist unbekannt.")]
    [InlineData("\"easyShare\": 0.7", "\"easyShare\": 70", "zwischen 0 und 1")]
    [InlineData("\"goalMin\": 50", "\"goalMin\": 70", "Das Mindestziel liegt über dem Höchstziel.")]
    [InlineData("\"optional\": true", "\"optional\": \"ja\"", "„optional“ muss true oder false sein.")]
    [InlineData("\"name\": \"Aufbau\",", "", "Phase 1: Der Name fehlt.")]
    [InlineData("\"version\": 1", "\"version\": 2", "Unbekannte Version")]
    [InlineData("\"motto\": \"Für Spaß\",", "\"motto\": \"Für Spaß\"", "kein gültiges JSON (Zeile")]
    public void Fehler_nennen_die_Fundstelle(string old, string replacement, string expected)
    {
        var (season, errors) = SeasonFile.Parse(Valid.Replace(old, replacement));
        Assert.Null(season);
        Assert.Contains(errors, e => e.Contains(expected));
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("{\"version\":1,\"version\":1}")]
    public void Kaputte_Dateien_werden_abgelehnt(string json) => Assert.NotEmpty(SeasonFile.Parse(json).Errors);

    [Fact]
    public void Naechste_Ziele_ueberspringen_Optionales_und_Erledigtes()
    {
        var season = Create();
        Assert.Equal("Klein", season.NextGoal(Today)!.Name);
        Assert.Equal("Haupt", season.NextMainGoal(Today)!.Name);
        Assert.Null(season.CurrentPhase(Today));
        Assert.Equal("Aufbau", season.NextPhase(Today)!.Name);
        Assert.Equal("Aufbau", season.CurrentPhase(new DateOnly(2026, 3, 31))!.Name);
    }

    [Theory]
    [InlineData(2026, 5, 12, "heute")]
    [InlineData(2026, 5, 13, "läuft")]
    [InlineData(2026, 5, 11, "in 1 Tag")]
    [InlineData(2026, 5, 5, "in 1 Woche")]
    [InlineData(2026, 4, 20, "in 3 Wochen")]
    public void Countdown_zaehlt_volle_Wochen(int year, int month, int day, string expected) =>
        Assert.Equal(expected, Format.Countdown(Create().Events.Single(e => e.Name == "Haupt"), new DateOnly(year, month, day)));

    [Fact]
    public void Countdown_bei_ungenauem_Datum_ist_frueheste_Angabe() =>
        Assert.StartsWith("frühestens in", Format.Countdown(Create().Events[0], Today));

    [Theory]
    [InlineData(40, 45, 50, 60, 0.5)]
    [InlineData(40, 55, 50, 60, 1)]
    [InlineData(40, 30, 50, 60, 0)]
    [InlineData(80, 70, 50, 60, 0.5)] // Ziel liegt unter dem Ausgangswert
    public void Fortschritt_zaehlt_ab_dem_Ausgangswert(double start, double current, double min, double max, double expected) =>
        Assert.Equal(expected, new SeasonTarget { Start = start, Current = current, GoalMin = min, GoalMax = max }.Progress);

    [Fact]
    public void Datenpaket_enthaelt_den_Saisonblock()
    {
        var json = JsonNode.Parse(TrainingContextBuilder.Build(new Profile { Notes = "Frei" }, Create(), null, Now))!;
        var season = json["season"]!;

        Assert.Equal("Frei", (string?)json["profil"]!["freitext"]);
        Assert.Null(season["aktuelle_phase"]);
        Assert.Equal("Grundlage", (string?)season["naechste_phase"]!["fokus"]);
        Assert.Equal(["Kann", "Klein", "Haupt"], season["naechste_events"]!.AsArray().Select(e => (string?)e!["name"]));
        Assert.Equal("ja", (string?)season["naechste_events"]![0]!["optional"]);
        // "Fern" liegt mehr als 18 Monate entfernt, "Alt" ist erledigt.
        Assert.Equal(["Kann", "Haupt"], season["a_events_18_monate"]!.AsArray().Select(e => (string?)e!["name"]));
        Assert.Equal(16, (int?)season["a_events_18_monate"]![1]!["wochen_bis"]);
        Assert.Equal(40, (double?)season["kennzahl_ziele"]![0]!["aktuell"]);
        Assert.Equal("""{"text":"Montag frei","wochentag":"Montag"}""", season["rules"]![0]!.ToJsonString());
    }
}
