using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration.UserSecrets;

namespace GarminDashboard.Services;

/// <summary>API-Keys in den dotnet user-secrets, für die Entwicklung.</summary>
public class UserSecretsKeyStore(string path) : ApiKeyStore
{
    private readonly Lock _lock = new();

    public static string DefaultPath => PathHelper.GetSecretsPathFromSecretsId(
        typeof(UserSecretsKeyStore).Assembly.GetCustomAttribute<UserSecretsIdAttribute>()!.UserSecretsId);

    public override string Place => "in den dotnet user-secrets";

    public override string? Read(string name = ClaudeKey)
    {
        lock (_lock)
        {
            return Load()[name]?.GetValue<string>();
        }
    }

    public override void Save(string key)
    {
        lock (_lock)
        {
            var secrets = Load();
            secrets[ClaudeKey] = key;
            Write(secrets);
        }
    }

    public override void Delete()
    {
        lock (_lock)
        {
            var secrets = Load();
            if (secrets.Remove(ClaudeKey))
            {
                Write(secrets);
            }
        }
    }

    private JsonObject Load()
    {
        if (!File.Exists(path))
        {
            return [];
        }
        var options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        return JsonNode.Parse(File.ReadAllText(path), documentOptions: options) as JsonObject ?? [];
    }

    private void Write(JsonObject secrets)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        // Erst vollständig in eine Datei schreiben, die nur der eigene Benutzer
        // lesen darf, dann ersetzen. So geht bei einem Abbruch nichts verloren.
        var temp = path + ".tmp";
        File.Delete(temp);
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }
        using (var writer = new StreamWriter(temp, options))
        {
            writer.Write(secrets.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }
        File.Move(temp, path, overwrite: true);
    }
}
