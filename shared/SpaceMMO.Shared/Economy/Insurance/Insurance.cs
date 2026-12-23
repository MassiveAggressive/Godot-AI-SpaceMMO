using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// The insurance every pilot has, for free: a destroyed ship pays back part of what was lost with it at shop prices.
/// Small losses are covered best, so new pilots get back on their feet at once; of large ones about half has to be
/// earned again, a matter of minutes at the maps such a ship flies on (<c>ShipLossTests</c> watches over that). The hold's
/// contents and ammunition are not insured.
/// </summary>
public static class Insurance
{
    /// <summary>The first credits of a loss are covered at <see cref="BasicShare"/>, the rest and Eter at <see cref="Share"/>.</summary>
    public const long BasicCredits = 100_000;
    public const float BasicShare = 0.8f;
    /// <summary>No more than an item sells for, so losing a ship never pays better than selling what is on it.</summary>
    public const float Share = HangarRules.DroneSellShare;

    /// <summary>What a loss worth <paramref name="value"/> pays.</summary>
    public static Payment For(Payment value)
    {
        var basic = Math.Min(value.Credits, BasicCredits);
        return new Payment(
            Credits: (long)(basic * (double)BasicShare + (value.Credits - basic) * (double)Share),
            Eter: (long)(value.Eter * (double)Share));
    }

    /// <summary>What everything in <paramref name="loss"/> costs in the shop.</summary>
    public static Payment ValueOf(ShipLoss loss) =>
        Sum(ShipCatalog.Get(loss.Type).Price, loss.Items, loss.Drones, loss.Pet is { } pet ? PetPrice(pet) : 0);

    internal static long PetPrice(OwnedPet pet) => PetCatalog.Price + pet.Modules.Sum(PetCatalog.ModulePrice);

    internal static Payment Sum(long credits, IEnumerable<OwnedItem> items, IEnumerable<OwnedDrone> drones, long pet)
    {
        long eter = 0;
        credits += pet + drones.Sum(drone => DroneCatalog.Get(drone.Type).Price);
        foreach (var stats in items.Select(item => ItemCatalog.Get(item.Type)))
        {
            if (stats.Currency == Currency.Eter) eter += stats.Price;
            else credits += stats.Price;
        }
        return new Payment(Credits: credits, Eter: eter);
    }
}
