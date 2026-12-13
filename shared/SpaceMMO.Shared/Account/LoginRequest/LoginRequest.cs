namespace SpaceMMO.Shared.Account;

/// <summary>
/// <c>POST /auth/login</c>. With <see cref="Remember"/> the answer also carries a remember token, so the device can
/// log in again later without the password (<c>POST /auth/resume</c>).
/// </summary>
public sealed record LoginRequest(string Username, string Password, bool Remember = false);
