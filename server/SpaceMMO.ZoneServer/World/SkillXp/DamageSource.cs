namespace SpaceMMO.ZoneServer;

/// <summary>What did damage (each teaches another skill).</summary>
public enum DamageSource : byte
{
    Laser,
    Rocket,
    /// <summary>A pet that flew into its target.</summary>
    Kamikaze,
}
