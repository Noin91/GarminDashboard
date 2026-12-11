using System.Net;
using GarminDashboard.Services;
using Xunit;

namespace GarminDashboard.Tests;

public class GarminClientTests
{
    private const string Key = "geheimer-testkey";
    private static readonly DateOnly Day = new(2026, 1, 20);

    // Erfundene Antworten im Aufbau der Swagger-Doku. Schlaf 22:30 bis 06:00 Ortszeit (UTC+1).
    private static readonly Dictionary<string, string> Answers = new()
    {
        ["sleep-service"] = """
            [{"calendarDate":"2026-01-20","sleepTimeSeconds":25200,"deepSleepSeconds":5400,"lightSleepSeconds":14400,
              "remSleepSeconds":5400,"awakeSleepSeconds":1800,"avgSleepStress":15.6,"unbekannt":{"x":1},
              "sleepStartTimestampLocal":1768861800000,"sleepEndTimestampLocal":1768888800000,
              "sleepStartTimestampGMT":1768858200000,"sleepEndTimestampGMT":1768885200000,
              "sleepScores":{"overall":{"value":81},"remPercentage":{"value":70}}}]
            """,
        ["hrv-service"] = """
            {"hrvSummaries":[{"calendarDate":"2026-01-20","lastNightAvg":52,"status":"BALANCED",
              "baseline":{"lowUpper":40,"balancedLow":44,"balancedUpper":60}}]}
            """,
        ["wellness-service"] = """
            [{"date":"2026-01-20","charged":70,
              "bodyBatteryValueDescriptorDTOList":[
                {"bodyBatteryValueDescriptorIndex":0,"bodyBatteryValueDescriptorKey":"timestamp"},
                {"bodyBatteryValueDescriptorIndex":2,"bodyBatteryValueDescriptorKey":"bodyBatteryLevel"}],
              "bodyBatteryValuesArray":[[1768858200000,"MEASURED",22],[1768885300000,"MEASURED",83],null]}]
            """,
        ["usersummary-service"] = """
            [{"calendarDate":"2026-01-20","values":{"overallStressLevel":28,"highStressDuration":600}},
             {"calendarDate":"2026-01-21","values":{"overallStressLevel":-1}}]
            """,
        ["dailysummaries"] = """
            {"data":[{"calendarDate":"2026-01-20","bodyBattery":{"latestValue":64,"chargedValue":62,"drainedValue":7},
              "calories":{"burnedActive":540,"burnedResting":1105}}]}
            """,
        ["activitylist-service"] = """
            [{"activityId":123456789012,"activityName":"Feierabendrunde","startTimeLocal":"2026-01-19 17:05:00",
              "activityType":{"typeKey":"road_biking"},"duration":3600.4,"averageHR":131.0,"maxHR":158.0,
              "avgPower":165.4,"normPower":180.2,"averageBikingCadenceInRevPerMinute":87.0,"calories":612.4,"distance":30250.4,"intensityFactor":0.71,"trainingStressScore":54.2},
             {"activityId":2,"activityName":null,"startTimeLocal":"2026-01-18 10:00:00",
              "activityType":{"typeKey":"strength_training"},"duration":1800,"distance":0}]
            """
    };

    [Fact]
    public async Task Werte_werden_vollstaendig_uebernommen()
    {
        var data = await Client(new FakeGarmin()).GetAsync(Day, Day);

        var night = Assert.Single(data.Nights);
        Assert.Equal(new Night(Day)
        {
            FellAsleep = new DateTime(2026, 1, 19, 22, 30, 0),
            WokeUp = new DateTime(2026, 1, 20, 6, 0, 0),
            Duration = TimeSpan.FromHours(7),
            Deep = TimeSpan.FromMinutes(90),
            Light = TimeSpan.FromHours(4),
            Rem = TimeSpan.FromMinutes(90),
            Awake = TimeSpan.FromMinutes(30),
            SleepScore = 81,
            Stress = 16,
            DayStress = 28,
            Hrv = 52,
            HrvNormalFrom = 44, HrvNormalTo = 60,
            HrvStatus = "Ausgeglichen",
            BodyBatteryMorning = 83,
            BodyBatteryCurrent = 64,
            BodyBatteryCharged = 62,
            BodyBatteryDrained = 7,
            ActiveCalories = 540,
            RestingCalories = 1105
        }, night);

        var ride = data.Activities[0];
        Assert.Equal(("123456789012", Sport.Cycling, "Feierabendrunde"), (ride.Id, ride.Sport, ride.Name));
        Assert.Equal((165, 180, 131, 158, 87),
            (ride.AveragePower, ride.NormalizedPower, ride.AverageHeartRate, ride.MaxHeartRate, ride.Cadence));
        Assert.Equal((0.71, 54.2), (ride.IntensityFactor, ride.TrainingStressScore));
        Assert.Equal((612, 30250), (ride.Calories, ride.Distance));
        Assert.Equal((Sport.Strength, "Kraft"), (data.Activities[1].Sport, data.Activities[1].Name));
    }

    [Fact]
    public async Task Token_wird_einmal_geholt_und_wiederverwendet()
    {
        var garmin = new FakeGarmin();
        var client = Client(garmin);
        await client.GetAsync(Day, Day);
        await client.GetAsync(Day, Day);

        Assert.Equal(1, garmin.TokenRequests);
        Assert.Equal($"ApiKey {Key}", garmin.TokenAuthorization);
        Assert.All(garmin.DataAuthorizations, a => Assert.Equal("Bearer token1", a));
    }

    [Theory]
    [InlineData("""{"access_token":"token1"}""")]
    [InlineData("""{"accessToken":"token1","expiresIn":86400}""")]
    [InlineData("\"token1\"")]
    [InlineData("token1\n")]
    public async Task Token_wird_in_jedem_ueblichen_Format_erkannt(string body)
    {
        var garmin = new FakeGarmin { TokenBody = _ => body };
        await Client(garmin).GetAsync(Day, Day);
        Assert.Equal("Bearer token1", garmin.DataAuthorizations[0]);
    }

    [Fact]
    public async Task Abgelaufenes_Token_wird_genau_einmal_erneuert()
    {
        var garmin = new FakeGarmin();
        var client = Client(garmin);
        await client.GetAsync(Day, Day);

        garmin.Status = authorization => authorization == "Bearer token1" ? HttpStatusCode.Unauthorized : HttpStatusCode.OK;
        await client.GetAsync(Day, Day);
        Assert.Equal(2, garmin.TokenRequests);

        garmin.Status = _ => HttpStatusCode.Unauthorized;
        var e = await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync(Day, Day));
        Assert.Equal(HttpStatusCode.Unauthorized, e.StatusCode);
        Assert.Equal(3, garmin.TokenRequests);
    }

    [Fact]
    public async Task Bei_429_wird_sofort_abgebrochen()
    {
        var garmin = new FakeGarmin { Status = _ => HttpStatusCode.TooManyRequests };
        var e = await Assert.ThrowsAsync<HttpRequestException>(() => Client(garmin).GetAsync(Day, Day));

        Assert.Equal(HttpStatusCode.TooManyRequests, e.StatusCode);
        Assert.Single(garmin.Paths);
    }

    [Fact]
    public async Task Langer_Zeitraum_wird_lueckenlos_in_Bloecke_geteilt()
    {
        var garmin = new FakeGarmin();
        await Client(garmin).GetAsync(Day.AddDays(-89), Day);

        var covered = new List<DateOnly>();
        foreach (var path in garmin.Paths.Where(p => p.Contains("/stress/daily/")))
        {
            var parts = path.Split('/');
            var (from, to) = (DateOnly.Parse(parts[^2]), DateOnly.Parse(parts[^1]));
            Assert.InRange(to.DayNumber - from.DayNumber + 1, 1, 28);
            covered.AddRange(Enumerable.Range(from.DayNumber, to.DayNumber - from.DayNumber + 1).Select(DateOnly.FromDayNumber));
        }
        Assert.Equal(Enumerable.Range(0, 90).Select(i => Day.AddDays(i - 89)), covered);
    }

    [Fact]
    public async Task Trainings_lassen_sich_weiter_zurueck_holen_als_der_Rest()
    {
        var garmin = new FakeGarmin();
        var data = await Client(garmin).GetAsync(Day, Day, new DateOnly(2010, 1, 1));

        Assert.Contains("startDate=2010-01-01&endDate=2026-01-20", Assert.Single(garmin.Paths, p => p.Contains("activitylist")));
        Assert.Contains("startDate=2026-01-20", Assert.Single(garmin.Paths, p => p.Contains("sleep-service")));
        Assert.Null(data.Activities[1].Distance);
    }

    [Fact]
    public async Task Fehlermeldungen_verraten_weder_Key_noch_Daten()
    {
        var broken = new FakeGarmin { Override = """[{"calendarDate":"2026-01-20","sleepTimeSeconds":"geheimerwert"}]""" };
        var e = await Assert.ThrowsAsync<GarminException>(() => Client(broken).GetAsync(Day, Day));
        Assert.DoesNotContain("geheimerwert", e.ToString());

        var badKey = await Assert.ThrowsAsync<GarminException>(
            () => Client(new FakeGarmin(), "geheim\nkey").GetAsync(Day, Day));
        Assert.DoesNotContain("geheim", badKey.ToString());
    }

    [Fact]
    public async Task Ohne_Key_keine_Anfrage()
    {
        var garmin = new FakeGarmin();
        await Assert.ThrowsAsync<GarminException>(() => Client(garmin, null).GetAsync(Day, Day));
        Assert.Equal(0, garmin.TokenRequests);
    }

    private static GarminClient Client(FakeGarmin garmin, string? key = Key) => new(
        new HttpClient(garmin) { BaseAddress = new Uri("https://garmin.test") }, () => key, TimeSpan.Zero);

    /// <summary>Ersetzt das Netzwerk, es geht keine Anfrage nach außen.</summary>
    private class FakeGarmin : HttpMessageHandler
    {
        public int TokenRequests { get; private set; }
        public string? TokenAuthorization { get; private set; }
        public List<string> DataAuthorizations { get; } = [];
        public List<string> Paths { get; } = [];
        public Func<int, string> TokenBody { get; init; } = n => $$"""{"access_token":"token{{n}}"}""";
        public Func<string, HttpStatusCode> Status { get; set; } = _ => HttpStatusCode.OK;
        public string? Override { get; init; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var authorization = request.Headers.Authorization!.ToString();
            var path = request.RequestUri!.PathAndQuery;
            if (request.Method == HttpMethod.Post)
            {
                TokenRequests++;
                TokenAuthorization = authorization;
                return Respond(HttpStatusCode.OK, TokenBody(TokenRequests));
            }

            Paths.Add(path);
            DataAuthorizations.Add(authorization);
            return Respond(Status(authorization), Override ?? Answers[path.Contains("/dailysummaries") ? "dailysummaries" : path.Split('/')[1]]);
        }

        private static Task<HttpResponseMessage> Respond(HttpStatusCode status, string body) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
    }
}
