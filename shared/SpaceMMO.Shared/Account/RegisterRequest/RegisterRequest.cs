namespace SpaceMMO.Shared.Account;

/// <summary><c>POST /auth/register</c></summary>
public sealed record RegisterRequest(string Username, string Password);
