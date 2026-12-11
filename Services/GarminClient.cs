using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GarminDashboard.Services;

/// <summary>
/// Abruf über die Garmin Personal API, siehe docs/garmin-personal-api.md.
/// Key und Token werden nie geloggt, das Token liegt nur im Arbeitsspeicher.
/// </summary>
public class GarminClient(HttpClient http, Func<string?> readKey, TimeSpan pause) : IGarminClient
{
    public const string BaseUrl = "https://personal.connectapi.garmin.com";

    /// <summary>Kleinste Maximalspanne der Endpunkte (Stress).</summary>
    private const int BlockDays = 28;
    private const int PageSize = 99;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    private string? _token;

    public async Task<GarminData> GetAsync(
        DateOnly from, DateOnly to, DateOnly? activitiesFrom = null, CancellationToken cancellationToken = default)
    {
        List<SleepDto> sleep = [];
        List<HrvDto> hrv = [];
        List<BodyBatteryDto> bodyBattery = [];
        List<StressDto> stress = [];
        List<SummaryDto> summaries = [];
        List<ActivityDto> activities = [];

        // Nacheinander statt parallel, um Garmin nicht mit Anfragen zu überhäufen.
        for (var start = from; start <= to; start = start.AddDays(BlockDays))
        {
            var last = start.AddDays(BlockDays - 1);
            var (a, b) = (Day(start), Day(last < to ? last : to));

            sleep.AddRange(await GetAsync<List<SleepDto>>(
                $"/sleep-service/sleep/dailySleepSummariesByDate?startDate={a}&endDate={b}", cancellationToken) ?? []);
            hrv.AddRange((await GetAsync<HrvRangeDto>(
                $"/hrv-service/hrv/daily/{a}/{b}", cancellationToken))?.HrvSummaries ?? []);
            bodyBattery.AddRange(await GetAsync<List<BodyBatteryDto>>(
                $"/wellness-service/wellness/bodyBattery/reports/daily?startDate={a}&endDate={b}", cancellationToken) ?? []);
            stress.AddRange(await GetAsync<List<StressDto>>(
                $"/usersummary-service/stats/stress/daily/{a}/{b}", cancellationToken) ?? []);
            summaries.AddRange((await GetAsync<SummaryRangeDto>(
                $"/usersummary-service/v2/dailysummaries?startDate={a}&endDate={b}", cancellationToken))?.Data ?? []);
        }

        for (var offset = 0; ; offset += PageSize)
        {
            var page = await GetAsync<List<ActivityDto>>(
                $"/activitylist-service/activities/search/activities?startDate={Day(activitiesFrom ?? from)}&endDate={Day(to)}" +
                $"&start={offset}&limit={PageSize}&sortOrder=desc", cancellationToken) ?? [];
            activities.AddRange(page);
            if (page.Count < PageSize)
            {
                break;
            }
        }

        return new GarminData(
            GarminMapper.ToNights(sleep, hrv, bodyBattery, stress, summaries),
            activities.Select(GarminMapper.ToActivity).OfType<TrainingActivity>().DistinctBy(a => a.Id).ToList());
    }

    private async Task<T?> GetAsync<T>(string path, CancellationToken cancellationToken)
    {
        await Task.Delay(pause, cancellationToken);

        var hadToken = _token is not null;
        var response = await SendAsync(path, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized && hadToken)
        {
            // Token abgelaufen: genau einmal ein neues holen.
            response.Dispose();
            _token = null;
            response = await SendAsync(path, cancellationToken);
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                _token = null;
            }
            response.EnsureSuccessStatusCode();
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(body))
            {
                return default;
            }
            try
            {
                return JsonSerializer.Deserialize<T>(body, Json);
            }
            catch (JsonException e)
            {
                // Nur die Stelle nennen, nie den Inhalt: Er enthält Gesundheitsdaten.
                throw new GarminException(
                    $"Garmin hat in einem unerwarteten Format geantwortet ({path.Split('?', '/')[1]}, Feld {e.Path}).");
            }
        }
    }

    private async Task<HttpResponseMessage> SendAsync(string path, CancellationToken cancellationToken)
    {
        _token ??= await FetchTokenAsync(cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        return await http.SendAsync(request, cancellationToken);
    }

    private async Task<string> FetchTokenAsync(CancellationToken cancellationToken)
    {
        var key = readKey()?.Trim();
        if (string.IsNullOrEmpty(key))
        {
            throw new GarminException("Es ist noch kein Garmin-Key hinterlegt. Er gehört unter „Garmin:ApiKey“ in die dotnet user-secrets.");
        }
        if (!IsHeaderSafe(key))
        {
            // Vorher prüfen: Die Exception von .NET würde den Key im Text nennen.
            throw new GarminException("Der hinterlegte Garmin-Key enthält ungültige Zeichen. Bitte speichere ihn neu.");
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Post, "/personalapitoken-service/personal-api/personal-api-key/token");
        request.Headers.Authorization = new AuthenticationHeaderValue("ApiKey", key);
        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var token = ReadToken(await response.Content.ReadAsStringAsync(cancellationToken));
        return token is not null && IsHeaderSafe(token)
            ? token
            : throw new GarminException("Garmin hat kein verwendbares Zugriffstoken geliefert.");
    }

    // Garmin dokumentiert das Format nicht, deshalb OAuth-JSON oder reiner Text.
    private static string? ReadToken(string body)
    {
        try
        {
            using var json = JsonDocument.Parse(body);
            var root = json.RootElement;
            if (root.ValueKind == JsonValueKind.String)
            {
                return root.GetString();
            }
            if (root.ValueKind == JsonValueKind.Object)
            {
                return root.EnumerateObject()
                    .Where(p => p.Name is "access_token" or "accessToken" or "token"
                        && p.Value.ValueKind == JsonValueKind.String)
                    .Select(p => p.Value.GetString())
                    .FirstOrDefault();
            }
            return null;
        }
        catch (JsonException)
        {
            return body.Trim();
        }
    }

    private static bool IsHeaderSafe(string value) => value.Length > 0 && value.All(c => c is > ' ' and <= '~');

    private static string Day(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
