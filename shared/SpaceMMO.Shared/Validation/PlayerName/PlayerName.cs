using SpaceMMO.Shared.Net;

namespace SpaceMMO.Shared.Validation;

public static class PlayerName
{
    /// <summary>
    /// A name is 3-16 characters of letters, digits, '_' or '-' after trimming. The client uses this for instant
    /// feedback; the server's check is the one that counts.
    /// </summary>
    public static bool IsValid(string? name)
    {
        if (name is null) return false;
        if (name.Length < NetConfig.MinPlayerNameLength || name.Length > NetConfig.MaxPlayerNameLength) return false;
        foreach (var c in name)
            if (!char.IsLetterOrDigit(c) && c != '_' && c != '-')
                return false;
        return true;
    }
}
