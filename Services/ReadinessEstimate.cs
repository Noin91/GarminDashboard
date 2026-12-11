namespace GarminDashboard.Services;

/// <summary>
/// Eigene Einschätzung der Bereitschaft von 0 bis 100, kein Garmin-Wert.
/// Gewichtet HFV (40 %), Schlafdauer (25 %), Body Battery (20 %) und Sleep Score (15 %).
/// </summary>
public static class ReadinessEstimate
{
    /// <returns>null ohne HFV oder wenn außer der HFV nichts vorliegt.</returns>
    public static int? Calculate(Night? night, double? hrvAverage)
    {
        // Untergrenze des Normalbereichs: von Garmin, sonst 10 % unter dem 7-Tage-Schnitt.
        if (night?.Hrv is not { } hrv || (night.HrvNormalFrom ?? hrvAverage * 0.9) is not { } normalFrom || normalFrom <= 0)
        {
            return null;
        }

        // An der Untergrenze 60 Punkte, 15 % darüber 100, 15 % darunter 20.
        List<(double Score, double Weight)> parts = [(60 + (hrv / normalFrom - 1) / 0.15 * 40, 0.40)];
        if (night.Duration is { } sleep)
        {
            // 4 Stunden ergeben 0 Punkte, 8 Stunden 100.
            parts.Add(((sleep.TotalHours - 4) / 4 * 100, 0.25));
        }
        if (night.BodyBatteryMorning is { } battery)
        {
            parts.Add((battery, 0.20));
        }
        if (night.SleepScore is { } score)
        {
            parts.Add((score, 0.15));
        }

        return parts.Count < 2
            ? null
            : (int)Math.Round(parts.Sum(p => Math.Clamp(p.Score, 0, 100) * p.Weight) / parts.Sum(p => p.Weight));
    }
}
