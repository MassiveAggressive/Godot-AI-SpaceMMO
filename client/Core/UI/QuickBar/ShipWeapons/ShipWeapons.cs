using System;
using System.Collections.Generic;
using System.Linq;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The weapons fitted to the ship the pilot flies, by the keys the quick bar keeps them with: "Laser1#2" is the ship's
/// second LZ-1, <see cref="DronesKey"/> all the drones' lasers. A key means a place, not one item, so slots and groups go
/// on working on another ship or when a lost ship is bought again.
/// </summary>
public sealed class ShipWeapons
{
    public const string DronesKey = "drones";

    /// <summary>One fitted weapon.</summary>
    /// <param name="ItemId">What the server knows it by (<see cref="WeaponsPacket.Weapons"/>).</param>
    /// <param name="Type">Its model (null: the drones' lasers).</param>
    /// <param name="Works">Whether the pilot's skills allow it and the ship's power and CPU feed it (<see cref="Fitting"/>).</param>
    public readonly record struct Weapon(string Key, int ItemId, ItemType? Type, ItemCategory Category, bool Works)
    {
        public bool IsLaser => Category == ItemCategory.Laser;
        public bool IsLauncher => Category == ItemCategory.RocketLauncher;
        public bool IsTool => !IsLaser && !IsLauncher;
    }

    /// <summary>All of them in the palette's order: lasers (strongest first), launchers, mining tools, the drones' lasers.</summary>
    public IReadOnlyList<Weapon> All { get; }
    private readonly Dictionary<string, Weapon> _byKey;

    public static ShipWeapons None { get; } = new([]);

    private ShipWeapons(List<Weapon> all)
    {
        All = all;
        _byKey = all.ToDictionary(weapon => weapon.Key);
    }

    public static ShipWeapons Of(HangarState state)
    {
        var all = new List<Weapon>();
        var online = Fitting.Of(state, state.ActiveShip);
        var models = state.ItemsOn(state.ActiveShip).GroupBy(item => item.Type)
            .OrderBy(model => Order(ItemCatalog.Get(model.Key).Category)).ThenByDescending(model => Strength(model.Key));
        foreach (var model in models)
        {
            var number = 0;
            foreach (var item in model.OrderBy(item => item.Id))
                all.Add(new Weapon($"{item.Type}#{++number}", item.Id, item.Type, ItemCatalog.Get(item.Type).Category, online.IsOnline(item)));
        }
        if (LoadoutMath.DroneLasers(state).Any())
            all.Add(new Weapon(DronesKey, WeaponsPacket.Drones, null, ItemCategory.Laser, true));
        return new ShipWeapons(all);
    }

    public Weapon? Find(string key) => _byKey.TryGetValue(key, out var weapon) ? weapon : null;

    /// <summary>The model and number in a weapon's key, or null if it is none.</summary>
    public static (ItemType Type, int Number)? Parse(string key)
    {
        var parts = key.Split('#');
        return parts.Length == 2 && Enum.TryParse<ItemType>(parts[0], out var type) && ItemCatalog.IsKnown(type)
               && int.TryParse(parts[1], out var number) && number > 0
            ? (type, number)
            : null;
    }

    private static int Order(ItemCategory category) => category switch
    {
        ItemCategory.Laser => 0,
        ItemCategory.RocketLauncher => 1,
        ItemCategory.MiningLaser => 2,
        _ => 3,
    };

    /// <summary>The catalog lists every line from the weakest to the strongest.</summary>
    private static int Strength(ItemType type)
    {
        for (var i = 0; i < ItemCatalog.All.Count; i++)
            if (ItemCatalog.All[i] == type) return i;
        return 0;
    }
}
