using GarminDashboard.Services;
using Xunit;

namespace GarminDashboard.Tests;

public class ClaudeExportServiceTests
{
    private readonly ClaudeExportService _service = new();

    [Fact]
    public async Task Beispieldaten_sind_gekennzeichnet_und_vollstaendig()
    {
        var text = _service.Build(await new MockGarminClient().GetSnapshotAsync());

        Assert.Contains("erfundene Beispieldaten", text);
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
        var text = _service.Build(new GarminSnapshot(new DateTime(2026, 1, 1), false, null, [night], []));

        Assert.Contains("Trainingsbereitschaft: nicht verfügbar", text);
        Assert.Contains("HFV: nicht verfügbar, 7-Tage-Schnitt nicht verfügbar", text);
        Assert.DoesNotContain("Beispieldaten", text);
    }
}
