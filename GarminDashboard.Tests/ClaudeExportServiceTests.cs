using GarminDashboard.Services;
using Xunit;

namespace GarminDashboard.Tests;

public class ClaudeExportServiceTests
{
    private readonly ClaudeExportService _service = new();

    [Fact]
    public void Vorhandene_Werte_sind_vollstaendig()
    {
        var text = _service.Build(SampleData.Create());

        Assert.Contains("HFV: 56 ms, 7-Tage-Schnitt 53 ms", text);
        Assert.Contains("Leistung: Ø 198 W, NP 221 W", text);
        Assert.Contains("Grundlage GA1", text);
        Assert.Contains("Intervall 3", text);
        Assert.DoesNotContain("nicht verfügbar", text);
    }

    [Fact]
    public void Fehlende_Werte_werden_gekennzeichnet()
    {
        var night = new Night(new DateOnly(2026, 1, 1));
        var text = _service.Build(new GarminSnapshot(new DateTime(2026, 1, 1), [night], []));

        Assert.Contains("kein Garmin-Wert): nicht verfügbar", text);
        Assert.Contains("HFV: nicht verfügbar, 7-Tage-Schnitt nicht verfügbar", text);
    }
}
