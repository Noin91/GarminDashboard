using System.Runtime.CompilerServices;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Messages;

namespace GarminDashboard.Services;

public class ClaudeOptions
{
    public string Model { get; set; } = "claude-haiku-5-5";
    public int MaxTokens { get; set; } = 2048;
}

public record ChatTurn(bool FromUser, string Text);

/// <summary>Ein Stück der Antwort: Text, Verbrauch oder der Grund für das Ende.</summary>
public record ChatChunk(string? Text = null, long InputTokens = 0, long OutputTokens = 0, string? StopReason = null);

/// <summary>Einziger Zugang zur Claude API, läuft nur auf dem Server.</summary>
public class ClaudeService(ApiKeyStore keys, IConfiguration configuration)
{
    private readonly ClaudeOptions _options = configuration.GetSection("Claude").Get<ClaudeOptions>() ?? new();

    /// <summary>Prüft einen Key mit einer Anfrage, die keine Tokens kostet.</summary>
    public async Task CheckAsync(string key) => await CreateClient(key).Models.Retrieve(_options.Model);

    public async IAsyncEnumerable<ChatChunk> StreamAsync(
        IReadOnlyList<string> system,
        IEnumerable<ChatTurn> turns,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var key = keys.Read() ?? throw new InvalidOperationException("Kein API-Key hinterlegt.");
        var parameters = new MessageCreateParams
        {
            Model = _options.Model,
            MaxTokens = _options.MaxTokens,
            OutputConfig = new OutputConfig { Effort = Effort.Low },
            // Prompt Caching: Wiederholte Teile des Gesprächs kosten nur einen Bruchteil.
            CacheControl = new CacheControlEphemeral(),
            System = system.Select(text => new TextBlockParam { Text = text }).ToList(),
            Messages = turns
                .Select(t => t.FromUser
                    ? (MessageParam)new UserMessageParam { Content = t.Text }
                    : new AssistantMessageParam { Content = t.Text })
                .ToList()
        };

        await foreach (var e in CreateClient(key).Messages.CreateStreaming(parameters, cancellationToken))
        {
            if (e.TryPickStart(out var start))
            {
                var usage = start.Message.Usage;
                yield return new ChatChunk(InputTokens:
                    usage.InputTokens + (usage.CacheReadInputTokens ?? 0) + (usage.CacheCreationInputTokens ?? 0));
            }
            else if (e.TryPickContentBlockDelta(out var block) && block.Delta.TryPickText(out var text))
            {
                yield return new ChatChunk(text.Text);
            }
            else if (e.TryPickDelta(out var delta))
            {
                yield return new ChatChunk(OutputTokens: delta.Usage.OutputTokens, StopReason: delta.Delta.StopReason?.Raw());
            }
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

    private static AnthropicClient CreateClient(string key) => new() { ApiKey = key };
}
