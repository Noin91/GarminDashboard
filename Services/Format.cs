namespace GarminDashboard.Services;

/// <summary>Einheitliche Darstellung von Werten in Oberfläche und Export.</summary>
public static class Format
{
    public static string Duration(TimeSpan value) => value.TotalHours >= 1
        ? $"{(int)value.TotalHours} h {value.Minutes:00} min"
        : $"{value.Minutes} min";

    public static string SportName(Sport sport) => sport switch
    {
        Sport.Cycling => "Rad",
        Sport.Strength => "Kraft",
        Sport.Badminton => "Badminton",
        _ => "Sonstiges"
    };

    public static string SportIcon(Sport sport) => sport switch
    {
        Sport.Cycling => "bike",
        Sport.Strength => "barbell",
        Sport.Badminton => "ball-tennis",
        _ => "heartbeat"
    };
}
