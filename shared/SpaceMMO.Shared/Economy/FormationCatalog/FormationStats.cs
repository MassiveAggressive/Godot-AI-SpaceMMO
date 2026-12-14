namespace SpaceMMO.Shared.Economy;

/// <summary>
/// A drone formation the shop sells: its name, price and the places of up to ten drones, in metres from the ship's
/// centre (X to the right, Y forward) for a ship of 4.5 m radius. Empty places: the default formation, which the
/// client lays out itself.
/// </summary>
public sealed record FormationStats(string Name, long Price, Currency Currency, (float X, float Y)[] Places);
