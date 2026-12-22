namespace SpaceMMO.Shared.Economy;

/// <summary>What uses an ammunition type: the lasers or the rocket launchers.</summary>
public enum AmmoKind : byte
{
    Laser = 1,
    Rocket = 2,
    // 3 and 4 were salvo rockets and mines: gone, never reused.
}
