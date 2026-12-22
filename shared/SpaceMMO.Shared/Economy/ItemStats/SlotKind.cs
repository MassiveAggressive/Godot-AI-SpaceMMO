namespace SpaceMMO.Shared.Economy;

/// <summary>The kinds of slots a ship has; each item fits one kind (<see cref="ItemStats.Slot"/>).</summary>
public enum SlotKind : byte
{
    Laser = 1,
    // 2 and 6 were generators and extras: gone, never reused.
    RocketLauncher = 3,
    MultiLauncher = 4,
    MineLayer = 5,
}
