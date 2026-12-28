using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using SlimsteMensTimerServer.Hubs;
using SlimsteMensTimerServer.Models;
using SlimsteMensTimerServer.Services;

var builder = WebApplication.CreateBuilder(args);

// Enables Windows Service lifecycle (signals SCM, sets content root to exe directory)
builder.Host.UseWindowsService();

// ── Services ────────────────────────────────────────────────────────────────

builder.Services.AddControllers();

// SignalR for real-time score broadcasting to browser clients
builder.Services.AddSignalR();

// Swagger / OpenAPI — useful during development for manual API testing
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Application services
builder.Services.AddSingleton<SessionStore>();
builder.Services.AddSingleton<IpAddressHelper>();
builder.Services.AddSingleton<RoundService>();
builder.Services.AddSingleton<ScoringService>();
builder.Services.AddSingleton<CsvQuestionSource>(sp =>
{
    var configured = builder.Configuration["GameSettings:QuestionsPath"];
    var dir = string.IsNullOrWhiteSpace(configured)
        ? Path.Combine(AppContext.BaseDirectory, "questions")
        : Path.GetFullPath(configured, AppContext.BaseDirectory);
    return new CsvQuestionSource(dir, sp.GetRequiredService<ILogger<CsvQuestionSource>>(),
                                 dataDirectory: DataDirectory.Resolve(builder.Configuration))
    {
        TopicBalance = builder.Configuration.GetValue("GameSettings:TopicBalance", true),
    };
});
builder.Services.AddSingleton<IQuestionSource>(sp => sp.GetRequiredService<CsvQuestionSource>());
builder.Services.AddHostedService<HeartbeatMonitor>();
builder.Services.AddSingleton(new StartupInfo(DateTimeOffset.UtcNow));

// Health checks — exposed at /health
builder.Services.AddHealthChecks();

// ── App ─────────────────────────────────────────────────────────────────────

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Static files (lobby.html, scoreboard.html, JS, CSS) served from wwwroot/
app.UseDefaultFiles();
// No heuristic caching: browsers must revalidate (ETag) so that phones and the scoreboard
// never run an old player.js / lobby.js after the server has been updated.
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
        ctx.Context.Response.Headers.CacheControl = "no-cache"
});

// No CORS: all pages come from this server. Other websites may not change anything here.
app.Use(async (http, next) =>
{
    var request = http.Request;
    if (!OriginCheck.IsAllowed(request.Method, request.Path, request.Headers.Origin.ToString(),
                               request.Scheme, request.Host))
    {
        http.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }
    await next();
});

app.MapControllers();
app.MapHub<GameHub>("/gamehub");
app.MapHealthChecks("/health");

// /join/{sessionId} — deep-link target encoded in the QR code.
// Browser users land on player.html; the Android app parses this URL directly and never follows the redirect.
app.MapGet("/join/{sessionId}", (string sessionId, SessionStore store) =>
{
    var session = store.GetSession(sessionId);
    if (session is null || session.State == SessionState.Ended)
        return Results.Redirect("/lobby.html");
    return Results.Redirect($"/player.html?session={sessionId}");
});

// The manual lives in docs/ and is copied next to the exe; help.js shows one chapter per page
app.MapGet("/handleiding.md", (HttpContext http) =>
{
    var file = Path.Combine(AppContext.BaseDirectory, "HANDLEIDING.md");
    if (!File.Exists(file)) return Results.NotFound();
    http.Response.Headers.CacheControl = "no-cache";
    return Results.File(file, "text/markdown; charset=utf-8");
});

// Log the server's LAN address on startup so it's easy to find
app.Lifetime.ApplicationStarted.Register(() =>
{
    var ipHelper = app.Services.GetRequiredService<IpAddressHelper>();
    app.Logger.LogInformation("Server ready. LAN address: {JoinBase}", ipHelper.BuildJoinUrl(string.Empty).TrimEnd('/'));
    app.Logger.LogInformation("Swagger UI: http://localhost:{Port}/swagger",
        new Uri(builder.Configuration["Urls"] ?? "http://0.0.0.0:5000").Port);
});

app.Run();
