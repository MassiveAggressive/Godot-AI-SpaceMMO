namespace SpaceMMO.Shared.Economy;

/// <summary>A drone a pilot owns. <see cref="Id"/> comes from the same counter as item ids.</summary>
public sealed class OwnedDrone
{
    public int Id { get; set; }
    public DroneType Type { get; set; }
    /// <summary>Upgrade level, 0..<see cref="HangarRules.MaxLevel"/>: strengthens what the drone carries.</summary>
    public int Level { get; set; }
}
