namespace SpaceMMO.Shared.Protocol;

/// <summary>What others see of a ship's warp (or passage through a portal).</summary>
public enum WarpSign : byte
{
    None = 0,
    /// <summary>It gets ready.</summary>
    Preparing = 1,
    /// <summary>It has just come out at the other end.</summary>
    Arriving = 2,
}
