namespace SpaceMMO.Shared.Economy;

/// <summary>The kinds of slots a ship has; each item fits one kind (<see cref="ItemStats.Slot"/>).</summary>
public enum SlotKind : byte
{
    // 1..6 were laser, generator, launcher, mine layer and extra slots: gone, never reused.
    /// <summary>Takes a laser or a rocket launcher, in any mix.</summary>
    Weapon = 7,
}
