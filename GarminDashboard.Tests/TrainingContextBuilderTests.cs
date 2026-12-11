using System.Text.Json.Nodes;
using GarminDashboard.Services;
using Xunit;

namespace GarminDashboard.Tests;

public class TrainingContextBuilderTests
{
    private static readonly DateTime Now = new(2026, 1, 20, 7, 0, 0);

    [Fact]
    public void Vorhandene_Werte_landen_im_JSON()
    {
        var sample = SampleData.Create();
        var ride = new TrainingActivity("x", Now.AddDays(-1), Sport.Cycling, "Geheimer Ortsname", TimeSpan.FromMinutes(90))
        {
            AveragePower = 150, NormalizedPower = 165, AverageHeartRate = 130, MaxHeartRate = 155, Cadence = 85,
            IntensityFactor = 0.6789, TrainingStressScore = 71.6
        };
        var profile = new Profile { MaxHeartRate = 185, Ftp = 200, FtpTestDate = new DateOnly(2026, 1, 1), Sports = [Sport.Cycling], Notes = "Knie schonen" };
        profile.Appointments[1] = "Badminton 19 Uhr";
        profile.Minutes[0] = 60;
        var text = TrainingContextBuilder.Build(profile, null, sample with { Activities = [ride] }, Now);
        var json = JsonNode.Parse(text)!;

        Assert.Equal("Dienstag, 2026-01-20", (string?)json["heute"]);
        Assert.Equal(sample.Readiness, (int?)json["bereitschaft_eigene_einschaetzung_0_bis_100"]);
        Assert.Equal(7, json["naechte"]!.AsArray().Count);
        var night = json["naechte"]![6]!;
        Assert.Equal((452, 56, 53, 84), ((int)night["schlaf_min"]!, (int)night["hfv_nacht"]!, (int)night["hfv_7_tage"]!, (int)night["body_battery_morgens"]!));
        Assert.Equal("""{"datum":"2026-01-19","typ":"Rad","dauer_min":90,"puls_schnitt":130,"puls_max":155,"watt_schnitt":150,"watt_np":165,"if":0.68,"tss":72,"trittfrequenz":85}""",
            json["aktivitaeten"]![0]!.ToJsonString());
        Assert.Equal("Badminton 19 Uhr", (string?)json["profil"]!["feste_termine"]!["Dienstag"]);
        Assert.Equal(60, (int?)json["profil"]!["verfuegbare_minuten"]!["Montag"]);
        // Namen von Aktivitäten können Orte verraten und bleiben lokal.
        Assert.DoesNotContain("Ortsname", text);
    }

    [Fact]
    public void Fehlende_Werte_fehlen_auch_im_JSON()
    {
        var empty = TrainingContextBuilder.Build(new Profile(), null, null, Now);
        Assert.Equal("""{"heute":"Dienstag, 2026-01-20"}""", empty);

        var night = new Night(new DateOnly(2026, 1, 20)) { Hrv = 50 };
        var json = JsonNode.Parse(TrainingContextBuilder.Build(new Profile(), null, new GarminSnapshot(Now, [night], []), Now))!;
        Assert.Equal("""[{"datum":"2026-01-20","hfv_nacht":50}]""", json["naechte"]!.ToJsonString());
        Assert.Null(json["bereitschaft_eigene_einschaetzung_0_bis_100"]);
    }

    [Fact]
    public void Nur_die_letzten_14_Tage_und_keine_veraltete_Bereitschaft()
    {
        var today = DateOnly.FromDateTime(Now);
        var nights = Enumerable.Range(1, 20).Select(i => new Night(today.AddDays(-i)) { Hrv = 50, Duration = TimeSpan.FromHours(8) }).ToList();
        var old = new TrainingActivity("x", Now.AddDays(-14), Sport.Running, "", TimeSpan.FromHours(1));
        var json = JsonNode.Parse(TrainingContextBuilder.Build(new Profile(), null, new GarminSnapshot(Now, nights, [old]), Now))!;

        Assert.Equal(13, json["naechte"]!.AsArray().Count);
        Assert.Null(json["aktivitaeten"]);
        Assert.Null(json["bereitschaft_eigene_einschaetzung_0_bis_100"]);
    }

    [Fact]
    public void Ungetestete_FTP_bleibt_unerwaehnt()
    {
        var ride = new TrainingActivity("x", Now.AddDays(-1), Sport.Cycling, "", TimeSpan.FromHours(1)) { IntensityFactor = 0.7 };
        var text = TrainingContextBuilder.Build(new Profile { MaxHeartRate = 185, Ftp = 200 }, null, new GarminSnapshot(Now, [], [ride]), Now);
        Assert.DoesNotContain("ftp", text);
        Assert.DoesNotContain("\"if\"", text);
        Assert.Contains("\"ziele_in\":\"bpm\"", text);
    }
}
