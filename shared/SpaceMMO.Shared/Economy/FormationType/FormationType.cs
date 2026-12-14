namespace SpaceMMO.Shared.Economy;

/// <summary>How the drones are laid out around the ship (a look only). Values are part of the protocol and saved.</summary>
public enum FormationType : byte
{
    /// <summary>The formation every pilot has: a diamond behind the ship and a group on each side.</summary>
    Default = 0,
    Ring = 1,
    Arrow = 2,
    Star = 3,
    DoubleArrow = 4,
    Pincer = 5,
    Diamond = 6,
    Wedge = 7,
    Moth = 8,
    Crab = 9,
    Heart = 10,
    Wall = 11,
    Lance = 12,
    /// <summary>Removed from the shop; kept so the value is never reused. Hangars that bought it drop it on load.</summary>
    Bat = 13,
}
