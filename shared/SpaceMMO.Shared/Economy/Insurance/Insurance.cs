using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// The insurance every pilot has, for free: a destroyed ship pays back part of its own shop price. As in EVE it pays nothing for what
/// was on it or in its hold: about half of that is left in the wreck (<see cref="Wreckage"/>), so paying it too would make losing a ship
/// worth while.
/// </summary>
public static class Insurance
{
    /// <summary>The first credits of a ship's price are covered at <see cref="BasicShare"/>, the rest at <see cref="Share"/>.</summary>
    public const long BasicCredits = 100_000;
    public const float BasicShare = 0.8f;
    public const float Share = 0.5f;

    /// <summary>The credits a destroyed ship of this model pays.</summary>
    public static long For(ShipType ship)
    {
        var price = ShipCatalog.Get(ship).Price;
        var basic = Math.Min(price, BasicCredits);
        return (long)(basic * (double)BasicShare + (price - basic) * (double)Share);
    }
}
