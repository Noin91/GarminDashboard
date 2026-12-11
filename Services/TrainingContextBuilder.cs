using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace GarminDashboard.Services;

/// <summary>Baut das kompakte Datenpaket für Claude. Fehlende Werte fehlen auch im JSON.</summary>
public static class TrainingContextBuilder
{
    private const int Days = 14;
    private const int HistoryWeeks = 12;
    private const int PlanDaysBack = 7;
    private const int NextEvents = 3;
    private const int MainEventMonths = 18;
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    // Umlaute ausschreiben statt als ü: spart Tokens. Das JSON landet nie in HTML.
    private static readonly JsonSerializerOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string Build(Profile profile, Season? season, GarminSnapshot? data, DateTime now,
        TrainingPlan? plan = null)
    {
        var today = DateOnly.FromDateTime(now);
        var since = today.AddDays(1 - Days);
        var nights = (data?.Nights ?? []).Where(n => n.Date <= today).OrderBy(n => n.Date).ToList();
        // Aus alten Werten keine Bereitschaft für heute ableiten.
        var readiness = data?.LastNight?.Date == today ? data.Readiness : null;

        return Object(
            ("heute", today.ToString("dddd, yyyy-MM-dd", German)),
            ("daten_stand", data?.FetchedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)),
            ("bereitschaft_eigene_einschaetzung_0_bis_100", readiness),
            ("profil", Profile(profile)),
            ("season", season is null ? null : Season(season, today)),
            ("naechte", List(nights.Where(n => n.Date >= since).Select(n => Night(n, DayValues.AverageHrv(nights, n.Date))))),
            ("aktivitaeten", List((data?.Activities ?? [])
                .Where(a => DateOnly.FromDateTime(a.Start) >= since).OrderBy(a => a.Start).Select(a => Activity(a, profile)))),
            ("wochen_historie", List(History(data?.Activities ?? [], today))),
            ("trainingsplan", plan is null ? null : Plan(plan, today))
        )?.ToJsonString(Options) ?? "{}";
    }

    /// <summary>Datenpaket für einen einzelnen Trainingstag.</summary>
    /// <param name="overrides">Gewählte Optionen der Woche.</param>
    public static string BuildDay(Profile profile, Season? season, GarminSnapshot? data, DateTime now, TrainingPlan? plan,
        TrainingDay day, IReadOnlyList<DayOverride> overrides)
    {
        var values = DayValues.Of(data, day.Date);
        var sunday = TrainingPlan.MondayOf(day.Date).AddDays(6);
        var valid = overrides.Where(o => o.AppliesTo(plan)).ToList();

        return Object(
            ("heute", now.ToString("dddd, yyyy-MM-dd", German)),
            ("tag", day.Date.ToString("dddd, yyyy-MM-dd", German)),
            ("daten_stand", data?.FetchedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)),
            ("tageswerte", values.Night is { } night ? Object(
                ("nacht", Night(night, values.HrvAverage)),
                ("hfv_normal_bis", night.HrvNormalTo),
                ("hfv_status_garmin", night.HrvStatus),
                ("stress_im_schlaf", night.Stress),
                ("stress_tag_bisher", night.DayStress),
                ("body_battery_aktuell", night.BodyBatteryCurrent)) : null),
            ("selbstcheck_1_schlecht_5_sehr_gut", Object(
                ("schlafgefuehl", day.Sleep),
                ("beine", day.Legs),
                ("motivation", day.Motivation),
                ("freitext", Text(day.Notes)))),
            ("einheiten_letzte_3_tage", List(values.Recent.OrderBy(a => a.Start).Select(a => Activity(a, profile)))),
            ("geplant", List((plan?.SessionsOn(day.Date) ?? []).Select(s => Session(s, withSteps: true)))),
            ("vorgeschlagene_optionen", List(day.Options.Select(Option))),
            ("gewaehlt", valid.FirstOrDefault(o => o.Date == day.Date) is { } selected ? Option(selected.Option) : null),
            ("restliche_woche", List((plan?.Sessions ?? []).Where(s => s.Date > day.Date && s.Date <= sunday).Select(s => Session(s)))),
            ("restliche_woche_gewaehlt", List(valid.Where(o => o.Date > day.Date && o.Date <= sunday).Select(o => Object(
                ("datum", Day(o.Date)), ("statt", o.Planned), ("option", o.Option.Title))))),
            ("profil", Profile(profile)),
            ("season", season is null ? null : Object(
                ("naechste_events", Events(season, DateOnly.FromDateTime(now))),
                ("rules", Rules(season))))
        )!.ToJsonString(Options);
    }

    private static JsonObject? Option(DayOption option) => Object(
        ("titel", option.Title),
        ("wie_geplant", option.AsPlanned ? "ja" : null),
        ("inhalt", option.Details),
        ("schritte", Steps(option.Steps)));

    private static JsonArray? Steps(IReadOnlyList<WorkoutStep> steps) => List(steps.Select(step => Object(
        ("typ", StepProposal.TypeName(step.Type)),
        ("dauer_s", step.Type == StepType.Repeat ? null : (int)step.Duration.TotalSeconds),
        ("ziel", step.Target is { } target ? Format.Target(target) : null),
        ("notiz", step.Note),
        ("anzahl", step.Type == StepType.Repeat ? step.Count : null),
        ("schritte", Steps(step.Steps)))));

    private static JsonObject? Profile(Profile profile) => Object(
        ("hfmax", profile.MaxHeartRate),
        ("ftp_watt", profile.HasTestedFtp ? profile.Ftp : null),
        ("letzter_ftp_test", profile.HasTestedFtp ? Day(profile.FtpTestDate!.Value) : null),
        ("ziele_in", profile.HasTestedFtp ? "watt beim Radfahren, sonst bpm" : profile.MaxHeartRate is not null ? "bpm" : null),
        ("sportarten", List(profile.Sports.Select(s => (JsonNode)Format.SportName(s)))),
        ("feste_termine", PerWeekday(profile.Appointments, text => string.IsNullOrWhiteSpace(text) ? null : text.Trim())),
        ("verfuegbare_minuten", PerWeekday(profile.Minutes, minutes => minutes)),
        ("freitext", Text(profile.Notes)));

    private static JsonObject? Season(Season season, DateOnly today) => Object(
        ("aktuelle_phase", Phase(season.CurrentPhase(today))),
        ("naechste_phase", Phase(season.NextPhase(today))),
        ("naechste_events", Events(season, today)),
        ("a_events_18_monate", List(season.Upcoming(today)
            .Where(e => e.Priority == EventPriority.A && e.DateFrom <= today.AddMonths(MainEventMonths))
            .Select(e => Event(e, today)))),
        ("kennzahl_ziele", List(season.Targets.Select(t => Object(
            ("name", t.Label),
            ("aktuell", t.Current),
            ("ziel_min", t.GoalMin),
            ("ziel_max", t.GoalMax),
            ("bis", t.ByDate is { } by ? Day(by) : null))))),
        ("rules", Rules(season)));

    private static JsonArray? Events(Season season, DateOnly today) =>
        List(season.Upcoming(today).Take(NextEvents).Select(e => Event(e, today)));

    private static JsonArray? Rules(Season season) => List(season.Rules.Select(r => Object(
        ("text", r.Text),
        ("wochentag", r.Weekday is { } weekday ? German.DateTimeFormat.GetDayName(weekday) : null),
        ("anteil_locker", r.EasyShare),
        ("schwelle", r.Threshold))));

    private static JsonObject? Phase(SeasonPhase? phase) => phase is null ? null : Object(
        ("name", phase.Name),
        ("von", Day(phase.From)),
        ("bis", Day(phase.To)),
        ("fokus", Text(phase.Focus)));

    private static JsonObject? Event(SeasonEvent e, DateOnly today) => Object(
        ("name", e.Name),
        ("typ", Format.EventTypeName(e.Type)),
        ("prioritaet", e.Priority.ToString()),
        ("optional", e.Optional ? "ja" : "nein"),
        ("wochen_bis", e.WeeksUntil(today)),
        ("von", Day(e.DateFrom)),
        ("bis", Day(e.DateTo)),
        ("datum_genau_auf", Format.PrecisionName(e.DatePrecision)),
        ("distanz_km", e.DistanceKm),
        ("hoehenmeter", e.ElevationM),
        ("notiz", Text(e.Notes)));

    private static string? Text(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static JsonObject? Night(Night night, double? average) => Object(
            ("datum", Day(night.Date)),
            ("schlaf_min", Minutes(night.Duration)),
            ("tief_min", Minutes(night.Deep)),
            ("leicht_min", Minutes(night.Light)),
            ("rem_min", Minutes(night.Rem)),
            ("wach_min", Minutes(night.Awake)),
            ("sleep_score", night.SleepScore),
            ("hfv_nacht", night.Hrv),
            ("hfv_7_tage", average is { } hrv ? (int)Math.Round(hrv) : null),
            ("hfv_normal_ab", night.HrvNormalFrom),
            ("body_battery_morgens", night.BodyBatteryMorning),
            ("bereitschaft", ReadinessEstimate.Calculate(night, average)));

    private static JsonObject? Activity(TrainingActivity activity, Profile profile) => Object(
        ("datum", Day(DateOnly.FromDateTime(activity.Start))),
        ("typ", Format.SportName(activity.Sport)),
        ("dauer_min", Minutes(activity.Duration)),
        ("puls_schnitt", activity.AverageHeartRate),
        ("puls_max", activity.MaxHeartRate),
        ("watt_schnitt", activity.AveragePower),
        ("watt_np", activity.NormalizedPower),
        // Garmin rechnet den IF mit seiner eigenen FTP.
        ("if", profile.HasTestedFtp && activity.IntensityFactor is { } factor ? Math.Round(factor, 2) : null),
        ("tss", activity.TrainingStressScore is { } tss ? Math.Round(tss) : null),
        ("trittfrequenz", activity.Cadence));

    /// <summary>Umfang der letzten vollen Wochen, als Grundlage für die Steigerung.</summary>
    private static IEnumerable<JsonNode?> History(IReadOnlyList<TrainingActivity> activities, DateOnly today)
    {
        var monday = TrainingPlan.MondayOf(today);
        if (!activities.Any(a => DateOnly.FromDateTime(a.Start) >= monday.AddDays(-7 * HistoryWeeks)
            && DateOnly.FromDateTime(a.Start) < monday))
        {
            yield break;
        }
        for (var start = monday.AddDays(-7 * HistoryWeeks); start < monday; start = start.AddDays(7))
        {
            var actual = WeekActual.Of(activities, start);
            yield return Object(
                ("ab", Day(start)),
                ("stunden", Math.Round(actual.Hours, 1)),
                ("einheiten", actual.Count),
                ("laengste_min", actual.LongestMinutes),
                ("tss", actual.Tss),
                ("einheiten_mit_tss", actual.Tss is null ? null : actual.CountWithTss));
        }
    }

    private static JsonObject? Plan(TrainingPlan plan, DateOnly today) => Object(
        ("wochen", List(plan.Weeks.Select(w => Object(
            ("nr", w.Number),
            ("ab", Day(w.Start)),
            ("phase", Text(w.Phase)),
            ("erholung", w.Recovery ? "ja" : null),
            ("ziel_stunden", w.TargetHours),
            ("ziel_tss", w.TargetTss))))),
        ("sessions", List(plan.Sessions.Where(s => s.Date >= today.AddDays(-PlanDaysBack)).Select(s => Session(s)))));

    private static JsonObject? Session(PlanSession s, bool withSteps = false) => Object(
        ("id", s.Id),
        ("datum", s.Date.ToString("ddd yyyy-MM-dd", German)),
        ("sportart", Format.SportName(s.Sport)),
        ("name", s.Name),
        ("minuten", s.Minutes),
        ("zone", Text(s.Zone)),
        ("ziel", s.Target is { } target ? Format.Target(target) : null),
        ("schluessel", s.KeySession ? "ja" : null),
        ("optional", s.Optional ? "ja" : null),
        ("status", Format.SessionStatusName(s.Status)),
        ("schritte", withSteps ? Steps(s.Steps) : s.Steps.Count > 0 ? "ja" : null));

    private static JsonObject? PerWeekday<T>(IReadOnlyList<T> values, Func<T, JsonNode?> toNode) => Object(
        [.. values.Take(7).Select((value, i) => (Format.Weekdays[i], toNode(value)))]);

    private static JsonObject? Object(params (string Name, JsonNode? Value)[] fields)
    {
        var result = new JsonObject();
        foreach (var (name, value) in fields)
        {
            if (value is not null)
            {
                result[name] = value;
            }
        }
        return result.Count > 0 ? result : null;
    }

    private static JsonArray? List(IEnumerable<JsonNode?> items)
    {
        var array = new JsonArray([.. items.Where(i => i is not null)]);
        return array.Count > 0 ? array : null;
    }

    private static string Day(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static int? Minutes(TimeSpan? value) => value is { } v ? (int)Math.Round(v.TotalMinutes) : null;
}
