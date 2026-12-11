using System.Runtime.CompilerServices;
using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Messages;
using GarminDashboard.Persistence;

namespace GarminDashboard.Services;

public record ClaudeTool(string Name, string Description, IReadOnlyDictionary<string, JsonElement> Schema);

/// <param name="Thorough">Mehr Denkaufwand, für große Pläne.</param>
public record ClaudeRequest(
    string Model,
    int MaxTokens,
    IReadOnlyList<ClaudeTool> Tools,
    IReadOnlyList<string> System,
    IReadOnlyList<ChatMessage> Messages,
    bool Thorough = false);

/// <summary>Einziger Zugang zur Claude API, läuft nur auf dem Server.</summary>
public class ClaudeService(ApiKeyStore keys, CoachStore store, AnthropicOptions options)
{
    public virtual bool HasKey => keys.Read() is not null;

    /// <summary>Prüft einen Key mit einer Anfrage, die keine Tokens kostet.</summary>
    public async Task CheckAsync(string key) => await CreateClient(key).Models.Retrieve(options.ChatModel);

    /// <summary>Gewähltes Modell. Unbekannte Werte fallen auf appsettings.json zurück.</summary>
    public async Task<string> GetModelAsync(bool planning)
    {
        var choice = await store.LoadModelsAsync();
        var chosen = planning ? choice.PlanningModel : choice.ChatModel;
        return chosen is not null && options.Prices.ContainsKey(chosen)
            ? chosen
            : planning ? options.PlanningModel : options.ChatModel;
    }

    /// <returns>Die Ereignisse der Antwort als JSON.</returns>
    public virtual async IAsyncEnumerable<JsonElement> StreamAsync(
        ClaudeRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var key = keys.Read() ?? throw new InvalidOperationException("Kein API-Key hinterlegt.");
        var parameters = new MessageCreateParams
        {
            Model = request.Model,
            MaxTokens = request.MaxTokens,
            OutputConfig = new OutputConfig { Effort = request.Thorough ? Effort.Medium : Effort.Low },
            Tools = request.Tools.Select(tool => new ToolUnion(new Tool
            {
                Name = tool.Name,
                Description = tool.Description,
                InputSchema = new InputSchema(tool.Schema),
                Strict = true
            })).ToList(),
            // Prompt Caching: Prompt und Datenpaket einzeln, dazu automatisch der Verlauf.
            // Wiederholte Teile kosten dann nur einen Bruchteil.
            System = request.System
                .Select(text => new TextBlockParam { Text = text, CacheControl = new CacheControlEphemeral() })
                .ToList(),
            CacheControl = new CacheControlEphemeral(),
            Messages = request.Messages.Select(ToParam).ToList()
        };

        await foreach (var e in CreateClient(key).Messages.CreateStreaming(parameters, cancellationToken))
        {
            yield return e.Json;
        }
    }

    /// <summary>Verständliche Meldung, bewusst ohne Details aus der Exception.</summary>
    public static string ErrorMessage(Exception e) => e switch
    {
        AnthropicUnauthorizedException or AnthropicForbiddenException =>
            "Claude hat den API-Key abgelehnt. Bitte prüfe ihn in den Einstellungen.",
        AnthropicNotFoundException => "Das eingestellte Claude-Modell wurde nicht gefunden.",
        AnthropicRateLimitException => "Zu viele Anfragen an Claude. Bitte warte kurz.",
        Anthropic5xxException => "Claude ist gerade überlastet oder gestört. Bitte versuche es gleich noch einmal.",
        AnthropicApiException => "Claude hat die Anfrage abgelehnt. Prüfe, ob dein API-Konto Guthaben hat.",
        AnthropicServiceException => "Die Antwort von Claude wurde unterbrochen. Bitte versuche es noch einmal.",
        AnthropicIOException or HttpRequestException or TaskCanceledException =>
            "Claude ist nicht erreichbar. Bitte prüfe deine Internetverbindung.",
        _ => "Das hat nicht geklappt. Bitte versuche es noch einmal."
    };

    private static MessageParam ToParam(ChatMessage message)
    {
        using var json = JsonDocument.Parse(message.Content);
        var blocks = json.RootElement.EnumerateArray().Select(b => new ContentBlockParam(b.Clone())).ToList();
        return message.FromUser
            ? new UserMessageParam { Content = blocks }
            : new AssistantMessageParam { Content = blocks };
    }

    private static AnthropicClient CreateClient(string key) => new() { ApiKey = key };
}
