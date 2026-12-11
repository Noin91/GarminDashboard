using System.Globalization;
using System.Text;

namespace GarminDashboard.Services;

/// <summary>Baut die Markdown-Zusammenfassung für den Claude-Chat.</summary>
public class ClaudeExportService
{
    private const string Missing = "nicht verfügbar";
    private const int ActivityCount = 3;
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    public string Build(GarminSnapshot data)
    {
        var text = new StringBuilder();
        void Line(string line = "") => text.Append(line).Append('\n');

        Line($"# Garmin-Daten vom {data.FetchedAt.ToString("dd.MM.yyyy, HH:mm", German)} Uhr");

        var night = data.LastNight;
        Line();
        Line(night is null ? "## Letzte Nacht" : $"## Letzte Nacht ({Day(night.Date)})");
        Line($"- Schlaf: {Time(night?.FellAsleep)} bis {Time(night?.WokeUp)}, Dauer {Span(night?.Duration)}");
        Line($"- Phasen: Tief {Span(night?.Deep)}, Leicht {Span(night?.Light)}, REM {Span(night?.Rem)}, Wach {Span(night?.Awake)}");
        Line($"- Unruhige Momente: {Number(night?.RestlessMoments)}");
        Line($"- Sleep Score: {Number(night?.SleepScore)}, Stress im Schlaf: {Number(night?.Stress)}");

        Line();
        Line("## Erholung");
        var average = data.HrvAverage is { } avg ? $"{avg.ToString("0", German)} ms" : Missing;
        Line($"- HFV: {Number(night?.Hrv, " ms")}, 7-Tage-Schnitt {average}, Status: {night?.HrvStatus ?? Missing}");
        Line($"- Body Battery morgens: {Number(night?.BodyBatteryMorning)}");
        Line($"- Body Battery bei Synchronisation: {Number(night?.BodyBatteryCurrent)}, "
            + $"an dem Tag geladen: {Number(night?.BodyBatteryCharged)}, entladen: {Number(night?.BodyBatteryDrained)}");
        Line($"- Kalorien an dem Tag bis zur Synchronisation: aktiv {Number(night?.ActiveCalories, " kcal")}, passiv {Number(night?.RestingCalories, " kcal")}");
        Line($"- Bereitschaft (eigene Einschätzung der App, kein Garmin-Wert): {Number(data.Readiness, " von 100")}");

        Line();
        Line("## 7-Tage-Trend");
        if (data.LastSevenNights.Count == 0)
        {
            Line(Missing);
        }
        else
        {
            Line("| Nacht auf | Schlaf | HFV | Tagesstress |");
            Line("|---|---|---|---|");
            foreach (var n in data.LastSevenNights)
            {
                Line($"| {Day(n.Date)} | {Span(n.Duration)} | {Number(n.Hrv, " ms")} | {Number(n.DayStress)} |");
            }
        }

        Line();
        Line("## Letzte Aktivitäten");
        var activities = data.Activities.OrderByDescending(a => a.Start).Take(ActivityCount).ToList();
        if (activities.Count == 0)
        {
            Line(Missing);
        }
        foreach (var a in activities)
        {
            Line($"### {Format.SportName(a.Sport)}: {a.Name} ({Day(DateOnly.FromDateTime(a.Start))})");
            Line($"- Dauer: {Span(a.Duration)}");
            // Leistung und Trittfrequenz gibt es nur beim Radfahren.
            if (a.Sport == Sport.Cycling || a.AveragePower is not null || a.NormalizedPower is not null)
            {
                Line($"- Leistung: Ø {Number(a.AveragePower, " W")}, NP {Number(a.NormalizedPower, " W")}");
            }
            Line($"- Puls: Ø {Number(a.AverageHeartRate)}, max. {Number(a.MaxHeartRate)}");
            if (a.Sport == Sport.Cycling || a.Cadence is not null)
            {
                Line($"- Trittfrequenz: {Number(a.Cadence, " U/min")}");
            }
            foreach (var i in a.Intervals)
            {
                Line($"- {i.Name}: {Span(i.Duration)}, Ø {Number(i.AveragePower, " W")}, Ø Puls {Number(i.AverageHeartRate)}");
            }
        }

        return text.ToString().TrimEnd();
    }

    private static string Day(DateOnly date) => date.ToString("ddd dd.MM.", German);
    private static string Time(DateTime? time) => time?.ToString("HH:mm", German) ?? Missing;
    private static string Span(TimeSpan? span) => span is { } s ? Format.Duration(s) : Missing;
    private static string Number(int? value, string unit = "") => value is { } v ? $"{v}{unit}" : Missing;
}
