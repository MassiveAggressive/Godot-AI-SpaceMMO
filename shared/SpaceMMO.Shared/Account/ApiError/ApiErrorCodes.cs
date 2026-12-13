namespace SpaceMMO.Shared.Account;

/// <summary>Values of <see cref="ApiError.Code"/>.</summary>
public static class ApiErrorCodes
{
    public const string InvalidUsername = "invalid_username";
    public const string InvalidPassword = "invalid_password";
    public const string UsernameTaken = "username_taken";
    public const string InvalidCredentials = "invalid_credentials";
    /// <summary>The remember token expired or no longer fits the account; log in with the password.</summary>
    public const string RememberInvalid = "remember_invalid";
    public const string Banned = "banned";
    public const string InvalidPilotName = "invalid_pilot_name";
    public const string InvalidFaction = "invalid_faction";
    public const string PilotNameTaken = "pilot_name_taken";
    public const string PilotExists = "pilot_exists";
    public const string NoPilot = "no_pilot";
    public const string TooManyRequests = "too_many_requests";
    /// <summary>No running zone server hosts the pilot's map right now; worth retrying in a few seconds.</summary>
    public const string MapOffline = "map_offline";
}
