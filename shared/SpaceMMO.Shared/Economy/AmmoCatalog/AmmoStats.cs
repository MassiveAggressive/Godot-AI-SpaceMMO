namespace SpaceMMO.Shared.Economy;

/// <summary>
/// An ammunition type: shots do <see cref="DamageMultiplier"/> times the damage, and each shot uses one round per
/// equipped laser. Rounds cost <see cref="PricePerRound"/>; 0 means free and unlimited.
/// </summary>
public sealed record AmmoStats(string Name, string Key, float DamageMultiplier, long PricePerRound)
{
    public bool IsUnlimited => PricePerRound == 0;
}
