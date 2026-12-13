namespace SpaceMMO.Shared.Economy;

/// <summary>
/// An ammunition type. Laser ammunition: shots do <see cref="DamageMultiplier"/> times the damage, and each shot
/// uses one round per equipped laser. Rockets (<see cref="Kind"/>): each one does <see cref="Damage"/> (raised by
/// the launcher's level). Rounds cost <see cref="PricePerRound"/>; 0 means free and unlimited.
/// </summary>
public sealed record AmmoStats(
    string Name,
    string Key,
    float DamageMultiplier,
    long PricePerRound,
    AmmoKind Kind = AmmoKind.Laser,
    int Damage = 0)
{
    public bool IsUnlimited => PricePerRound == 0;

    public bool IsRocket => Kind == AmmoKind.Rocket;
}
