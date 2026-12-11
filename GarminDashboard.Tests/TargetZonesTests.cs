using GarminDashboard.Services;
using Xunit;

namespace GarminDashboard.Tests;

public class TargetZonesTests
{
    private static readonly Profile Untested = new() { MaxHeartRate = 200, Ftp = 200 };
    private static readonly Profile Tested = new() { MaxHeartRate = 200, Ftp = 200, FtpTestDate = new DateOnly(2026, 1, 10) };
    private static readonly Profile Empty = new();

    private static PlanSession Ride(string zone, StepTarget? target = null, string description = "") => new()
    {
        Name = "Rolle", Sport = Sport.Cycling, Zone = zone, Description = description,
        TargetKind = target?.Kind, TargetMin = target?.Min, TargetMax = target?.Max
    };

    [Fact]
    public void Ohne_FTP_Test_wird_Watt_zu_Puls_und_danach_zurueck()
    {
        var session = Ride("GA1", new(TargetKind.Power, 112, 150));
        session.Steps = [WorkoutStep.Repeat(2, new WorkoutStep(StepType.Interval, TimeSpan.FromMinutes(10)) { Target = new(TargetKind.Power, 176, 188) })];

        Assert.True(TargetZones.Update(session, Untested));
        Assert.Equal(new StepTarget(TargetKind.HeartRate, 120, 150), session.Target);
        Assert.Equal(new StepTarget(TargetKind.HeartRate, 166, 176), session.Steps[0].Steps[0].Target);
        Assert.Null(TargetZones.Problem(session, Untested));
        Assert.False(TargetZones.Update(session, Untested));

        Assert.True(TargetZones.Update(session, Tested));
        Assert.Equal(new StepTarget(TargetKind.Power, 112, 150), session.Target);
        Assert.Equal(new StepTarget(TargetKind.Power, 176, 188), session.Steps[0].Steps[0].Target);
    }

    [Fact]
    public void Ohne_HFmax_gilt_die_Anstrengung()
    {
        var session = Ride("Sweet Spot", new(TargetKind.HeartRate, 166, 176));
        TargetZones.Update(session, Empty);
        Assert.Equal(new StepTarget(TargetKind.Rpe, 6, 7), session.Target);
        Assert.Equal("RPE 6–7", Format.Target(session.Target!));
    }

    [Fact]
    public void Fehlende_Ziele_und_Prozent_der_FTP_kommen_aus_der_Zone()
    {
        var session = Ride("GA1", description: "Locker bei 56 bis 75 % FTP.");
        TargetZones.Update(session, Untested);
        Assert.Equal(new StepTarget(TargetKind.HeartRate, 120, 150), session.Target);
        Assert.Equal("Locker bei 120–150 bpm.", session.Description);
    }

    [Fact]
    public void Test_Kraft_und_Badminton_bleiben_ohne_Ziel()
    {
        var test = Ride("GA1");
        test.Name = "FTP-Test";
        Assert.False(TargetZones.Update(test, Untested));
        Assert.False(TargetZones.Update(new PlanSession { Sport = Sport.Strength, Zone = "Kraft" }, Untested));
        Assert.False(TargetZones.Update(new PlanSession { Sport = Sport.Badminton, Zone = "Hart" }, Untested));
    }

    [Fact]
    public void Geaenderte_Ziele_muessen_neu_nach_Garmin()
    {
        var session = Ride("GA1", new(TargetKind.Power, 112, 150));
        session.Status = PlanSessionStatus.CreatedInGarmin;
        TargetZones.Update(session, Untested);
        Assert.Equal(PlanSessionStatus.Planned, session.Status);
    }

    [Fact]
    public void Unpassende_Ziele_werden_gemeldet()
    {
        var watt = Ride("GA1", new(TargetKind.Power, 112, 150));
        Assert.NotNull(TargetZones.Problem(watt, Untested));
        Assert.Null(TargetZones.Problem(watt, Tested));
        watt.Sport = Sport.Running;
        Assert.NotNull(TargetZones.Problem(watt, Tested));

        var pulse = Ride("GA1", new(TargetKind.HeartRate, 150, 210));
        Assert.NotNull(TargetZones.Problem(pulse, Untested));
        Assert.NotNull(TargetZones.Problem(Ride("GA1", new(TargetKind.HeartRate, 120, 150)), Empty));
    }
}
