using GarminDashboard.Services;
using Xunit;

namespace GarminDashboard.Tests;

public class MockTrainingPlanTests
{
    [Fact]
    public void Dauer_rechnet_Wiederholungen_ein()
    {
        var workouts = new MockTrainingPlan().GetWorkouts(new DateOnly(2026, 1, 1));

        // 15 + 2 × (15 + 5) + 10 Minuten
        Assert.Equal(65, workouts.Single(w => w.Name == "Sweet Spot 2 × 15").Duration.TotalMinutes);
    }
}
