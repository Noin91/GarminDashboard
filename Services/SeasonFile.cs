using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace GarminDashboard.Services;

/// <summary>Liest und schreibt den Saisonplan als JSON-Datei.</summary>
public static class SeasonFile
{
    public const int MaxBytes = 1024 * 1024;

    private const int Version = 1;
    private const int MaxText = 1000;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        // Umlaute lesbar lassen. Die Datei landet nie in HTML.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <returns>Den Saisonplan oder alle gefundenen Fehler.</returns>
    public static (Season? Season, IReadOnlyList<string> Errors) Parse(string json)
    {
        JsonNode? root;
        try
        {
            root = JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false });
        }
        catch (JsonException e)
        {
            return (null, [$"Die Datei ist kein gültiges JSON{(e.LineNumber is { } line ? $" (Zeile {line + 1})" : "")}."]);
        }
        if (root is not JsonObject obj)
        {
            return (null, ["Die Datei enthält keinen Saisonplan."]);
        }

        List<string> errors = [];
        var reader = new Reader(obj, "Saisonplan", errors);
        if (reader.Number("version") != Version)
        {
            return (null, [$"Unbekannte Version. Erwartet wird \"version\": {Version}."]);
        }

        var season = new Season
        {
            Motto = reader.Text("motto"),
            Phases = reader.Items("phases", "Phase", "name", r => new SeasonPhase
            {
                Name = r.Text("name"),
                From = r.RequiredDate("from"),
                To = r.RequiredDate("to"),
                Focus = r.Text("focus")
            }),
            Events = reader.Items("events", "Event", "name", r => new SeasonEvent
            {
                Name = r.Text("name"),
                Type = r.Choice<EventType>("type"),
                Priority = r.Choice<EventPriority>("priority"),
                Optional = r.Flag("optional"),
                DateFrom = r.RequiredDate("dateFrom"),
                DateTo = r.RequiredDate("dateTo"),
                DatePrecision = r.Choice<DatePrecision>("datePrecision"),
                DistanceKm = r.Number("distanceKm"),
                ElevationM = r.Number("elevationM"),
                Organizer = r.Text("organizer"),
                Notes = r.Text("notes"),
                Done = r.Date("done")
            }),
            Targets = reader.Items("targets", "Kennzahl", "label", r =>
            {
                var current = r.Number("current");
                var start = r.Number("start");
                var byDate = r.Date("byDate");
                var dueBy = r.Date("dueBy");
                return new SeasonTarget
                {
                    Metric = r.Text("metric"),
                    Label = r.Text("label"),
                    Start = start ?? current,
                    Current = current,
                    GoalMin = r.Number("goalMin"),
                    GoalMax = r.Number("goalMax"),
                    ByDate = byDate ?? dueBy
                };
            }),
            Rules = reader.Items("rules", "Regel", "text", r => new SeasonRule
            {
                Key = r.Text("key"),
                Text = r.Text("text"),
                Weekday = r.Has("weekday") ? r.Choice<DayOfWeek>("weekday") : null,
                EasyShare = r.Number("easyShare"),
                Threshold = r.Number("threshold")
            })
        };
        reader.ReportUnknown();

        return errors.Count == 0 ? (season, []) : (null, errors);
    }

    public static string ToJson(Season season) => Object(
        ("version", Version),
        ("motto", season.Motto),
        ("targets", List(season.Targets, t => Object(
            ("metric", Text(t.Metric)), ("label", t.Label), ("start", t.Start), ("current", t.Current),
            ("goalMin", t.GoalMin), ("goalMax", t.GoalMax), ("byDate", Day(t.ByDate))))),
        ("rules", List(season.Rules, r => Object(
            ("key", Text(r.Key)), ("text", r.Text), ("weekday", r.Weekday?.ToString()),
            ("easyShare", r.EasyShare), ("threshold", r.Threshold)))),
        ("phases", List(season.Phases, p => Object(
            ("name", p.Name), ("from", Day(p.From)), ("to", Day(p.To)), ("focus", Text(p.Focus))))),
        ("events", List(season.Events, e => Object(
            ("name", e.Name), ("type", Lower(e.Type)), ("priority", e.Priority.ToString()), ("optional", e.Optional),
            ("dateFrom", Day(e.DateFrom)), ("dateTo", Day(e.DateTo)), ("datePrecision", Lower(e.DatePrecision)),
            ("distanceKm", e.DistanceKm), ("elevationM", e.ElevationM), ("organizer", Text(e.Organizer)),
            ("notes", Text(e.Notes)), ("done", Day(e.Done)))))
        ).ToJsonString(Options);

    private static JsonObject Object(params (string Name, JsonNode? Value)[] fields) =>
        new(fields.Where(f => f.Value is not null).Select(f => KeyValuePair.Create(f.Name, f.Value)));

    private static JsonArray List<T>(IEnumerable<T> items, Func<T, JsonNode> toNode) => new([.. items.Select(toNode)]);

    private static JsonNode? Text(string value) => value.Length > 0 ? value : null;

    private static JsonNode? Day(DateOnly? date) => date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Lower<T>(T value) where T : struct, Enum => value.ToString().ToLowerInvariant();

    /// <summary>Liest ein JSON-Objekt und sammelt Fehler mit Fundstelle.</summary>
    private class Reader(JsonObject obj, string place, List<string> errors)
    {
        private readonly HashSet<string> _known = [];

        public bool Has(string name) => Get(name) is not null;

        public string Text(string name)
        {
            if (Get(name) is not { } node)
            {
                return "";
            }
            if (node.GetValueKind() != JsonValueKind.String)
            {
                Report($"„{name}“ muss ein Text sein.");
                return "";
            }
            var text = node.GetValue<string>().Trim();
            if (text.Length > MaxText)
            {
                Report($"„{name}“ ist länger als {MaxText} Zeichen.");
            }
            return text;
        }

        public double? Number(string name)
        {
            if (Get(name) is not { } node)
            {
                return null;
            }
            if (node.GetValueKind() == JsonValueKind.Number && node.AsValue().TryGetValue<double>(out var value)
                && double.IsFinite(value))
            {
                return value;
            }
            Report($"„{name}“ muss eine Zahl sein.");
            return null;
        }

        public bool Flag(string name)
        {
            var node = Get(name);
            if (node is not null && node.GetValueKind() is not (JsonValueKind.True or JsonValueKind.False))
            {
                Report($"„{name}“ muss true oder false sein.");
                return false;
            }
            return node?.GetValue<bool>() ?? false;
        }

        public DateOnly? Date(string name)
        {
            var text = Text(name);
            if (text.Length == 0)
            {
                return null;
            }
            if (DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                return date;
            }
            Report($"„{name}“ ist kein gültiges Datum. Erwartet wird JJJJ-MM-TT, zum Beispiel 2027-05-31.");
            return null;
        }

        public DateOnly RequiredDate(string name)
        {
            if (!Has(name))
            {
                Report($"„{name}“ fehlt.");
            }
            return Date(name) ?? default;
        }

        public T Choice<T>(string name) where T : struct, Enum
        {
            var text = Text(name);
            foreach (var value in Enum.GetValues<T>())
            {
                if (value.ToString().Equals(text, StringComparison.OrdinalIgnoreCase))
                {
                    return value;
                }
            }
            var allowed = string.Join(", ", Enum.GetNames<T>());
            Report($"„{name}“ fehlt oder ist unbekannt. Möglich sind: {allowed}.");
            return default;
        }

        public List<T> Items<T>(string name, string kind, string title, Func<Reader, T> create) where T : SeasonItem
        {
            if (Get(name) is not { } node)
            {
                return [];
            }
            if (node is not JsonArray array)
            {
                Report($"„{name}“ muss eine Liste sein.");
                return [];
            }

            List<T> items = [];
            for (var i = 0; i < array.Count; i++)
            {
                var place = $"{kind} {i + 1}";
                if (array[i] is not JsonObject entry)
                {
                    errors.Add($"{place}: kein gültiger Eintrag.");
                    continue;
                }
                if (entry[title] is JsonValue value && value.GetValueKind() == JsonValueKind.String)
                {
                    place += $" („{value.GetValue<string>()}“)";
                }

                var before = errors.Count;
                var reader = new Reader(entry, place, errors);
                var item = create(reader);
                reader.ReportUnknown();
                if (errors.Count == before)
                {
                    errors.AddRange(SeasonCheck.Problems(item).Select(p => $"{place}: {p}"));
                }
                items.Add(item);
            }
            return items;
        }

        /// <summary>Unbekannte Felder melden, damit beim Import nichts still verloren geht.</summary>
        public void ReportUnknown()
        {
            foreach (var (name, _) in obj.Where(p => !_known.Contains(p.Key)))
            {
                Report($"Das Feld „{name}“ ist unbekannt.");
            }
        }

        private JsonNode? Get(string name)
        {
            _known.Add(name);
            return obj[name];
        }

        private void Report(string message) => errors.Add($"{place}: {message}");
    }
}
