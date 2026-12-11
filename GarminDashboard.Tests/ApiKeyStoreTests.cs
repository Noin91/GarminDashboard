using System.Text.Json.Nodes;
using GarminDashboard.Services;
using Xunit;

namespace GarminDashboard.Tests;

public sealed class ApiKeyStoreTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory().FullName;
    private string FilePath => Path.Combine(_folder, "neu", "secrets.json");

    [Fact]
    public void Key_speichern_lesen_und_entfernen()
    {
        var store = new UserSecretsKeyStore(FilePath);
        Assert.Null(store.Read());

        store.Save("testwert");
        Assert.Equal("testwert", new UserSecretsKeyStore(FilePath).Read());

        store.Delete();
        Assert.Null(store.Read());
    }

    [Fact]
    public void Andere_Secrets_bleiben_erhalten()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, """{ "Garmin:ApiKey": "bleibt" }""");
        var store = new UserSecretsKeyStore(FilePath);

        store.Save("testwert");
        store.Delete();

        Assert.Equal("bleibt", JsonNode.Parse(File.ReadAllText(FilePath))!["Garmin:ApiKey"]!.GetValue<string>());
    }

    [Fact]
    public void Nur_der_eigene_Benutzer_darf_die_Datei_lesen()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        new UserSecretsKeyStore(FilePath).Save("testwert");
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(FilePath));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);
}
