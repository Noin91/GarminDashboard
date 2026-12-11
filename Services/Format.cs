namespace GarminDashboard.Services;

/// <summary>Einheitliche Darstellung von Werten in Oberfläche und Export.</summary>
public static class Format
{
    public static string Duration(TimeSpan value) => value.TotalHours >= 1
        ? $"{(int)value.TotalHours} h {value.Minutes:00} min"
        : $"{value.Minutes} min";

    public static string StatusName(WorkoutStatus status) => status switch
    {
        WorkoutStatus.Proposed => "Vorschlag",
        WorkoutStatus.Accepted => "Übernommen",
        WorkoutStatus.CreatedInGarmin => "In Garmin angelegt",
        WorkoutStatus.Completed => "Absolviert",
        _ => "Verworfen"
    };

    public static string SportName(Sport sport) => sport switch
    {
        Sport.Cycling => "Rad",
        Sport.Swimming => "Schwimmen",
        Sport.Running => "Laufen",
        Sport.Hiking => "Wandern",
        Sport.Strength => "Kraft",
        Sport.Badminton => "Badminton",
        _ => "Sonstiges"
    };

    public static string SportIcon(Sport sport) => sport switch
    {
        Sport.Cycling => "bike",
        Sport.Swimming => "swimming",
        Sport.Running => "run",
        Sport.Hiking => "trekking",
        Sport.Strength => "barbell",
        Sport.Badminton => "ball-tennis",
        _ => "heartbeat"
    };
}
