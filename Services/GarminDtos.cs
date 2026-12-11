using System.Text.Json;

namespace GarminDashboard.Services;

// Antworten der Garmin Personal API, nur mit den Feldern, die wir nutzen.
// Zahlen sind double, weil Garmin Ganzzahlen teils mit Nachkommastellen liefert.

public record SleepDto(
    DateOnly? CalendarDate,
    double? SleepTimeSeconds,
    double? DeepSleepSeconds,
    double? LightSleepSeconds,
    double? RemSleepSeconds,
    double? AwakeSleepSeconds,
    JsonElement SleepStartTimestampLocal,
    JsonElement SleepEndTimestampLocal,
    JsonElement SleepEndTimestampGMT,
    double? AvgSleepStress,
    Dictionary<string, SleepScoreDto?>? SleepScores);

public record SleepScoreDto(double? Value);

public record HrvRangeDto(List<HrvDto>? HrvSummaries);

public record HrvDto(DateOnly? CalendarDate, double? LastNightAvg, HrvBaselineDto? Baseline, string? Status);

public record HrvBaselineDto(double? BalancedLow, double? BalancedUpper);

public record BodyBatteryDto(
    List<List<JsonElement>?>? BodyBatteryValuesArray,
    List<BodyBatteryColumnDto>? BodyBatteryValueDescriptorDTOList);

public record BodyBatteryColumnDto(int BodyBatteryValueDescriptorIndex, string? BodyBatteryValueDescriptorKey);

public record SummaryRangeDto(List<SummaryDto>? Data);

public record SummaryDto(DateOnly? CalendarDate, BodyBatteryDayDto? BodyBattery, CaloriesDto? Calories);

public record CaloriesDto(double? BurnedActive, double? BurnedResting);

public record BodyBatteryDayDto(double? LatestValue, double? ChargedValue, double? DrainedValue);

public record StressDto(DateOnly? CalendarDate, Dictionary<string, double?>? Values);

public record ActivityDto(
    long ActivityId,
    string? ActivityName,
    string? StartTimeLocal,
    ActivityTypeDto? ActivityType,
    double? Duration,
    double? AverageHR,
    double? MaxHR,
    double? AvgPower,
    double? NormPower,
    double? AverageBikingCadenceInRevPerMinute,
    double? Calories,
    double? Distance,
    double? IntensityFactor,
    double? TrainingStressScore);

public record ActivityTypeDto(string? TypeKey);
