namespace SpaceMMO.Shared.Account;

/// <summary><c>POST /auth/resume</c>: logs in with a remember token from an earlier login instead of the password.</summary>
public sealed record ResumeRequest(string RememberToken);
