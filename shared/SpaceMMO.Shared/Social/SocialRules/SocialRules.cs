namespace SpaceMMO.Shared.Social;

/// <summary>
/// Limits and name rules of chat, groups, clans and friends. The client uses them for instant feedback; the zone
/// server checks every command with the same code.
/// </summary>
public static class SocialRules
{
    public const int MaxChatLength = 200;
    public const int MaxGroupSize = 6;
    public const int MaxClanSize = 50;
    public const int MaxFriends = 50;
    public const int MinClanNameLength = 3;
    public const int MaxClanNameLength = 20;
    public const int MinClanTagLength = 2;
    public const int MaxClanTagLength = 4;

    /// <summary>How long an invitation can be accepted.</summary>
    public const int InviteLifetimeMs = 60_000;

    /// <summary>At most <see cref="ChatBurst"/> messages in <see cref="ChatBurstWindowMs"/>...</summary>
    public const int ChatBurst = 5;
    public const int ChatBurstWindowMs = 5000;
    /// <summary>...and global chat at most once in this long.</summary>
    public const int GlobalChatIntervalMs = 3000;

    /// <summary>
    /// The message as it will be sent: control characters removed, whitespace trimmed, cut to
    /// <see cref="MaxChatLength"/>. Empty means there is nothing to send.
    /// </summary>
    public static string CleanChat(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var chars = new System.Text.StringBuilder(Math.Min(text.Length, MaxChatLength));
        foreach (var c in text)
        {
            if (char.IsControl(c)) continue;
            chars.Append(c);
        }
        var clean = chars.ToString().Trim();
        return clean.Length > MaxChatLength ? clean[..MaxChatLength] : clean;
    }

    /// <summary>3-20 characters: letters, digits, single spaces, '-' or '_'; no space at either end.</summary>
    public static bool IsValidClanName(string? name)
    {
        if (name is null || name.Length < MinClanNameLength || name.Length > MaxClanNameLength) return false;
        if (name[0] == ' ' || name[^1] == ' ' || name.Contains("  ")) return false;
        foreach (var c in name)
            if (!char.IsLetterOrDigit(c) && c != ' ' && c != '-' && c != '_')
                return false;
        return true;
    }

    /// <summary>2-4 upper-case Latin letters or digits.</summary>
    public static bool IsValidClanTag(string? tag)
    {
        if (tag is null || tag.Length < MinClanTagLength || tag.Length > MaxClanTagLength) return false;
        foreach (var c in tag)
            if (c is not (>= 'A' and <= 'Z') and not (>= '0' and <= '9'))
                return false;
        return true;
    }

    /// <summary>Lower-case form used to keep clan names unique regardless of case.</summary>
    public static string Normalize(string name) => name.Trim().ToLowerInvariant();
}
