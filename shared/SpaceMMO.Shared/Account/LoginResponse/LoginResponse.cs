namespace SpaceMMO.Shared.Account;

/// <summary>
/// Answer to a login. <see cref="SessionToken"/> authorizes further API calls (as a Bearer token) until
/// <see cref="ExpiresAt"/>; <see cref="Pilot"/> is null until the account has created one.
/// <see cref="RememberToken"/> is set when the login asked to be remembered (and on every resume): the device keeps
/// it and shows it to <c>POST /auth/resume</c> instead of the password. Each resume hands out a fresh one.
/// </summary>
public sealed record LoginResponse(string SessionToken, DateTimeOffset ExpiresAt, PilotInfo? Pilot,
    string? RememberToken = null, string Username = "");
