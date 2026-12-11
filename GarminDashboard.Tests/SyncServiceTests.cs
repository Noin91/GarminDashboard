using GarminDashboard.Services;
using Xunit;

namespace GarminDashboard.Tests;

public class SyncServiceTests
{
    private static readonly DateOnly Today = new(2026, 6, 30);

    [Theory]
    [InlineData(null, 89)]  // erster Sync: 90 Tage einschließlich heute
    [InlineData(0, 6)]      // normal: 7 Tage
    [InlineData(20, 20)]    // nach einer Pause: Lücke schließen
    [InlineData(400, 89)]   // höchstens 90 Tage
    public void Zeitraum_richtet_sich_nach_dem_letzten_Sync(int? daysSinceLast, int expectedDaysBack)
    {
        DateTime? last = daysSinceLast is { } days ? Today.AddDays(-days).ToDateTime(new TimeOnly(7, 0)) : null;
        Assert.Equal(Today.AddDays(-expectedDaysBack), SyncService.GetStart(last, Today));
    }
}
