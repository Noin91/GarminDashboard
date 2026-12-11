using GarminDashboard.Services;
using Xunit;

namespace GarminDashboard.Tests;

public class WorkoutStepTests
{
    [Fact]
    public void Dauer_rechnet_Wiederholungen_ein()
    {
        static WorkoutStep Step(StepType type, int minutes) => new(type, TimeSpan.FromMinutes(minutes));
        WorkoutStep[] steps =
        [
            Step(StepType.WarmUp, 15),
            WorkoutStep.Repeat(2, Step(StepType.Interval, 15), Step(StepType.Recovery, 5)),
            Step(StepType.CoolDown, 10)
        ];

        // 15 + 2 × (15 + 5) + 10 Minuten
        Assert.Equal(65, steps.Sum(s => s.TotalDuration.TotalMinutes));
    }
}
