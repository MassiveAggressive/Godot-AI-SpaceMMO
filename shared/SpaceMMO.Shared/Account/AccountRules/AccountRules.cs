namespace SpaceMMO.Shared.Account;

/// <summary>
/// Rules for usernames and passwords. The client checks them for instant feedback; the API's check is the one that
/// counts. Usernames are compared case-insensitively.
/// </summary>
public static class AccountRules
{
    public const int MinUsernameLength = 3;
    public const int MaxUsernameLength = 20;
    public const int MinPasswordLength = 8;
    public const int MaxPasswordLength = 128;

    /// <summary>3-20 ASCII letters, digits, '_' or '-'.</summary>
    public static bool IsValidUsername(string? username)
    {
        if (username is null || username.Length < MinUsernameLength || username.Length > MaxUsernameLength)
            return false;
        foreach (var c in username)
            if (!char.IsAsciiLetterOrDigit(c) && c != '_' && c != '-')
                return false;
        return true;
    }

    public static bool IsValidPassword(string? password) =>
        password is not null && password.Length >= MinPasswordLength && password.Length <= MaxPasswordLength;

    /// <summary>The form names are stored and compared in.</summary>
    public static string Normalize(string name) => name.Trim().ToLowerInvariant();
}
