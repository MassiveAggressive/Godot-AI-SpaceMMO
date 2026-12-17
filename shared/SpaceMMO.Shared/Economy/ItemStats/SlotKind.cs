namespace SpaceMMO.Shared.Economy;

/// <summary>The kinds of slots a ship has; each item fits one kind (<see cref="ItemStats.Slot"/>).</summary>
public enum SlotKind : byte
{
    Laser = 1,
    Generator = 2,
    RocketLauncher = 3,
    MultiLauncher = 4,
    MineLayer = 5,
    Extra = 6,
}
