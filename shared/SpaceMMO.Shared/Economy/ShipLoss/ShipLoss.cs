using LiteNetLib.Utils;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// What went with a destroyed ship: the ship, what was fitted to it, its drones and its pet, the drones that flew and the
/// pet. Kept in the hangar (<see cref="HangarState.Losses"/>) so it can all be bought again in one go
/// (<see cref="HangarRules.Rebuy"/>), each item back in its old place, at shop prices: half of it may
/// still be in the wreck (<see cref="Wreckage"/>). What the hold carried is not listed.
/// </summary>
public sealed class ShipLoss
{
    /// <summary>From the same counter as item ids: a later loss has a higher one.</summary>
    public int Id { get; set; }
    /// <summary>The ship lost: bought again it is the same one, with its places on items that stayed.</summary>
    public ShipId Ship { get; set; }
    public ShipType Type { get; set; }
    /// <summary>All the drones put with the ship, by id; those that flew are lost (<see cref="Drones"/>), the others stayed.</summary>
    public List<int> ShipDrones { get; set; } = null!;
    /// <summary>The items with their ids and places, on other ships too.</summary>
    public List<OwnedItem> Items { get; set; } = [];
    public List<OwnedDrone> Drones { get; set; } = [];
    /// <summary>The pet with its modules (its hold empty), or null.</summary>
    public OwnedPet? Pet { get; set; }
    /// <summary>What the insurance paid (Eter only for losses from when it paid what was on the ship too).</summary>
    public long InsuredCredits { get; set; }
    public long InsuredEter { get; set; }

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(Id);
        writer.Put(Ship.Value);
        writer.Put((byte)Type);
        writer.Put((byte)ShipDrones.Count);
        foreach (var drone in ShipDrones) writer.Put(drone);
        writer.Put((ushort)Items.Count);
        foreach (var item in Items) HangarState.PutItem(writer, item);
        HangarState.PutDrones(writer, Drones);
        writer.Put(Pet is not null);
        if (Pet is not null) HangarState.PutPet(writer, Pet);
        writer.Put(InsuredCredits);
        writer.Put(InsuredEter);
    }

    public static ShipLoss Read(NetDataReader reader)
    {
        var loss = new ShipLoss { Id = reader.GetInt(), Ship = new ShipId(reader.GetInt()), Type = (ShipType)reader.GetByte(), ShipDrones = [] };
        int with = reader.GetByte();
        for (var i = 0; i < with; i++) loss.ShipDrones.Add(reader.GetInt());
        int items = reader.GetUShort();
        for (var i = 0; i < items; i++) loss.Items.Add(HangarState.GetItem(reader));
        loss.Drones = HangarState.GetDrones(reader);
        loss.Pet = reader.GetBool() ? HangarState.GetPet(reader) : null;
        loss.InsuredCredits = reader.GetLong();
        loss.InsuredEter = reader.GetLong();
        return loss;
    }
}
