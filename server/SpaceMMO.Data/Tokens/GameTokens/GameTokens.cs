using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace SpaceMMO.Data;

/// <summary>
/// Signs and checks the two kinds of token (HMAC-SHA256 JWTs):
/// <list type="bullet">
/// <item><b>Session token</b> (12 hours, audience <see cref="ApiAudience"/>): returned by login, authorizes API calls.</item>
/// <item><b>Game ticket</b> (60 seconds, audience <see cref="ZoneAudience"/>): shown to a zone server in Hello. The zone
/// server checks it on its own, without asking the API, and accepts each ticket only once.</item>
/// </list>
/// </summary>
public sealed class GameTokens
{
    public const string Issuer = "spacemmo-account";
    public const string ApiAudience = "spacemmo-api";
    public const string ZoneAudience = "spacemmo-zone";
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(12);
    public static readonly TimeSpan TicketLifetime = TimeSpan.FromSeconds(60);

    private const string PilotIdClaim = "pid";
    private const string PilotNameClaim = "pname";
    private const string HullClaim = "hull";
    private const string ShieldClaim = "shield";
    private const string HandoverClaim = "handover";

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
    public string CreateTicket(long accountId, long pilotId, string pilotName, DateTimeOffset? now = null,
        (int Hull, int Shield)? health = null, bool handover = false)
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
            hull, shield, token.TryGetPayloadValue<string>(HandoverClaim, out var handover) && handover == "1");
    }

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
