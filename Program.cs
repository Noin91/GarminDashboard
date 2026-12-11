using System.Globalization;
using System.Net;
using System.Text;
using GarminDashboard.Components;
using GarminDashboard.Persistence;
using GarminDashboard.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("de-DE");
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("de-DE");

var builder = WebApplication.CreateBuilder(args);

// Fest an Loopback binden: Das hat Vorrang vor ASPNETCORE_URLS, die App ist
// also auch bei falscher Konfiguration nicht aus dem Netzwerk erreichbar.
var port = builder.Configuration.GetValue("Dashboard:Port", 5044);
builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, port));

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// In der Entwicklung der Projektordner, installiert der übliche Ort für App-Daten.
var dataFolder = Path.Combine(
    builder.Environment.ContentRootPath, builder.Configuration["Database:Folder"] ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "GarminDashboard"));
var connection = new SqliteConnectionStringBuilder
{
    DataSource = Path.Combine(dataFolder, "garmin.db")
};
builder.Services.AddDbContextFactory<GarminDbContext>(options => options.UseSqlite(connection.ToString()));
builder.Services.AddSingleton<GarminStore>();

// Eigener HttpClient statt Factory: Die würde jede Anfrage loggen.
builder.Services.AddSingleton<IGarminClient>(services => new GarminClient(
    new HttpClient(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(10)
    })
    {
        BaseAddress = new Uri(GarminClient.BaseUrl),
        Timeout = TimeSpan.FromSeconds(30)
    },
    () => services.GetRequiredService<ApiKeyStore>().Read(ApiKeyStore.GarminKey),
    pause: TimeSpan.FromMilliseconds(300)));
builder.Services.AddSingleton(builder.Configuration.GetSection("Anthropic").Get<AnthropicOptions>() ?? new());
builder.Services.AddSingleton<CoachStore>();
builder.Services.AddSingleton<SeasonStore>();
builder.Services.AddSingleton<PlanStore>();
builder.Services.AddSingleton<DayStore>();
builder.Services.AddSingleton<TrainingPlanner>();
// Installiert aus dem Schlüsselbund: Der schützt die Keys verschlüsselt, user-secrets liegen im Klartext.
builder.Services.AddSingleton<ApiKeyStore>(builder.Environment.IsDevelopment() || !OperatingSystem.IsMacOS()
    ? new UserSecretsKeyStore(UserSecretsKeyStore.DefaultPath)
    : new KeychainKeyStore());
builder.Services.AddSingleton<ClaudeService>();
builder.Services.AddSingleton(services => ActivatorUtilities.CreateInstance<CoachChat>(
    services, Path.Combine(builder.Environment.ContentRootPath, "Prompts", "coach.md")));
builder.Services.AddSingleton<SyncService>();
builder.Services.AddSingleton<RecommendationService>();
builder.Services.AddSingleton<ClaudeExportService>();

var app = builder.Build();

// Nur der eigene Benutzer darf den Ordner mit den Gesundheitsdaten öffnen.
if (OperatingSystem.IsWindows())
{
    Directory.CreateDirectory(dataFolder);
}
else
{
    Directory.CreateDirectory(
        dataFolder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
}
await using (var db = await app.Services.GetRequiredService<IDbContextFactory<GarminDbContext>>().CreateDbContextAsync())
{
    await db.Database.MigrateAsync();
}
await app.Services.GetRequiredService<SyncService>().LoadAsync();
var planner = app.Services.GetRequiredService<TrainingPlanner>();
await planner.LoadAsync();
await planner.UpdateTargetsAsync(
    await app.Services.GetRequiredService<CoachStore>().LoadProfileAsync(), DateOnly.FromDateTime(DateTime.Now));

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}

// Content Security Policy: Der Browser lädt und kontaktiert nur diese App.
// 'self' schließt den WebSocket von Blazor ein. "dotnet watch" nutzt einen
// eigenen Port, deshalb sind lokale WebSockets nur in der Entwicklung erlaubt.
var connectSrc = app.Environment.IsDevelopment()
    ? "'self' ws://localhost:* ws://127.0.0.1:*"
    : "'self'";
var csp = $"default-src 'self'; connect-src {connectSrc}; object-src 'none'; " +
          "base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

app.Use((context, next) =>
{
    // Erst beim Senden setzen, weil der Exception Handler Header zurücksetzt.
    context.Response.OnStarting(() =>
    {
        var headers = context.Response.Headers;
        headers.ContentSecurityPolicy = csp;
        headers.XContentTypeOptions = "nosniff";
        headers["Referrer-Policy"] = "no-referrer";
        return Task.CompletedTask;
    });
    return next(context);
});

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAntiforgery();

app.MapStaticAssets();
// Für das App-Bundle und die Skripte: Läuft der Dienst, und ist die Datenbank erreichbar?
app.MapGet("/health", async (IDbContextFactory<GarminDbContext> contexts) =>
{
    await using var db = await contexts.CreateDbContextAsync();
    return await db.Database.CanConnectAsync()
        ? Results.Text("GarminDashboard ok")
        : Results.Text("GarminDashboard: Datenbank nicht erreichbar", statusCode: StatusCodes.Status503ServiceUnavailable);
});
// Alte Adresse, etwa aus Lesezeichen.
app.MapGet("/trainingsplanung", () => Results.Redirect("/trainingsplan"));
app.MapGet("/saison/export", async (SeasonStore seasons) => await seasons.LoadAsync() is { } season
    ? Results.File(Encoding.UTF8.GetBytes(SeasonFile.ToJson(season)), "application/json", "saison.json")
    : Results.NotFound());
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
