namespace SpaceMMO.Shared.Protocol;

/// <summary>How far a pilot's warp is. Part of the protocol: never renumber.</summary>
public enum WarpPhase : byte
{
    /// <summary>No warp, or it was called off.</summary>
    None = 0,
    /// <summary>The ship gets ready; it still flies on its map.</summary>
    Preparing = 1,
    // 2 was the way between the maps (gone: a ship that is ready is there at once).
}
