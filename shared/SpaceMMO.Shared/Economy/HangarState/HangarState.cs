using LiteNetLib.Utils;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// What a pilot owns: credits, ships (one of them active), items and ammunition. Every ship has
/// <see cref="ConfigCount"/> configurations, each its own set of fitted items; <see cref="ActiveConfig"/> is the one
/// in use (on whichever ship is active). Changed only through
/// <see cref="HangarRules"/>, on the server; the client gets a copy in every <c>HangarPacket</c>.
/// <para>
/// Plain properties so the server can store it as JSON. <see cref="Credits"/> is stored in its own column and
/// set again after loading.
/// </para>
/// </summary>
public sealed class HangarState
{
    public const int ConfigCount = 2;

    public long Credits { get; set; }
    public ShipType ActiveShip { get; set; } = ShipType.Starter;
    public List<ShipType> Ships { get; set; } = [];
    public List<OwnedItem> Items { get; set; } = [];
    /// <summary>Rounds of each paid ammunition type (standard ammunition is unlimited and not listed).</summary>
    public Dictionary<AmmoType, int> Ammo { get; set; } = new();
    public AmmoType SelectedAmmo { get; set; } = AmmoType.Standard;
    public int NextItemId { get; set; } = 1;
    /// <summary>The configuration in use, 1 or 2.</summary>
    public int ActiveConfig { get; set; } = 1;

    /// <summary>A new pilot's hangar: the starter ship with two LZ-1 lasers and a KJ-1 shield generator (in configuration 1).</summary>
    public static HangarState CreateStarter(long credits = 0)
    {
        var state = new HangarState { Credits = credits, Ships = [ShipType.Starter] };
        state.AddItem(ItemType.Laser1).EquippedOn = ShipType.Starter;
        state.AddItem(ItemType.Laser1).EquippedOn = ShipType.Starter;
        state.AddItem(ItemType.Shield1).EquippedOn = ShipType.Starter;
        return state;
    }

    public bool Owns(ShipType ship) => Ships.Contains(ship);

    public OwnedItem? FindItem(int id) => Items.Find(item => item.Id == id);

    /// <summary>Items fitted to <paramref name="ship"/> in any configuration.</summary>
    public IEnumerable<OwnedItem> ItemsOn(ShipType ship) => Items.Where(item => item.EquippedOn == ship);

    /// <summary>Items in configuration <paramref name="config"/> of <paramref name="ship"/>.</summary>
    public IEnumerable<OwnedItem> ItemsIn(ShipType ship, int config) => Items.Where(item => item.IsIn(ship, config));

    /// <summary>The items in use: the active configuration of the active ship.</summary>
    public IEnumerable<OwnedItem> ActiveItems => ItemsIn(ActiveShip, ActiveConfig);

    public static bool IsValidConfig(int config) => config is >= 1 and <= ConfigCount;

    /// <summary>The bit of configuration <paramref name="config"/> in <see cref="OwnedItem.Configs"/>.</summary>
    public static byte ConfigBit(int config) => IsValidConfig(config) ? (byte)(1 << (config - 1)) : (byte)0;

    /// <summary>Rounds left; <see cref="int.MaxValue"/> for unlimited ammunition.</summary>
    public int AmmoCount(AmmoType type) =>
        AmmoCatalog.Get(type).IsUnlimited ? int.MaxValue : Ammo.GetValueOrDefault(type);

    internal OwnedItem AddItem(ItemType type)
    {
        var item = new OwnedItem { Id = NextItemId++, Type = type };
        Items.Add(item);
        return item;
    }

    // ---- Protocol ----

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(Credits);
        writer.Put((byte)ActiveShip);
        writer.Put((byte)SelectedAmmo);
        writer.Put((byte)ActiveConfig);
        writer.Put((byte)Ships.Count);
        foreach (var ship in Ships) writer.Put((byte)ship);
        writer.Put((byte)Items.Count);
        foreach (var item in Items)
        {
            writer.Put(item.Id);
            writer.Put((byte)item.Type);
            writer.Put((byte)item.Level);
            writer.Put((byte)(item.EquippedOn ?? 0));
            writer.Put(item.Configs);
        }
        writer.Put((byte)Ammo.Count);
        foreach (var (type, count) in Ammo)
        {
            writer.Put((byte)type);
            writer.Put(count);
        }
    }

    public static HangarState Read(NetDataReader reader)
    {
        var state = new HangarState
        {
            Credits = reader.GetLong(),
            ActiveShip = (ShipType)reader.GetByte(),
            SelectedAmmo = (AmmoType)reader.GetByte(),
            ActiveConfig = reader.GetByte(),
        };
        int ships = reader.GetByte();
        for (var i = 0; i < ships; i++) state.Ships.Add((ShipType)reader.GetByte());
        int items = reader.GetByte();
        for (var i = 0; i < items; i++)
        {
            var item = new OwnedItem
            {
                Id = reader.GetInt(),
                Type = (ItemType)reader.GetByte(),
                Level = reader.GetByte(),
            };
            var on = reader.GetByte();
            item.EquippedOn = on == 0 ? null : (ShipType)on;
            item.Configs = reader.GetByte();
            state.Items.Add(item);
            state.NextItemId = Math.Max(state.NextItemId, item.Id + 1);
        }
        int ammo = reader.GetByte();
        for (var i = 0; i < ammo; i++) state.Ammo[(AmmoType)reader.GetByte()] = reader.GetInt();
        return state;
    }
}
