using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SpaceMMO.AccountApi;
using SpaceMMO.Data;
using SpaceMMO.Shared.Account;
using SpaceMMO.Shared.Net;

// Account API: registration, login, pilot creation and game tickets.
// Usage: SpaceMMO.AccountApi [--urls http://localhost:5080] [--zone 127.0.0.1:7777] [--log-file path]
var builder = WebApplication.CreateBuilder(args);

if (string.IsNullOrEmpty(builder.Configuration["urls"]))
    builder.WebHost.UseUrls(NetConfig.DefaultAccountApiUrl);
if (builder.Configuration["log-file"] is { Length: > 0 } logFile)
    builder.Logging.AddProvider(new FileLoggerProvider(logFile));
builder.Logging.AddFilter("Microsoft", LogLevel.Warning);
builder.Logging.AddFilter("Microsoft.Hosting.Lifetime", LogLevel.Information);
// EF logs an error for the migration history check on a fresh database; real failures surface as exceptions.
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.None);

var zone = builder.Configuration["zone"] ?? $"127.0.0.1:{NetConfig.DefaultZonePort}";
var zoneColon = zone.LastIndexOf(':');
builder.Services.AddSingleton(new ApiSettings(zone[..zoneColon], int.Parse(zone[(zoneColon + 1)..])));

var connectionString = ServerConfig.ConnectionString();
builder.Services.AddDbContext<SpaceMmoDbContext>(options =>
    options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention());
builder.Services.AddSingleton<IPasswordHasher<Account>, PasswordHasher<Account>>();

var tokens = new GameTokens(ServerConfig.SigningKey());
builder.Services.AddSingleton(tokens);
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.MapInboundClaims = false; // keep "sub" as "sub"
    options.TokenValidationParameters = tokens.SessionParameters();
});
builder.Services.AddAuthorization();

// Login and registration: at most 20 tries a minute from one address (password guessing).
builder.Services.AddRateLimiter(limiter =>
{
    limiter.AddPolicy(Program.AuthRateLimit, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
    limiter.OnRejected = (context, cancel) => new ValueTask(context.HttpContext.Response.WriteAsJsonAsync(
        new ApiError(ApiErrorCodes.TooManyRequests, "Çok fazla deneme. Bir dakika sonra tekrar dene."), cancel));
    limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
});

var app = builder.Build();

// Bring the database schema up to date before answering anyone.
using (var scope = app.Services.CreateScope())
{
    var log = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        scope.ServiceProvider.GetRequiredService<SpaceMmoDbContext>().Database.Migrate();
        log.LogInformation("Database is up to date.");
    }
    catch (Exception e)
    {
        log.LogCritical("Cannot reach the database ({Message}). Is PostgreSQL running?", e.Message);
        return 1;
    }
}

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/", () => "SpaceMMO account API");
app.MapAuthEndpoints();
app.MapPilotEndpoints();
app.MapTicketEndpoints();
if (app.Environment.IsDevelopment())
    app.MapDevEndpoints();

app.Logger.LogInformation("Account API on {Urls} ({Environment}); tickets point to zone {Zone}.",
    string.Join(", ", app.Urls.DefaultIfEmpty(NetConfig.DefaultAccountApiUrl)), app.Environment.EnvironmentName, zone);
app.Run();
return 0;

public partial class Program
{
    public const string AuthRateLimit = "auth";
}
