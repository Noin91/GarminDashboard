using GarminDashboard.Services;
using Xunit;

namespace GarminDashboard.Tests;

public class ReadinessEstimateTests
{
    private static readonly Night Good = new(new DateOnly(2026, 1, 1))
    {
        Hrv = 60, Duration = TimeSpan.FromHours(8), BodyBatteryMorning = 90, SleepScore = 90
    };

    [Fact]
    public void Gute_Nacht_ergibt_hohen_und_schlechte_niedrigen_Wert()
    {
        var bad = Good with { Hrv = 38, Duration = TimeSpan.FromHours(4.5), BodyBatteryMorning = 25, SleepScore = 35 };

        Assert.InRange(ReadinessEstimate.Calculate(Good, 50)!.Value, 80, 100);
        Assert.InRange(ReadinessEstimate.Calculate(bad, 50)!.Value, 0, 29);
    }

    [Fact]
    public void Normalbereich_von_Garmin_hat_Vorrang_vor_dem_Schnitt() =>
        Assert.True(ReadinessEstimate.Calculate(Good with { HrvNormalFrom = 70 }, 50) < ReadinessEstimate.Calculate(Good, 50));

    [Fact]
    public void Ohne_HFV_oder_weitere_Werte_keine_Einschaetzung()
    {
        Assert.Null(ReadinessEstimate.Calculate(null, 50));
        Assert.Null(ReadinessEstimate.Calculate(Good with { Hrv = null }, 50));
        Assert.Null(ReadinessEstimate.Calculate(Good, null));
        Assert.Null(ReadinessEstimate.Calculate(new Night(Good.Date) { Hrv = 60 }, 50));
    }
}
