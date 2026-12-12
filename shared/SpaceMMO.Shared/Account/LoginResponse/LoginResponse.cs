namespace SpaceMMO.Shared.Account;

/// <summary>
/// Answer to a login. <see cref="SessionToken"/> authorizes further API calls (as a Bearer token) until
/// <see cref="ExpiresAt"/>; <see cref="Pilot"/> is null until the account has created one.
/// </summary>
public sealed record LoginResponse(string SessionToken, DateTimeOffset ExpiresAt, PilotInfo? Pilot);
