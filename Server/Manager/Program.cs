using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Bumpolino.Server;
using Microsoft.AspNetCore.HttpOverrides;

const int NewGamesPerMinute = 10;
const int QuestionsPerMinute = 600;

var builder = WebApplication.CreateBuilder(args);
var settings = Settings.FromEnvironment();
builder.Logging.AddSimpleConsole(console => console.TimestampFormat = "yyyy-MM-dd HH:mm:ss ");
builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
builder.WebHost.ConfigureKestrel(server => server.Limits.MaxRequestBodySize = 4096);
builder.Services.ConfigureHttpJsonOptions(json => json.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSingleton(settings);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<Func<GameOrder, IGameProcess>>(order => new GameProcess(settings.GamePath, order));
builder.Services.AddSingleton<Games>();
builder.Services.AddHostedService<Housekeeping>();
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    // Only Traefik gets here, and its address is not known beforehand.
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});
builder.Services.AddRateLimiter(limiter =>
{
    limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(request =>
    {
        var isNew = HttpMethods.IsPost(request.Request.Method);
        return RateLimitPartition.GetFixedWindowLimiter($"{AddressOf(request)} {isNew}",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = isNew ? NewGamesPerMinute : QuestionsPerMinute, Window = TimeSpan.FromMinutes(1) });
    });
});

var app = builder.Build();
app.UseForwardedHeaders();
app.UseRateLimiter();
app.MapGet("/games", (Games games) => new { settings.Version, Games = games.Listed });
app.MapPost("/games", async (NewGame wanted, Games games, HttpContext request) =>
{
    var (order, refusal) = wanted.Version == settings.Version
        ? await games.Create(wanted.Name, wanted.JoinCode, AddressOf(request), request.RequestAborted)
        : (null, Refusal.DifferentVersion);
    return order != null ? Results.Ok(new { order.Id, order.Port }) : Results.Json(new { Refusal = refusal }, statusCode: StatusCodes.Status409Conflict);
});
app.Logger.LogInformation("Room for {MostGames} games of version {Version}", settings.MostGames, settings.Version);
app.Run();

static string AddressOf(HttpContext request) => request.Connection.RemoteIpAddress?.ToString() ?? "";

/// <summary>What a PC asks for.</summary>
sealed record NewGame(string? Name, string? JoinCode, string? Version);

/// <summary>Ends games that hang, and all of them when the container stops.</summary>
sealed class Housekeeping(Games games) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        try { while (await timer.WaitForNextTickAsync(stopping)) games.EndSilentOnes(); }
        catch (OperationCanceledException) { }
        games.EndAll();
    }
}

/// <summary>So that the tests can start it.</summary>
public partial class Program;
