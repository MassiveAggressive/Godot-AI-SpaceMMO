using System;
using System.Linq;
using System.Net.Http;
using HttpClient = System.Net.Http.HttpClient;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using SpaceMMO.Client.Dev;
using SpaceMMO.Shared.Account;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Net;

namespace SpaceMMO.Client.Net;

/// <summary>
/// Autoload that talks to the account API over HTTP: registering, logging in, creating the pilot and getting game
/// tickets for the zone server. Holds the session token while logged in. Calls are awaited on the main thread
/// (Godot's synchronization context), so callers may touch nodes after an <c>await</c>.
/// <para>Command line (after <c>--</c>): <c>--api=http://host:port</c>.</para>
/// </summary>
[GlobalClass]
public partial class AccountClient : Node
{
    /// <summary>Client-side error codes, next to the API's <see cref="ApiErrorCodes"/>.</summary>
    public const string Unreachable = "unreachable";
    public const string Unexpected = "unexpected";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static AccountClient Instance { get; private set; } = null!;

    public string? SessionToken { get; private set; }
    public string Username { get; private set; } = "";
    /// <summary>The account's pilot, or null if it has none yet.</summary>
    public PilotInfo? Pilot { get; private set; }
    public bool IsLoggedIn => SessionToken is not null;

    private HttpClient _http = null!;

    public override void _EnterTree() => Instance = this;

    public override void _Ready()
    {
        var url = CommandLine.Value("api") ?? NetConfig.DefaultAccountApiUrl;
        _http = new HttpClient { BaseAddress = new Uri(url), Timeout = TimeSpan.FromSeconds(10) };
    }

    public override void _ExitTree() => _http.Dispose();

    public async Task<ApiResult<bool>> Register(string username, string password)
    {
        var result = await Call<bool>(HttpMethod.Post, "/auth/register", new RegisterRequest(username, password));
        return result.Ok ? result with { Value = true } : result;
    }

    public async Task<ApiResult<LoginResponse>> Login(string username, string password)
    {
        var result = await Call<LoginResponse>(HttpMethod.Post, "/auth/login", new LoginRequest(username, password));
        if (result.Value is { } login)
        {
            SessionToken = login.SessionToken;
            Username = username;
            Pilot = login.Pilot;
        }
        return result;
    }

    public async Task<ApiResult<PilotInfo>> CreatePilot(string name, Faction faction)
    {
        var result = await Call<PilotInfo>(HttpMethod.Post, "/pilot", new CreatePilotRequest(name, faction));
        if (result.Value is { } pilot) Pilot = pilot;
        return result;
    }

    /// <summary>A one-time ticket for joining the zone server; it expires within a minute.</summary>
    public Task<ApiResult<TicketResponse>> GetTicket() => Call<TicketResponse>(HttpMethod.Post, "/game/ticket", null);

    public void Logout()
    {
        SessionToken = null;
        Pilot = null;
    }

    /// <summary>
    /// Development login for test clients started with <c>--name</c>: logs into the account of that name with a
    /// password derived from it, registering the account and creating its pilot first if needed.
    /// </summary>
    public async Task<ApiError?> DevLogin(string name)
    {
        var password = $"dev-{name.ToLowerInvariant()}-local";
        var login = await Login(name, password);
        if (login.Error?.Code == ApiErrorCodes.InvalidCredentials)
        {
            var register = await Register(name, password);
            if (!register.Ok && register.Error!.Code != ApiErrorCodes.UsernameTaken) return register.Error;
            login = await Login(name, password);
        }
        if (!login.Ok) return login.Error;
        if (Pilot is not null) return null;

        var faction = Factions.All[name.Sum(c => c) % Factions.All.Count]; // same faction on every machine
        return (await CreatePilot(name, faction)).Error;
    }

    private async Task<ApiResult<T>> Call<T>(HttpMethod method, string path, object? body)
    {
        try
        {
            using var request = new HttpRequestMessage(method, path);
            if (body is not null) request.Content = JsonContent.Create(body, body.GetType(), options: Json);
            if (SessionToken is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", SessionToken);

            using var response = await _http.SendAsync(request);
            var status = (int)response.StatusCode;
            if (response.IsSuccessStatusCode)
            {
                if (typeof(T) == typeof(bool)) return new ApiResult<T>(default, null, status);
                var value = await response.Content.ReadFromJsonAsync<T>(Json);
                return value is null
                    ? new ApiResult<T>(default, new ApiError(Unexpected, "Sunucudan boş cevap geldi."), status)
                    : new ApiResult<T>(value, null, status);
            }

            ApiError? error = null;
            try
            {
                error = await response.Content.ReadFromJsonAsync<ApiError>(Json);
            }
            catch (JsonException)
            {
                // No body (401, 404 and the like).
            }
            return new ApiResult<T>(default, error ?? DefaultError(status), status);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            return new ApiResult<T>(default, new ApiError(Unreachable, "Hesap sunucusuna ulaşılamadı."), 0);
        }
        catch (JsonException)
        {
            return new ApiResult<T>(default, new ApiError(Unexpected, "Sunucudan anlaşılmayan bir cevap geldi."), 0);
        }
    }

    private static ApiError DefaultError(int status) => status switch
    {
        401 => new ApiError("unauthorized", "Oturumun sona erdi, yeniden giriş yap."),
        429 => new ApiError(ApiErrorCodes.TooManyRequests, "Çok fazla deneme yapıldı, biraz bekle."),
        _ => new ApiError(Unexpected, $"Sunucu hatası ({status})."),
    };
}
