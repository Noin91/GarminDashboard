using System.Globalization;
using System.Net;
using GarminDashboard.Components;
using GarminDashboard.Services;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("de-DE");
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("de-DE");

var builder = WebApplication.CreateBuilder(args);

// Fest an Loopback binden: Das hat Vorrang vor ASPNETCORE_URLS, die App ist
// also auch bei falscher Konfiguration nicht aus dem Netzwerk erreichbar.
var port = builder.Configuration.GetValue("Dashboard:Port", 5044);
builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, port));

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

if (!builder.Configuration.GetValue<bool>("Garmin:UseMock"))
{
    throw new InvalidOperationException(
        "Der echte Garmin-Client fehlt noch. Bitte mit Garmin:UseMock = true starten (Umgebung Development).");
}
builder.Services.AddSingleton<IGarminClient, MockGarminClient>();
builder.Services.AddSingleton<SyncService>();
builder.Services.AddSingleton<RecommendationService>();
builder.Services.AddSingleton<ClaudeExportService>();

var app = builder.Build();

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
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
