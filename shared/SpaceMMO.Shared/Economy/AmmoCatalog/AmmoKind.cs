namespace SpaceMMO.Shared.Economy;

/// <summary>What uses an ammunition type: the lasers, the rocket launcher, the multi rocket launcher or the mine layer.</summary>
public enum AmmoKind : byte
{
    Laser = 1,
    Rocket = 2,
    /// <summary>Rockets of the multi rocket launcher (its own kind: the rocket launcher does not fire them).</summary>
    Salvo = 3,
    Mine = 4,
}
