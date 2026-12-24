namespace SpaceMMO.Shared.Protocol;

/// <summary>One rocket launcher (by item id) and when it is loaded (server time).</summary>
public readonly record struct LauncherLoad(int ItemId, long ReadyMs);
