namespace SpaceMMO.Shared.Economy;

/// <summary>
/// An ammunition type. Laser ammunition: shots do <see cref="DamageMultiplier"/> times the damage, and each shot
/// uses one round per equipped laser. Rockets: each one does <see cref="Damage"/> (raised by its
/// launcher's level). Rounds cost <see cref="PricePerRound"/>; none is free.
/// </summary>
public sealed record AmmoStats(
    string Name,
    string Key,
    float DamageMultiplier,
    long PricePerRound,
    AmmoKind Kind = AmmoKind.Laser,
    int Damage = 0)
{
    public bool IsLaser => Kind == AmmoKind.Laser;

    public bool IsRocket => Kind == AmmoKind.Rocket;
}
