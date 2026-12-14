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
/// <para>
/// Remembered login: a login that asks to be remembered gets a remember token, kept in <c>user://account.cfg</c>
/// with the username (never the password). <see cref="Resume"/> logs in with it; every resume replaces it with a
/// fresh one, so it lasts as long as the game is played at least once a month. When the session token runs out
/// (12 hours) the next ticket request resumes on its own. Development logins (<c>--name</c>) never touch it.
/// </para>
/// <para>Command line (after <c>--</c>): <c>--api=http://host:port</c>.</para>
/// </summary>
[GlobalClass]
public partial class AccountClient : Node
{
    /// <summary>Client-side error codes, next to the API's <see cref="ApiErrorCodes"/>.</summary>
    public const string Unreachable = "unreachable";
    public const string Unexpected = "unexpected";

    private const string SavedPath = "user://account.cfg";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static AccountClient Instance { get; private set; } = null!;

    public string? SessionToken { get; private set; }
    public string Username { get; private set; } = "";
    /// <summary>The account's pilot, or null if it has none yet.</summary>
    public PilotInfo? Pilot { get; private set; }
    public bool IsLoggedIn => SessionToken is not null;

    /// <summary>The username last logged in on this device (filled into the login form).</summary>
    public string SavedUsername { get; private set; } = "";

    /// <summary>Whether this device can log in without the password (see <see cref="Resume"/>).</summary>
    public bool HasRememberedLogin => _rememberToken.Length > 0;

    private HttpClient _http = null!;
    private string _rememberToken = "";

    public override void _EnterTree() => Instance = this;

    public override void _Ready()
    {
        var url = CommandLine.Value("api") ?? NetConfig.DefaultAccountApiUrl;
        _http = new HttpClient { BaseAddress = new Uri(url), Timeout = TimeSpan.FromSeconds(10) };
        var saved = new ConfigFile();
        if (saved.Load(SavedPath) == Error.Ok)
        {
            SavedUsername = (string)saved.GetValue("account", "username", "");
            _rememberToken = (string)saved.GetValue("account", "remember_token", "");
        }
    }

    public override void _ExitTree() => _http.Dispose();

    public async Task<ApiResult<bool>> Register(string username, string password)
    {
        var result = await Call<bool>(HttpMethod.Post, "/auth/register", new RegisterRequest(username, password));
        return result.Ok ? result with { Value = true } : result;
    }

    /// <param name="remember">Keep a remember token on this device, so later logins need no password.</param>
    public async Task<ApiResult<LoginResponse>> Login(string username, string password, bool remember = false)
    {
        var result = await Call<LoginResponse>(HttpMethod.Post, "/auth/login",
            new LoginRequest(username, password, remember));
        if (result.Value is { } login)
        {
            SessionToken = login.SessionToken;
            Username = username;
            Pilot = login.Pilot;
        }
        return result;
    }

    /// <summary>
    /// Login from the login form: like <see cref="Login"/>, and the device remembers the username and, with
    /// <paramref name="remember"/>, the login (otherwise it forgets an earlier one).
    /// </summary>
    public async Task<ApiResult<LoginResponse>> LoginAndSave(string username, string password, bool remember)
    {
        var result = await Login(username, password, remember);
        if (result.Value is { } login) Save(username, remember ? login.RememberToken ?? "" : "");
        return result;
    }

    /// <summary>
    /// Logs in with the remembered token instead of the password. A token the API refuses (expired, or the password
    /// changed) is forgotten; an unreachable API keeps it for the next try.
    /// </summary>
    public async Task<ApiResult<LoginResponse>> Resume()
    {
        if (!HasRememberedLogin)
            return new ApiResult<LoginResponse>(default,
                new ApiError(ApiErrorCodes.RememberInvalid, "Bu cihazda kayıtlı giriş yok."), 0);
        var result = await Call<LoginResponse>(HttpMethod.Post, "/auth/resume", new ResumeRequest(_rememberToken),
            authorize: false);
        if (result.Value is { } login)
        {
            SessionToken = login.SessionToken;
            Username = login.Username.Length > 0 ? login.Username : SavedUsername;
            Pilot = login.Pilot;
            Save(Username, login.RememberToken ?? "");
        }
        else if (result.Status is 401 or 403)
            Save(SavedUsername, "");
        return result;
    }

    /// <summary>Forgets the remembered login (the username stays for the form).</summary>
    public void ForgetLogin() => Save(SavedUsername, "");

    private void Save(string username, string rememberToken)
    {
        SavedUsername = username;
        _rememberToken = rememberToken;
        var saved = new ConfigFile();
        saved.Load(SavedPath);
        saved.SetValue("account", "username", username);
        saved.SetValue("account", "remember_token", rememberToken);
        var error = saved.Save(SavedPath);
        if (error != Error.Ok) GD.PushWarning($"[AccountClient] Could not save {SavedPath}: {error}");
    }

    public async Task<ApiResult<PilotInfo>> CreatePilot(string name, Faction faction)
    {
        var result = await Call<PilotInfo>(HttpMethod.Post, "/pilot", new CreatePilotRequest(name, faction));
        if (result.Value is { } pilot) Pilot = pilot;
        return result;
    }

    /// <summary>
    /// A one-time ticket for joining the zone server; it expires within a minute. If the session ran out and the
    /// login is remembered, logs in again with it first.
    /// </summary>
    public async Task<ApiResult<TicketResponse>> GetTicket()
    {
        var result = await Call<TicketResponse>(HttpMethod.Post, "/game/ticket", null);
        if (result.Status != 401 || !HasRememberedLogin || !IsLoggedIn) return result;
        var resumed = await Resume();
        if (!resumed.Ok) return result;
        GD.Print("[AccountClient] The session ran out; logged in again with the remembered login.");
        return await Call<TicketResponse>(HttpMethod.Post, "/game/ticket", null);
    }

    /// <summary>Checks the password with the API for a token that unlocks selling on the zone server.</summary>
    public Task<ApiResult<SellUnlockResponse>> SellUnlock(string password) =>
        Call<SellUnlockResponse>(HttpMethod.Post, "/game/sell-unlock", new SellUnlockRequest(password));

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

    private async Task<ApiResult<T>> Call<T>(HttpMethod method, string path, object? body, bool authorize = true)
    {
        try
        {
            using var request = new HttpRequestMessage(method, path);
            if (body is not null) request.Content = JsonContent.Create(body, body.GetType(), options: Json);
            if (authorize && SessionToken is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", SessionToken);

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
