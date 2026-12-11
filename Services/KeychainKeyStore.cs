using System.Diagnostics;

namespace GarminDashboard.Services;

/// <summary>API-Keys im macOS-Schlüsselbund, für die installierte Version.</summary>
/// <param name="run">Ruft das Programm security mit Argumenten und Eingabe auf, in Tests ersetzt.</param>
public class KeychainKeyStore(Func<string[], string?, (int ExitCode, string Output)> run) : ApiKeyStore
{
    private const string Service = "GarminDashboard";
    private const int NotFound = 44;

    // Jede Abfrage startet ein Programm, und die Oberfläche fragt oft.
    private static readonly TimeSpan CacheTime = TimeSpan.FromMinutes(1);

    private readonly Lock _lock = new();
    private readonly Dictionary<string, (string? Key, long At)> _cache = [];

    public KeychainKeyStore() : this(RunSecurity) { }

    public override string Place => "im macOS-Schlüsselbund";

    public override string? Read(string name = ClaudeKey)
    {
        lock (_lock)
        {
            if (_cache.TryGetValue(name, out var cached) && Stopwatch.GetElapsedTime(cached.At) < CacheTime)
            {
                return cached.Key;
            }
            var (exitCode, output) = run(["find-generic-password", "-s", Service, "-a", name, "-w"], null);
            var key = exitCode == 0 && output.Trim() is { Length: > 0 } text ? text : null;
            _cache[name] = (key, Stopwatch.GetTimestamp());
            return key;
        }
    }

    public override void Save(string key)
    {
        if (key.Any(c => c is <= ' ' or > '~'))
        {
            throw new IOException("Der Key enthält unerlaubte Zeichen.");
        }
        lock (_lock)
        {
            // Über die Eingabe statt als Argument: Argumente sieht jeder Prozess in der Prozessliste.
            var quoted = key.Replace("\\", "\\\\").Replace("\"", "\\\"");
            run(["-i"], $"add-generic-password -U -s \"{Service}\" -a \"{ClaudeKey}\" -w \"{quoted}\"\n");
            _cache.Clear();
            if (Read() != key)
            {
                throw new IOException("Der Schlüsselbund hat den Key nicht übernommen.");
            }
        }
    }

    public override void Delete()
    {
        lock (_lock)
        {
            _cache.Clear();
            if (run(["delete-generic-password", "-s", Service, "-a", ClaudeKey], null).ExitCode is not (0 or NotFound))
            {
                throw new IOException("Der Schlüsselbund hat den Key nicht gelöscht.");
            }
        }
    }

    private static (int, string) RunSecurity(string[] arguments, string? input)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("/usr/bin/security", arguments)
            {
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            })!;
            var output = process.StandardOutput.ReadToEndAsync();
            _ = process.StandardError.ReadToEndAsync();
            process.StandardInput.Write(input);
            process.StandardInput.Close();
            // Ein gesperrter Schlüsselbund kann auf eine Eingabe warten.
            if (!process.WaitForExit(TimeSpan.FromSeconds(20)))
            {
                process.Kill();
                return (-1, "");
            }
            return (process.ExitCode, output.GetAwaiter().GetResult());
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            throw new IOException("Das Programm security ließ sich nicht starten.", e);
        }
    }
}
