using GarminDashboard.Services;
using Xunit;

namespace GarminDashboard.Tests;

public class KeychainKeyStoreTests
{
    private readonly List<(string[] Arguments, string? Input)> _calls = [];
    private (int, string) _answer = (44, "");

    private KeychainKeyStore Create() => new((arguments, input) =>
    {
        _calls.Add((arguments, input));
        return _answer;
    });

    [Fact]
    public void Fehlender_Eintrag_ist_kein_Fehler()
    {
        Assert.Null(Create().Read());
        Assert.Equal("find-generic-password -s GarminDashboard -a Anthropic:ApiKey -w", string.Join(' ', _calls[0].Arguments));
        Create().Delete();
    }

    [Fact]
    public void Wiederholtes_Lesen_startet_das_Programm_nur_einmal()
    {
        _answer = (0, "wert\n");
        var store = Create();
        Assert.Equal("wert", store.Read(ApiKeyStore.GarminKey));
        Assert.Equal("wert", store.Read(ApiKeyStore.GarminKey));
        Assert.Contains("Garmin:ApiKey", Assert.Single(_calls).Arguments);
    }

    [Fact]
    public void Key_steht_beim_Speichern_nie_in_den_Argumenten()
    {
        const string key = "te\"st\\wert";
        _answer = (0, key + "\n");
        Create().Save(key);
        Assert.DoesNotContain(_calls, c => c.Arguments.Any(a => a.Contains("wert")));
        Assert.EndsWith("-w \"te\\\"st\\\\wert\"\n", _calls[0].Input);
    }

    [Fact]
    public void Misslungenes_Speichern_faellt_auf()
    {
        Assert.Throws<IOException>(() => Create().Save("wert"));
        // Ein Zeilenumbruch könnte sonst einen weiteren Befehl einschleusen.
        _calls.Clear();
        Assert.Throws<IOException>(() => Create().Save("a\nb"));
        Assert.Empty(_calls);
    }
}
