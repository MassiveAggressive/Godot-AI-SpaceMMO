using System.Text.Json.Serialization;
using LiteNetLib.Utils;
using SpaceMMO.Shared.Industry;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// The goods kept by number in one place, a ship's hold or the pilot's inventory at a station: raw materials, ammunition, pet modules
/// that are in no pet, and the refinery's parts. Items, drones, pets and blueprints are not listed here, they know their own place (<see cref="OwnedItem.At"/>).
/// </summary>
public sealed class Store
{
    public Dictionary<MaterialType, int> Materials { get; set; } = new();
    public Dictionary<PetModule, int> PetModules { get; set; } = new();

    /// <summary>Rounds of each laser ammunition and rockets.</summary>
    public Dictionary<AmmoType, int> Ammo { get; set; } = new();

    /// <summary>Parts made by the refinery, which jobs build with; each takes one unit.</summary>
    public Dictionary<PartType, int> Parts { get; set; } = new();

    [JsonIgnore]
    public bool IsEmpty => Materials.Count == 0 && PetModules.Count == 0 && Ammo.Count == 0 && Parts.Count == 0;

    public int Count(MaterialType type) => Materials.GetValueOrDefault(type);
    public int Count(PetModule module) => PetModules.GetValueOrDefault(module);
    public int Count(AmmoType type) => Ammo.GetValueOrDefault(type);
    public int Count(PartType type) => Parts.GetValueOrDefault(type);

    public void Add(MaterialType type, long units) => Add(Materials, type, units);
    public void Add(PetModule module, long count) => Add(PetModules, module, count);
    public void Add(AmmoType type, long rounds) => Add(Ammo, type, rounds);
    public void Add(PartType type, long count) => Add(Parts, type, count);

    /// <summary>Puts everything of <paramref name="other"/> in here too.</summary>
    public void AddAll(Store other)
    {
        foreach (var (type, units) in other.Materials) Add(type, units);
        foreach (var (module, count) in other.PetModules) Add(module, count);
        foreach (var (type, rounds) in other.Ammo) Add(type, rounds);
        foreach (var (type, count) in other.Parts) Add(type, count);
    }

    /// <summary>The hold's room this takes.</summary>
    [JsonIgnore]
    public long Volume => Materials.Values.Sum(units => (long)units) + PetModules.Values.Sum(count => (long)count * PetCatalog.ModuleVolume)
        + Ammo.Sum(held => VolumeOf(held.Key, held.Value)) + Parts.Values.Sum(count => (long)count);

    /// <summary>The room that many rounds or rockets of a kind take: a part of a unit counts as a whole one.</summary>
    public static long VolumeOf(AmmoType type, long rounds)
    {
        var perUnit = AmmoCatalog.IsKnown(type) ? AmmoCatalog.Get(type).PerUnit : 1;
        return (rounds + perUnit - 1) / perUnit;
    }

    /// <summary>Drops kinds the game does not know (any more).</summary>
    internal void Normalize()
    {
        Clean(Materials, MaterialCatalog.IsKnown);
        Clean(PetModules, PetCatalog.IsKnown);
        Clean(Ammo, AmmoCatalog.IsKnown);
        Clean(Parts, RefineCatalog.IsKnown);
    }

    internal static void Add<T>(Dictionary<T, int> goods, T type, long count) where T : notnull
    {
        if (count > 0) goods[type] = (int)Math.Min(int.MaxValue, goods.GetValueOrDefault(type) + count);
    }

    /// <summary>Takes up to <paramref name="wanted"/> of a kind; returns how many there were.</summary>
    internal static int Take<T>(Dictionary<T, int> goods, T type, int wanted) where T : notnull
    {
        var held = goods.GetValueOrDefault(type);
        var taken = Math.Clamp(wanted, 0, held);
        if (taken == held) goods.Remove(type);
        else goods[type] = held - taken;
        return taken;
    }

    internal static void Clean<T>(Dictionary<T, int> goods, Func<T, bool> isKnown) where T : notnull
    {
        foreach (var type in goods.Keys.Where(type => !isKnown(type) || goods[type] <= 0).ToList()) goods.Remove(type);
    }

    public void Serialize(NetDataWriter writer)
    {
        writer.Put((byte)Materials.Count);
        foreach (var (type, units) in Materials)
        {
            writer.Put((byte)type);
            writer.Put(units);
        }
        writer.Put((byte)PetModules.Count);
        foreach (var (module, count) in PetModules)
        {
            writer.Put((byte)module);
            writer.Put(count);
        }
        writer.Put((byte)Ammo.Count);
        foreach (var (type, rounds) in Ammo)
        {
            writer.Put((byte)type);
            writer.Put(rounds);
        }
        writer.Put((byte)Parts.Count);
        foreach (var (type, count) in Parts)
        {
            writer.Put((byte)type);
            writer.Put(count);
        }
    }

    public static Store Read(NetDataReader reader)
    {
        var store = new Store();
        int materials = reader.GetByte();
        for (var i = 0; i < materials; i++) store.Materials[(MaterialType)reader.GetByte()] = reader.GetInt();
        int modules = reader.GetByte();
        for (var i = 0; i < modules; i++) store.PetModules[(PetModule)reader.GetByte()] = reader.GetInt();
        int ammo = reader.GetByte();
        for (var i = 0; i < ammo; i++) store.Ammo[(AmmoType)reader.GetByte()] = reader.GetInt();
        int parts = reader.GetByte();
        for (var i = 0; i < parts; i++) store.Parts[(PartType)reader.GetByte()] = reader.GetInt();
        return store;
    }
}
