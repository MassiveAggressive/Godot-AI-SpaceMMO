namespace SpaceMMO.Shared.Economy;

/// <summary>
/// An ammunition type. Laser ammunition: shots do <see cref="DamageMultiplier"/> times the damage, and each shot
/// uses one round per equipped laser. Rockets of the rocket launcher and of the multi rocket launcher
/// (<see cref="Kind"/>): each one does <see cref="Damage"/> (raised by the launcher's level). Mines, laid by the mine
/// layer: when one goes off, every ship within <see cref="Radius"/> takes <see cref="Damage"/> (raised by the layer's
/// level) or is slowed by <see cref="SlowPercent"/> for <see cref="EffectMs"/>. Rounds cost
/// <see cref="PricePerRound"/>; none is free.
/// </summary>
public sealed record AmmoStats(
    string Name,
    string Key,
    float DamageMultiplier,
    long PricePerRound,
    AmmoKind Kind = AmmoKind.Laser,
    int Damage = 0,
    float Radius = 0f,
    int SlowPercent = 0,
    int EffectMs = 0)
{
    public bool IsLaser => Kind == AmmoKind.Laser;

    /// <summary>Rockets of the rocket launcher.</summary>
    public bool IsRocket => Kind == AmmoKind.Rocket;

    /// <summary>Rockets of the multi rocket launcher.</summary>
    public bool IsSalvo => Kind == AmmoKind.Salvo;

    public bool IsMine => Kind == AmmoKind.Mine;
}
