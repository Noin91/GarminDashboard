using GarminDashboard.Services;

namespace GarminDashboard.Tests;

/// <summary>Erfundene Werte, nur für Tests.</summary>
internal static class SampleData
{
    private static readonly (int SleepMinutes, int Hrv)[] History =
        [(431, 52), (398, 49), (455, 55), (372, 47), (440, 53), (467, 57), (452, 56)];

    public static GarminSnapshot Create()
    {
        var today = new DateOnly(2026, 1, 20);
        var nights = History
            .Select((h, i) => CreateNight(today.AddDays(i - History.Length + 1), h.SleepMinutes, h.Hrv))
            .ToList();

        var endurance = new TrainingActivity(
            $"test-endurance-{today.AddDays(-1):yyyy-MM-dd}",
            today.AddDays(-1).ToDateTime(new TimeOnly(16, 30)), Sport.Cycling, "Grundlage GA1",
            new TimeSpan(1, 48, 0))
        {
            AveragePower = 142,
            NormalizedPower = 151,
            AverageHeartRate = 126,
            MaxHeartRate = 139,
            Cadence = 86
        };
        var threshold = new TrainingActivity(
            $"test-threshold-{today.AddDays(-5):yyyy-MM-dd}",
            today.AddDays(-5).ToDateTime(new TimeOnly(17, 45)), Sport.Cycling, "Schwelle 3 × 10 min",
            new TimeSpan(1, 14, 0))
        {
            AveragePower = 198,
            NormalizedPower = 221,
            AverageHeartRate = 146,
            MaxHeartRate = 174,
            Cadence = 88,
            Intervals =
            [
                new("Intervall 1", TimeSpan.FromMinutes(10), 252, 160),
                new("Intervall 2", TimeSpan.FromMinutes(10), 254, 165),
                new("Intervall 3", TimeSpan.FromMinutes(10), 251, 168)
            ]
        };
        var strength = new TrainingActivity(
            $"test-strength-{today.AddDays(-3):yyyy-MM-dd}",
            today.AddDays(-3).ToDateTime(new TimeOnly(18, 10)), Sport.Strength, "Ganzkörper",
            TimeSpan.FromMinutes(52))
        {
            AverageHeartRate = 108,
            MaxHeartRate = 141
        };

        return new GarminSnapshot(today.ToDateTime(new TimeOnly(6, 24)), nights, [threshold, strength, endurance]);
    }

    private static Night CreateNight(DateOnly date, int sleepMinutes, int hrv)
    {
        const int awakeMinutes = 18;
        var wokeUp = date.ToDateTime(new TimeOnly(6, 12));
        var deep = sleepMinutes / 5;
        var rem = sleepMinutes / 4;
        return new Night(date)
        {
            FellAsleep = wokeUp.AddMinutes(-sleepMinutes - awakeMinutes),
            WokeUp = wokeUp,
            Duration = TimeSpan.FromMinutes(sleepMinutes),
            Deep = TimeSpan.FromMinutes(deep),
            Rem = TimeSpan.FromMinutes(rem),
            Light = TimeSpan.FromMinutes(sleepMinutes - deep - rem),
            Awake = TimeSpan.FromMinutes(awakeMinutes),
            RestlessMoments = 24,
            SleepScore = sleepMinutes / 6 + 8,
            Stress = 16,
            DayStress = 31,
            Hrv = hrv,
            HrvStatus = "Ausgeglichen",
            BodyBatteryMorning = 84,
            BodyBatteryCurrent = 78,
            BodyBatteryCharged = 61,
            BodyBatteryDrained = 6,
            ActiveCalories = 540,
            RestingCalories = 1105
        };
    }
}
