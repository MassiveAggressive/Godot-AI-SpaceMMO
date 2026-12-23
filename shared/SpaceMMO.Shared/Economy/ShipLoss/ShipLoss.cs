using LiteNetLib.Utils;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// What went with a destroyed ship: the ship, what was fitted to it, its drones and its pet, the drones that flew and the
/// pet. Kept in the hangar (<see cref="HangarState.Losses"/>) so it can all be bought again in one go
/// (<see cref="HangarRules.Rebuy"/>), each item back in its old place. What the hold carried is not listed: it is gone.
/// </summary>
public sealed class ShipLoss
{
    /// <summary>From the same counter as item ids: a later loss has a higher one.</summary>
    public int Id { get; set; }
    public ShipType Ship { get; set; }
    /// <summary>The items with their ids and places, on other ships too.</summary>
    public List<OwnedItem> Items { get; set; } = [];
    public List<OwnedDrone> Drones { get; set; } = [];
    /// <summary>The pet with its modules (its hold empty), or null.</summary>
    public OwnedPet? Pet { get; set; }
    /// <summary>What the insurance paid.</summary>
    public long InsuredCredits { get; set; }
    public long InsuredEter { get; set; }

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(Id);
        writer.Put((byte)Ship);
        writer.Put((ushort)Items.Count);
        foreach (var item in Items) HangarState.PutItem(writer, item);
        HangarState.PutDrones(writer, Drones);
        HangarState.PutPet(writer, Pet);
        writer.Put(InsuredCredits);
        writer.Put(InsuredEter);
    }

    public static ShipLoss Read(NetDataReader reader)
    {
        var loss = new ShipLoss { Id = reader.GetInt(), Ship = (ShipType)reader.GetByte() };
        int items = reader.GetUShort();
        for (var i = 0; i < items; i++) loss.Items.Add(HangarState.GetItem(reader));
        loss.Drones = HangarState.GetDrones(reader);
        loss.Pet = HangarState.GetPet(reader);
        loss.InsuredCredits = reader.GetLong();
        loss.InsuredEter = reader.GetLong();
        return loss;
    }
}
