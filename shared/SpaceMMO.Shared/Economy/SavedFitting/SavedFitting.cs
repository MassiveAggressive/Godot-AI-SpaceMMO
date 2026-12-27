using LiteNetLib.Utils;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// A fitting the pilot named and kept: what is on a ship of a model, its drones and its pet, by model and not by the very things, so it can be
/// put on any ship of that model at any base (<see cref="SavedFittingRules"/>). It owns nothing.
/// </summary>
public sealed class SavedFitting
{
    /// <summary>From the same counter as item ids (0: one not kept yet).</summary>
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public ShipType Ship { get; set; }
    /// <summary>In the ship's own slots, in the order they are fitted (<see cref="ItemFit.Order"/>).</summary>
    public List<ItemType> Weapons { get; set; } = [];
    public List<FittedDrone> Drones { get; set; } = [];
    public bool Pet { get; set; }
    public List<ItemType> PetLasers { get; set; } = [];
    public List<PetModule> Modules { get; set; } = [];

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(Id);
        writer.Put(Name);
        writer.Put((byte)Ship);
        PutItems(writer, Weapons);
        writer.Put((byte)Drones.Count);
        foreach (var drone in Drones)
        {
            writer.Put((byte)drone.Type);
            PutItems(writer, drone.Lasers);
        }
        writer.Put(Pet);
        PutItems(writer, PetLasers);
        writer.Put((byte)Modules.Count);
        foreach (var module in Modules) writer.Put((byte)module);
    }

    public static SavedFitting Read(NetDataReader reader)
    {
        var fitting = new SavedFitting
        {
            Id = reader.GetInt(),
            Name = reader.GetString(SavedFittingRules.MaxNameLength * 2),
            Ship = (ShipType)reader.GetByte(),
            Weapons = GetItems(reader),
        };
        int drones = reader.GetByte();
        for (var i = 0; i < drones; i++) fitting.Drones.Add(new FittedDrone { Type = (DroneType)reader.GetByte(), Lasers = GetItems(reader) });
        fitting.Pet = reader.GetBool();
        fitting.PetLasers = GetItems(reader);
        int modules = reader.GetByte();
        for (var i = 0; i < modules; i++) fitting.Modules.Add((PetModule)reader.GetByte());
        return fitting;
    }

    private static void PutItems(NetDataWriter writer, List<ItemType> items)
    {
        writer.Put((byte)items.Count);
        foreach (var item in items) writer.Put((byte)item);
    }

    private static List<ItemType> GetItems(NetDataReader reader)
    {
        int count = reader.GetByte();
        var items = new List<ItemType>(count);
        for (var i = 0; i < count; i++) items.Add((ItemType)reader.GetByte());
        return items;
    }
}
