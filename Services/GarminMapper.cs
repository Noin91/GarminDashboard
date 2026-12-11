using System.Globalization;
using System.Text.Json;

namespace GarminDashboard.Services;

/// <summary>Übersetzt die Antworten der Garmin API in unsere Daten.</summary>
public static class GarminMapper
{
    private static readonly TimeSpan MaxReadingDistance = TimeSpan.FromHours(1);

    public static IReadOnlyList<Night> ToNights(
        IEnumerable<SleepDto> sleep,
        IEnumerable<HrvDto> hrv,
        IEnumerable<BodyBatteryDto> bodyBattery,
        IEnumerable<StressDto> stress,
        IEnumerable<SummaryDto> summaries)
    {
        var sleepByDay = ByDay(sleep, s => s.CalendarDate);
        var hrvByDay = ByDay(hrv, h => h.CalendarDate);
        var stressByDay = ByDay(stress, s => s.CalendarDate);
        var summaryByDay = ByDay(summaries, s => s.CalendarDate);
        var readings = bodyBattery.SelectMany(ToReadings).ToList();

        // Tage ohne Schlaf und HFV sind keine Nacht, etwa heute vor dem Uhren-Sync.
        return sleepByDay.Where(s => s.Value.SleepTimeSeconds > 0).Select(s => s.Key)
            .Union(hrvByDay.Where(h => h.Value.LastNightAvg > 0).Select(h => h.Key))
            .Order()
            .Select(day => ToNight(day, sleepByDay.GetValueOrDefault(day), hrvByDay.GetValueOrDefault(day),
                stressByDay.GetValueOrDefault(day), summaryByDay.GetValueOrDefault(day), readings))
            .ToList();
    }

    public static TrainingActivity? ToActivity(ActivityDto dto)
    {
        if (!DateTime.TryParse(dto.StartTimeLocal, CultureInfo.InvariantCulture, out var start))
        {
            return null;
        }

        var sport = ToSport(dto.ActivityType?.TypeKey);
        var name = string.IsNullOrWhiteSpace(dto.ActivityName) ? Format.SportName(sport) : dto.ActivityName;
        var duration = TimeSpan.FromSeconds(Math.Round(dto.Duration ?? 0));
        return new TrainingActivity(dto.ActivityId.ToString(CultureInfo.InvariantCulture), start, sport, name, duration)
        {
            AveragePower = Measured(dto.AvgPower),
            NormalizedPower = Measured(dto.NormPower),
            AverageHeartRate = Measured(dto.AverageHR),
            MaxHeartRate = Measured(dto.MaxHR),
            Cadence = Measured(dto.AverageBikingCadenceInRevPerMinute),
            // Garmin meldet bei Sportarten ohne Strecke teils 0.
            Distance = dto.Distance > 0 ? Measured(dto.Distance) : null,
            IntensityFactor = dto.IntensityFactor > 0 ? dto.IntensityFactor : null,
            TrainingStressScore = dto.TrainingStressScore > 0 ? dto.TrainingStressScore : null,
            Calories = Measured(dto.Calories)
        };
    }

    public static Sport ToSport(string? typeKey) => typeKey switch
    {
        null => Sport.Other,
        _ when typeKey.Contains("cycling") || typeKey.Contains("biking") || typeKey == "virtual_ride" => Sport.Cycling,
        _ when typeKey.Contains("running") => Sport.Running,
        _ when typeKey.Contains("swimming") => Sport.Swimming,
        _ when typeKey.Contains("strength") => Sport.Strength,
        "hiking" => Sport.Hiking,
        "badminton" => Sport.Badminton,
        _ => Sport.Other
    };

    private static Night ToNight(
        DateOnly day, SleepDto? sleep, HrvDto? hrv, StressDto? stress, SummaryDto? summary,
        List<(DateTime Time, int Level)> readings)
    {
        return new Night(day)
        {
            FellAsleep = Time(sleep?.SleepStartTimestampLocal),
            WokeUp = Time(sleep?.SleepEndTimestampLocal),
            Duration = Span(sleep?.SleepTimeSeconds),
            Deep = Span(sleep?.DeepSleepSeconds),
            Light = Span(sleep?.LightSleepSeconds),
            Rem = Span(sleep?.RemSleepSeconds),
            Awake = Span(sleep?.AwakeSleepSeconds),
            SleepScore = Measured(sleep?.SleepScores?.GetValueOrDefault("overall")?.Value),
            Stress = Measured(sleep?.AvgSleepStress),
            DayStress = Measured(stress?.Values?.GetValueOrDefault("overallStressLevel")),
            Hrv = Measured(hrv?.LastNightAvg),
            HrvNormalFrom = Measured(hrv?.Baseline?.BalancedLow),
            HrvNormalTo = Measured(hrv?.Baseline?.BalancedUpper),
            HrvStatus = hrv?.Status switch
            {
                "BALANCED" => "Ausgeglichen",
                "UNBALANCED" => "Unausgeglichen",
                "LOW" => "Niedrig",
                "POOR" => "Schlecht",
                _ => null
            },
            BodyBatteryMorning = LevelAt(readings, Time(sleep?.SleepEndTimestampGMT)),
            BodyBatteryCurrent = Measured(summary?.BodyBattery?.LatestValue),
            BodyBatteryCharged = Measured(summary?.BodyBattery?.ChargedValue),
            BodyBatteryDrained = Measured(summary?.BodyBattery?.DrainedValue),
            ActiveCalories = Measured(summary?.Calories?.BurnedActive),
            RestingCalories = Measured(summary?.Calories?.BurnedResting)
        };
    }

    private static Dictionary<DateOnly, T> ByDay<T>(IEnumerable<T> items, Func<T, DateOnly?> day) => items
        .Where(i => day(i) is not null)
        .GroupBy(i => day(i)!.Value)
        .ToDictionary(g => g.Key, g => g.Last());

    private static IEnumerable<(DateTime Time, int Level)> ToReadings(BodyBatteryDto report)
    {
        // Welche Spalte was enthält, beschreibt Garmin in der Antwort selbst.
        int? Column(string key) => report.BodyBatteryValueDescriptorDTOList?
            .FirstOrDefault(d => string.Equals(d.BodyBatteryValueDescriptorKey, key, StringComparison.OrdinalIgnoreCase))?
            .BodyBatteryValueDescriptorIndex;

        if (Column("timestamp") is not { } timeColumn || Column("bodyBatteryLevel") is not { } levelColumn)
        {
            yield break;
        }
        foreach (var row in report.BodyBatteryValuesArray ?? [])
        {
            if (row is not null && row.Count > Math.Max(timeColumn, levelColumn)
                && Time(row[timeColumn]) is { } time
                && row[levelColumn].ValueKind == JsonValueKind.Number)
            {
                yield return (time, (int)Math.Round(row[levelColumn].GetDouble()));
            }
        }
    }

    /// <summary>Nächstgelegener Messwert, höchstens eine Stunde entfernt.</summary>
    private static int? LevelAt(List<(DateTime Time, int Level)> readings, DateTime? time)
    {
        if (time is not { } t || readings.Count == 0)
        {
            return null;
        }
        var nearest = readings.MinBy(r => (r.Time - t).Duration());
        return (nearest.Time - t).Duration() <= MaxReadingDistance ? nearest.Level : null;
    }

    /// <summary>Zeitstempel als Millisekunden seit 1970 oder ISO-Text, Uhrzeit unverändert.</summary>
    private static DateTime? Time(JsonElement? element)
    {
        if (element is not { } e)
        {
            return null;
        }
        if (e.ValueKind == JsonValueKind.Number)
        {
            return DateTime.SpecifyKind(DateTime.UnixEpoch, DateTimeKind.Unspecified).AddMilliseconds(e.GetDouble());
        }
        return e.ValueKind == JsonValueKind.String
            && DateTimeOffset.TryParse(e.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var time)
                ? time.DateTime
                : null;
    }

    private static TimeSpan? Span(double? seconds) =>
        seconds is >= 0 ? TimeSpan.FromSeconds(Math.Round(seconds.Value)) : null;

    // Garmin meldet "nicht gemessen" teils als negative Zahl.
    private static int? Measured(double? value) => value is >= 0 ? (int)Math.Round(value.Value) : null;
}
