namespace SpaceMMO.Shared.Social;

/// <summary>Where a chat message goes. Values are part of the protocol.</summary>
public enum ChatChannel : byte
{
    /// <summary>Everyone online, on every server.</summary>
    Global = 1,
    /// <summary>Everyone on the sender's map.</summary>
    Map = 2,
    Group = 3,
    Clan = 4,
    /// <summary>One pilot, by name (whisper).</summary>
    Private = 5,
    /// <summary>From the game itself (someone joined the group, ...). Never sent by clients.</summary>
    System = 6,
}
