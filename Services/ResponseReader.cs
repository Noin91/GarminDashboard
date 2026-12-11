using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace GarminDashboard.Services;

/// <summary>Setzt eine gestreamte Claude-Antwort aus ihren Ereignissen zusammen.</summary>
public class ResponseReader
{
    private record Block(JsonObject Start, StringBuilder Text, StringBuilder Signature, StringBuilder Input);

    private readonly List<Block> _blocks = [];

    public ApiUsage Usage { get; } = new();
    public string? StopReason { get; private set; }

    public string Text => string.Concat(_blocks.Where(b => Type(b) == "text").Select(b => b.Text));
    public bool UsesTool => _blocks.Any(b => Type(b) == "tool_use");

    public void Add(JsonElement e)
    {
        switch (e.GetProperty("type").GetString())
        {
            case "message_start":
                ReadUsage(e.GetProperty("message"));
                break;

            case "content_block_start":
                var start = JsonObject.Create(e.GetProperty("content_block"))!;
                var block = new Block(start, new(), new(), new());
                block.Text.Append(Value(start, "text") ?? Value(start, "thinking"));
                block.Signature.Append(Value(start, "signature"));
                _blocks.Add(block);
                break;

            case "content_block_delta":
                var delta = e.GetProperty("delta");
                var current = _blocks[e.GetProperty("index").GetInt32()];
                switch (delta.GetProperty("type").GetString())
                {
                    case "text_delta": current.Text.Append(delta.GetProperty("text").GetString()); break;
                    case "thinking_delta": current.Text.Append(delta.GetProperty("thinking").GetString()); break;
                    case "signature_delta": current.Signature.Append(delta.GetProperty("signature").GetString()); break;
                    case "input_json_delta": current.Input.Append(delta.GetProperty("partial_json").GetString()); break;
                }
                break;

            case "message_delta":
                StopReason = e.GetProperty("delta").TryGetProperty("stop_reason", out var reason) ? reason.GetString() : null;
                ReadUsage(e);
                break;
        }
    }

    /// <summary>Alle Blöcke in der Form, in der sie an die API zurückgehen.</summary>
    /// <exception cref="JsonException">Die Tool-Eingabe ist unvollständig.</exception>
    public JsonArray Content(bool withThinking)
    {
        var content = new JsonArray();
        foreach (var block in _blocks)
        {
            var node = (JsonObject)block.Start.DeepClone();
            switch (Type(block))
            {
                // Leere Textblöcke weist die API zurück.
                case "text" when block.Text.Length == 0:
                case "thinking" or "redacted_thinking" when !withThinking:
                    continue;
                case "text":
                    node["text"] = block.Text.ToString();
                    break;
                case "thinking":
                    node["thinking"] = block.Text.ToString();
                    node["signature"] = block.Signature.ToString();
                    break;
                case "tool_use":
                    node["input"] = JsonNode.Parse(block.Input.Length > 0 ? block.Input.ToString() : "{}");
                    break;
            }
            content.Add(node);
        }
        return content;
    }

    private void ReadUsage(JsonElement e)
    {
        if (!e.TryGetProperty("usage", out var usage))
        {
            return;
        }
        // Die Werte sind Gesamtstände, kein Zuwachs.
        long Read(string name, long current) =>
            usage.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : current;
        Usage.InputTokens = Read("input_tokens", Usage.InputTokens);
        Usage.OutputTokens = Read("output_tokens", Usage.OutputTokens);
        Usage.CacheReadTokens = Read("cache_read_input_tokens", Usage.CacheReadTokens);
        Usage.CacheWriteTokens = Read("cache_creation_input_tokens", Usage.CacheWriteTokens);
    }

    private static string? Type(Block block) => Value(block.Start, "type");

    private static string? Value(JsonObject node, string name) => node[name]?.GetValue<string>();
}
