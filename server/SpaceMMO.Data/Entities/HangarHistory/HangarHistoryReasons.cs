namespace SpaceMMO.Data;

/// <summary>Values of <see cref="HangarHistory.Reason"/>.</summary>
public static class HangarHistoryReasons
{
    /// <summary>The hangar before a save that changed what the pilot owns.</summary>
    public const string Save = "save";
    /// <summary>The hangar as saved, when loading it dropped data this server does not know.</summary>
    public const string LoadLoss = "load_loss";
    /// <summary>The hangar before an earlier copy was put back over it.</summary>
    public const string Restore = "restore";
    /// <summary>The hangar of an old save format, before the pilot started over with the starter kit.</summary>
    public const string Reset = "reset";
}
