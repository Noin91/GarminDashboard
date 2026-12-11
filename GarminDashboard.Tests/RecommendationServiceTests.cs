using GarminDashboard.Services;
using Xunit;

namespace GarminDashboard.Tests;

public class RecommendationServiceTests
{
    private readonly RecommendationService _service = new();

    [Theory]
    [InlineData(100, Rating.Good)]
    [InlineData(51, Rating.Good)]
    [InlineData(50, Rating.Medium)]
    [InlineData(30, Rating.Medium)]
    [InlineData(29, Rating.Bad)]
    [InlineData(0, Rating.Bad)]
    public void Bereitschaft_bestimmt_die_Bewertung(int readiness, Rating expected) =>
        Assert.Equal(expected, _service.Get(readiness, 50, 50, TimeSpan.FromHours(8)).Rating);

    [Theory]
    [InlineData(45, Rating.Good)]
    [InlineData(44, Rating.Medium)]
    [InlineData(null, Rating.Medium)]
    public void Intensiv_nur_mit_HFV_ab_90_Prozent_des_Schnitts(int? hrv, Rating expected) =>
        Assert.Equal(expected, _service.Get(80, hrv, 50, TimeSpan.FromHours(8)).Rating);

    [Theory]
    [InlineData(50, 7.0, Rating.Good)]
    [InlineData(50, 6.9, Rating.Medium)]
    [InlineData(40, 8.0, Rating.Medium)]
    [InlineData(40, 5.9, Rating.Bad)]
    [InlineData(null, 8.0, Rating.Medium)]
    [InlineData(50, null, Rating.Medium)]
    public void Ohne_Bereitschaft_zaehlen_HFV_und_Schlaf(int? hrv, double? hours, Rating expected)
    {
        TimeSpan? sleep = hours is { } h ? TimeSpan.FromHours(h) : null;
        var result = _service.Get(null, hrv, 50, sleep);

        Assert.Equal(expected, result.Rating);
        Assert.StartsWith("Eigene Einschätzung nur aus", result.Reason);
    }

    [Fact]
    public void Ohne_Daten_keine_Empfehlung() =>
        Assert.Equal(Rating.Unknown, _service.Get(null, null, null, null).Rating);
}
