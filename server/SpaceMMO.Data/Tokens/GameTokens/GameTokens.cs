using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace SpaceMMO.Data;

/// <summary>
/// Signs and checks the four kinds of token (HMAC-SHA256 JWTs):
/// <list type="bullet">
/// <item><b>Session token</b> (12 hours, audience <see cref="ApiAudience"/>): returned by login, authorizes API calls.</item>
/// <item><b>Game ticket</b> (60 seconds, audience <see cref="ZoneAudience"/>): shown to a zone server in Hello. The zone
/// server checks it on its own, without asking the API, and accepts each ticket only once.</item>
/// <item><b>Remember token</b> (30 days, audience <see cref="RememberAudience"/>): returned by a login that asked to
/// be remembered; the device logs in with it instead of the password. It carries a stamp of the account's password
/// hash (<see cref="RememberStamp"/>), so a new password makes every remembered device log in again.</item>
/// <item><b>Sell unlock</b> (60 seconds, audience <see cref="SellAudience"/>): the API gives it for the account's
/// password; a zone server takes it to unlock selling for the session.</item>
/// </list>
/// </summary>
public sealed class GameTokens
{
    public const string Issuer = "spacemmo-account";
    public const string ApiAudience = "spacemmo-api";
    public const string ZoneAudience = "spacemmo-zone";
    public const string RememberAudience = "spacemmo-remember";
    public const string SellAudience = "spacemmo-sell";
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(12);
    public static readonly TimeSpan TicketLifetime = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan RememberLifetime = TimeSpan.FromDays(30);

    private const string PilotIdClaim = "pid";
    private const string PilotNameClaim = "pname";
    private const string HullClaim = "hull";
    private const string ShieldClaim = "shield";
    private const string HandoverClaim = "handover";
    private const string StampClaim = "stamp";
    private const string SellClaim = "sell";

    private readonly JsonWebTokenHandler _handler = new();
    private readonly SigningCredentials _credentials;

    public GameTokens(byte[] key)
    {
        if (key.Length < 32) throw new ArgumentException("The signing key must be at least 256 bits.", nameof(key));
        Key = new SymmetricSecurityKey(key);
        _credentials = new SigningCredentials(Key, SecurityAlgorithms.HmacSha256);
    }

    public SymmetricSecurityKey Key { get; }

    public (string Token, DateTimeOffset ExpiresAt) CreateSession(long accountId, DateTimeOffset? now = null)
    {
        var issued = now ?? DateTimeOffset.UtcNow;
        var expires = issued + SessionLifetime;
        var token = Create(ApiAudience, issued, expires, new Dictionary<string, object>
        {
            [JwtRegisteredClaimNames.Sub] = accountId.ToString(),
        });
        return (token, expires);
    }

    /// <param name="health">Hull and shield to arrive with: set by a zone server handing a player over.</param>
    /// <param name="handover">Issued by a zone server handing the player over (it stays in its group).</param>
    /// <param name="sellUnlocked">The session unlocked selling (handover only): it stays unlocked on the next server.</param>
    public string CreateTicket(long accountId, long pilotId, string pilotName, DateTimeOffset? now = null,
        (int Hull, int Shield)? health = null, bool handover = false, bool sellUnlocked = false)
    {
        var issued = now ?? DateTimeOffset.UtcNow;
        var claims = new Dictionary<string, object>
        {
            [JwtRegisteredClaimNames.Sub] = accountId.ToString(),
            [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString("N"),
            [PilotIdClaim] = pilotId.ToString(),
            [PilotNameClaim] = pilotName,
        };
        if (health is var (hull, shield))
        {
            claims[HullClaim] = hull.ToString();
            claims[ShieldClaim] = shield.ToString();
        }
        if (handover) claims[HandoverClaim] = "1";
        if (sellUnlocked) claims[SellClaim] = "1";
        return Create(ZoneAudience, issued, issued + TicketLifetime, claims);
    }

    /// <summary>Checks a game ticket's signature, issuer, audience and expiry. Null if anything is wrong.</summary>
    public GameTicket? ValidateTicket(string ticket)
    {
        if (string.IsNullOrEmpty(ticket)) return null;
        var result = _handler.ValidateTokenAsync(ticket, Parameters(ZoneAudience)).GetAwaiter().GetResult();
        if (!result.IsValid || result.SecurityToken is not JsonWebToken token) return null;

        if (!long.TryParse(token.Subject, out var accountId)
            || !token.TryGetPayloadValue<string>(PilotIdClaim, out var pilotText) || !long.TryParse(pilotText, out var pilotId)
            || !token.TryGetPayloadValue<string>(PilotNameClaim, out var pilotName)
            || string.IsNullOrEmpty(token.Id))
            return null;

        int? hull = token.TryGetPayloadValue<string>(HullClaim, out var hullText) && int.TryParse(hullText, out var h) ? h : null;
        int? shield = token.TryGetPayloadValue<string>(ShieldClaim, out var shieldText) && int.TryParse(shieldText, out var s) ? s : null;
        return new GameTicket(accountId, pilotId, pilotName, token.Id, new DateTimeOffset(token.ValidTo, TimeSpan.Zero),
            hull, shield, token.TryGetPayloadValue<string>(HandoverClaim, out var handover) && handover == "1",
            token.TryGetPayloadValue<string>(SellClaim, out var sell) && sell == "1");
    }

    /// <summary>A sell unlock token for <paramref name="accountId"/> (after its password was checked).</summary>
    public string CreateSellUnlock(long accountId, DateTimeOffset? now = null)
    {
        var issued = now ?? DateTimeOffset.UtcNow;
        return Create(SellAudience, issued, issued + TicketLifetime, new Dictionary<string, object>
        {
            [JwtRegisteredClaimNames.Sub] = accountId.ToString(),
        });
    }

    /// <summary>The account of a valid sell unlock token; null if anything is wrong.</summary>
    public long? ValidateSellUnlock(string token)
    {
        if (string.IsNullOrEmpty(token)) return null;
        var result = _handler.ValidateTokenAsync(token, Parameters(SellAudience)).GetAwaiter().GetResult();
        return result.IsValid && result.SecurityToken is JsonWebToken jwt && long.TryParse(jwt.Subject, out var id)
            ? id
            : null;
    }

    /// <summary>A remember token for <paramref name="accountId"/>; <paramref name="stamp"/> is <see cref="RememberStamp"/>.</summary>
    public string CreateRemember(long accountId, string stamp, DateTimeOffset? now = null)
    {
        var issued = now ?? DateTimeOffset.UtcNow;
        return Create(RememberAudience, issued, issued + RememberLifetime, new Dictionary<string, object>
        {
            [JwtRegisteredClaimNames.Sub] = accountId.ToString(),
            [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString("N"),
            [StampClaim] = stamp,
        });
    }

    /// <summary>Checks a remember token's signature, issuer, audience and expiry. Null if anything is wrong.</summary>
    public (long AccountId, string Stamp)? ValidateRemember(string token)
    {
        if (string.IsNullOrEmpty(token)) return null;
        var result = _handler.ValidateTokenAsync(token, Parameters(RememberAudience)).GetAwaiter().GetResult();
        if (!result.IsValid || result.SecurityToken is not JsonWebToken jwt) return null;
        if (!long.TryParse(jwt.Subject, out var accountId) || !jwt.TryGetPayloadValue<string>(StampClaim, out var stamp))
            return null;
        return (accountId, stamp);
    }

    /// <summary>
    /// Short fingerprint of an account's password hash, put into its remember tokens: when the password changes,
    /// the tokens stop matching. The hash itself never leaves the server.
    /// </summary>
    public static string RememberStamp(string passwordHash) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(passwordHash)))[..16];

    /// <summary>Validation settings for session tokens (used by the API's Bearer authentication).</summary>
    public TokenValidationParameters SessionParameters() => Parameters(ApiAudience);

    /// <summary>The account id in a validated session token's claims.</summary>
    public static long? AccountId(ClaimsPrincipal user) =>
        long.TryParse(user.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var id) ? id : null;

    private string Create(string audience, DateTimeOffset issued, DateTimeOffset expires, Dictionary<string, object> claims) =>
        _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = audience,
            IssuedAt = issued.UtcDateTime,
            NotBefore = issued.UtcDateTime,
            Expires = expires.UtcDateTime,
            Claims = claims,
            SigningCredentials = _credentials,
        });

    private TokenValidationParameters Parameters(string audience) => new()
    {
        ValidIssuer = Issuer,
        ValidAudience = audience,
        IssuerSigningKey = Key,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ClockSkew = TimeSpan.FromSeconds(5),
    };
}
