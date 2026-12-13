using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Every change to a <see cref="HangarState"/>: buying, fitting (to ships and drones), upgrading, configurations,
/// ammunition. Each configuration is a separate layout: fitting or removing an item in one leaves the other alone.
/// Items are a shared pool: fitting one to a ship does not take it off the other ships. The server applies them;
/// the client uses the same checks to enable its buttons. Whether the pilot is at the station (needed for all but
/// buying, ammunition and configurations) is the server's check, not part of these rules.
/// </summary>
public static class HangarRules
{
    /// <summary>Most items one purchase can buy; the inventory itself has no limit.</summary>
    public const int MaxItemsPerPurchase = 100;
    public const int MaxLevel = 5;
    /// <summary>Each upgrade level adds this share of the item's level-0 value.</summary>
    public const float LevelBonus = 0.06f;
    public const int MaxAmmoPerPurchase = 10_000;
    public const int MaxAmmo = 1_000_000;
    /// <summary>The server takes a configuration change at most this often.</summary>
    public const long ConfigSwitchCooldownMs = 5000;
    public const int MaxDrones = 10;
    /// <summary>A sold drone brings back this share of its price.</summary>
    public const float DroneSellShare = 0.5f;

    /// <summary>Cost of raising <paramref name="item"/> to the next level.</summary>
    public static long UpgradeCost(OwnedItem item) => ItemCatalog.Get(item.Type).Price / 4 * (item.Level + 1);

    /// <summary>Slots of the item's kind on <paramref name="ship"/>.</summary>
    public static int SlotsFor(ShipType ship, ItemStats item) => ShipCatalog.Get(ship).SlotsOf(item.Slot);

    /// <summary>Items in slots of the same kind as <paramref name="item"/> in configuration <paramref name="config"/> of <paramref name="ship"/>.</summary>
    public static int UsedSlots(HangarState state, ShipType ship, int config, ItemStats item) =>
        state.ItemsIn(ship, config).Count(other => ItemCatalog.Get(other.Type).Slot == item.Slot);

    public static HangarResult BuyShip(HangarState state, ShipType ship)
    {
        if (!ShipCatalog.IsPlayerShip(ship)) return HangarError.UnknownShip;
        if (state.Owns(ship)) return HangarError.AlreadyOwned;
        var price = ShipCatalog.Get(ship).Price;
        if (state.Credits < price) return HangarError.NotEnoughCredits;
        state.Credits -= price;
        state.Ships.Add(ship);
        return new HangarResult(HangarError.None, price, $"ship:{ship}");
    }

    public static HangarResult ActivateShip(HangarState state, ShipType ship)
    {
        if (!ShipCatalog.IsPlayerShip(ship)) return HangarError.UnknownShip;
        if (!state.Owns(ship)) return HangarError.NotOwned;
        if (state.ActiveShip == ship) return HangarError.None;
        state.ActiveShip = ship;
        return new HangarResult(HangarError.None, LoadoutChanged: true);
    }

    /// <summary>Buys <paramref name="count"/> of an item into storage (0 counts as one).</summary>
    public static HangarResult BuyItem(HangarState state, ItemType type, int count = 1)
    {
        if (!ItemCatalog.IsKnown(type)) return HangarError.UnknownItem;
        if (count == 0) count = 1;
        if (count < 1 || count > MaxItemsPerPurchase) return HangarError.InvalidCount;
        var price = ItemCatalog.Get(type).Price * count;
        if (state.Credits < price) return HangarError.NotEnoughCredits;
        state.Credits -= price;
        for (var i = 0; i < count; i++) state.AddItem(type);
        return new HangarResult(HangarError.None, price, count == 1 ? $"item:{type}" : $"item:{type}:{count}");
    }

    /// <summary>
    /// Fits an item to configuration <paramref name="config"/> of the active ship, in a free slot of its kind. It
    /// stays on the other ships it is fitted to; if it was on a drone in that configuration it comes off. The other
    /// configuration is not touched.
    /// </summary>
    public static HangarResult Equip(HangarState state, int itemId, int config)
    {
        if (!HangarState.IsValidConfig(config)) return HangarError.InvalidCount;
        if (state.FindItem(itemId) is not { } item) return HangarError.NotOwned;
        var ship = state.ActiveShip;
        if (item.IsIn(ship, config)) return HangarError.AlreadyEquipped;
        var stats = ItemCatalog.Get(item.Type);
        if (UsedSlots(state, ship, config, stats) >= SlotsFor(ship, stats)) return HangarError.NoFreeSlot;
        item.AddShip(config, ship);
        return new HangarResult(HangarError.None, LoadoutChanged: config == state.ActiveConfig);
    }

    /// <summary>
    /// Fits a laser or shield generator to drone <paramref name="droneId"/> in configuration <paramref name="config"/>.
    /// If it was elsewhere in that configuration (ships, another drone) it moves: drones fly with every ship.
    /// </summary>
    public static HangarResult EquipDrone(HangarState state, int itemId, int droneId, int config)
    {
        if (!HangarState.IsValidConfig(config)) return HangarError.InvalidCount;
        if (state.FindItem(itemId) is not { } item || state.FindDrone(droneId) is not { } drone)
            return HangarError.NotOwned;
        if (!DroneCatalog.Carries(ItemCatalog.Get(item.Type).Category)) return HangarError.NotForDrone;
        if (item.IsOnDrone(droneId, config)) return HangarError.AlreadyEquipped;
        if (state.ItemsOnDrone(droneId, config).Count() >= DroneCatalog.Get(drone.Type).Slots)
            return HangarError.NoFreeSlot;
        item.PutOnDrone(config, droneId);
        return new HangarResult(HangarError.None, LoadoutChanged: config == state.ActiveConfig);
    }

    /// <summary>
    /// Takes an item off its drone in configuration <paramref name="config"/>, or else off the active ship there
    /// (other ships keep it).
    /// </summary>
    public static HangarResult Unequip(HangarState state, int itemId, int config)
    {
        if (!HangarState.IsValidConfig(config)) return HangarError.InvalidCount;
        if (state.FindItem(itemId) is not { } item) return HangarError.NotOwned;
        if (item.DroneIn(config) is not null) item.SetDrone(config, null);
        else if (item.IsIn(state.ActiveShip, config)) item.RemoveShip(config, state.ActiveShip);
        else return HangarError.NotEquipped;
        return new HangarResult(HangarError.None, LoadoutChanged: config == state.ActiveConfig);
    }

    /// <summary>
    /// Empties configuration <paramref name="config"/>: every item comes off the active ship and off the drones
    /// (other ships keep theirs).
    /// </summary>
    public static HangarResult UnequipAll(HangarState state, int config)
    {
        if (!HangarState.IsValidConfig(config)) return HangarError.InvalidCount;
        var items = state.Items.Where(item => item.IsUsedBy(state.ActiveShip, config)).ToList();
        if (items.Count == 0) return HangarError.NotEquipped;
        foreach (var item in items)
        {
            item.RemoveShip(config, state.ActiveShip);
            item.SetDrone(config, null);
        }
        return new HangarResult(HangarError.None, LoadoutChanged: config == state.ActiveConfig);
    }

    /// <summary>What selling a drone of this kind brings back.</summary>
    public static long SellPrice(DroneType type) => (long)(DroneCatalog.Get(type).Price * DroneSellShare);

    /// <summary>Sells a drone for <see cref="SellPrice"/>; what it carried goes to the inventory.</summary>
    public static HangarResult SellDrone(HangarState state, int droneId)
    {
        if (state.FindDrone(droneId) is not { } drone) return HangarError.NotOwned;
        foreach (var item in state.Items)
            for (var config = 1; config <= HangarState.ConfigCount; config++)
                if (item.IsOnDrone(droneId, config)) item.SetDrone(config, null);
        state.Drones.Remove(drone);
        var price = SellPrice(drone.Type);
        state.Credits += price;
        return new HangarResult(HangarError.None, -price, $"sell-drone:{drone.Type}", LoadoutChanged: true);
    }

    /// <summary>Keeps where every item is fitted, on every ship and drone in both configurations (replacing an older save).</summary>
    public static HangarResult SaveLayout(HangarState state)
    {
        state.SavedLayout = state.Items.Select(ItemPlacement.Of).ToList();
        return HangarError.None;
    }

    /// <summary>
    /// Puts every item back where <see cref="SaveLayout"/> kept it. Items bought since go to the inventory; places
    /// on drones or ships no longer owned are left empty.
    /// </summary>
    public static HangarResult RestoreLayout(HangarState state)
    {
        if (state.SavedLayout is not { } saved) return HangarError.NothingSaved;
        var places = saved.GroupBy(place => place.Id).ToDictionary(group => group.Key, group => group.First());
        foreach (var item in state.Items)
        {
            places.TryGetValue(item.Id, out var place);
            item.Ships1 = place is null ? [] : place.Ships1.Where(state.Owns).Distinct().ToList();
            item.Ships2 = place is null ? [] : place.Ships2.Where(state.Owns).Distinct().ToList();
            item.Drone1 = place?.Drone1 is { } first && state.FindDrone(first) is not null ? first : null;
            item.Drone2 = place?.Drone2 is { } second && state.FindDrone(second) is not null ? second : null;
            if (item.Drone1 is not null) item.Ships1.Clear(); // never both (only a tampered save could have it)
            if (item.Drone2 is not null) item.Ships2.Clear();
        }
        return new HangarResult(HangarError.None, LoadoutChanged: true);
    }

    /// <summary>Buys <paramref name="count"/> drones (0 counts as one); they join the active ship's formation at once.</summary>
    public static HangarResult BuyDrone(HangarState state, DroneType type, int count = 1)
    {
        if (!DroneCatalog.IsKnown(type)) return HangarError.UnknownItem;
        if (count == 0) count = 1;
        if (count < 1 || count > MaxDrones) return HangarError.InvalidCount;
        if (state.Drones.Count + count > MaxDrones) return HangarError.TooManyDrones;
        var price = DroneCatalog.Get(type).Price * count;
        if (state.Credits < price) return HangarError.NotEnoughCredits;
        state.Credits -= price;
        for (var i = 0; i < count; i++) state.AddDrone(type);
        return new HangarResult(HangarError.None, price, count == 1 ? $"drone:{type}" : $"drone:{type}:{count}",
            LoadoutChanged: true);
    }

    /// <summary>Uses configuration <paramref name="config"/> from now on (how often is the server's check).</summary>
    public static HangarResult SwitchConfig(HangarState state, int config)
    {
        if (!HangarState.IsValidConfig(config)) return HangarError.InvalidCount;
        if (state.ActiveConfig == config) return HangarError.None;
        state.ActiveConfig = config;
        return new HangarResult(HangarError.None, LoadoutChanged: true);
    }

    public static HangarResult Upgrade(HangarState state, int itemId)
    {
        if (state.FindItem(itemId) is not { } item) return HangarError.NotOwned;
        if (item.Level >= MaxLevel) return HangarError.MaxLevel;
        var cost = UpgradeCost(item);
        if (state.Credits < cost) return HangarError.NotEnoughCredits;
        state.Credits -= cost;
        item.Level++;
        return new HangarResult(HangarError.None, cost, $"upgrade:{item.Type}:{item.Level}",
            LoadoutChanged: state.ActiveItems.Contains(item));
    }

    public static HangarResult BuyAmmo(HangarState state, AmmoType type, int count)
    {
        if (!AmmoCatalog.IsKnown(type) || AmmoCatalog.Get(type).IsUnlimited) return HangarError.UnknownAmmo;
        if (count < 1 || count > MaxAmmoPerPurchase || state.AmmoCount(type) + (long)count > MaxAmmo)
            return HangarError.InvalidCount;
        var price = AmmoCatalog.Get(type).PricePerRound * count;
        if (state.Credits < price) return HangarError.NotEnoughCredits;
        state.Credits -= price;
        state.Ammo[type] = state.AmmoCount(type) + count;
        return new HangarResult(HangarError.None, price, $"ammo:{type}:{count}");
    }

    /// <summary>
    /// Chooses the laser ammunition for the next shots, or the rockets for the launchers. Allowed with none left:
    /// lasers then fall back to standard, launchers wait.
    /// </summary>
    public static HangarResult SelectAmmo(HangarState state, AmmoType type)
    {
        if (!AmmoCatalog.IsKnown(type)) return HangarError.UnknownAmmo;
        if (AmmoCatalog.IsRocket(type)) state.SelectedRocket = type;
        else state.SelectedAmmo = type;
        return HangarError.None;
    }

    /// <summary>Takes up to <paramref name="wanted"/> of the selected rockets; returns how many there were.</summary>
    public static int ConsumeRockets(HangarState state, int wanted)
    {
        var type = state.SelectedRocket;
        if (!AmmoCatalog.IsRocket(type) || wanted <= 0) return 0;
        var left = state.AmmoCount(type);
        var taken = Math.Min(left, wanted);
        if (taken == left) state.Ammo.Remove(type);
        else state.Ammo[type] = left - taken;
        return taken;
    }

    /// <summary>
    /// Takes <paramref name="rounds"/> of the selected ammunition for one shot and returns its damage multiplier.
    /// When there are not enough, switches to standard ammunition (and returns its multiplier).
    /// </summary>
    public static float ConsumeAmmo(HangarState state, int rounds)
    {
        var type = state.SelectedAmmo;
        if (AmmoCatalog.IsRocket(type)) type = state.SelectedAmmo = AmmoType.Standard; // only from a tampered save
        var stats = AmmoCatalog.Get(type);
        if (stats.IsUnlimited || rounds <= 0) return stats.DamageMultiplier;

        var left = state.AmmoCount(type);
        if (left < rounds)
        {
            state.SelectedAmmo = AmmoType.Standard;
            return AmmoCatalog.Get(AmmoType.Standard).DamageMultiplier;
        }
        if (left == rounds) state.Ammo.Remove(type);
        else state.Ammo[type] = left - rounds;
        return stats.DamageMultiplier;
    }

    /// <summary>Text for the player, in Turkish.</summary>
    public static string Message(HangarError error) => error switch
    {
        HangarError.None => "",
        HangarError.NotEnoughCredits => "Yeterli kredin yok.",
        HangarError.UnknownShip => "Böyle bir gemi yok.",
        HangarError.UnknownItem => "Böyle bir eşya yok.",
        HangarError.UnknownAmmo => "Böyle bir cephane yok.",
        HangarError.AlreadyOwned => "Bu gemi zaten sende.",
        HangarError.NotOwned => "Bu sende yok.",
        HangarError.NoFreeSlot => "Gemide bu tür için boş slot yok.",
        HangarError.AlreadyEquipped => "Bu eşya zaten takılı.",
        HangarError.NotEquipped => "Bu eşya takılı değil.",
        HangarError.MaxLevel => "Bu eşya en yüksek seviyede.",
        HangarError.InventoryFull => "Envanterde yer yok.",
        HangarError.InvalidCount => "Geçersiz miktar.",
        HangarError.NotDocked => "Bunun için üs istasyonunda olmalısın.",
        HangarError.NotAllowed => "Bu sunucuda izin verilmiyor.",
        HangarError.ShipDestroyed => "Gemin yok edilmişken olmaz.",
        HangarError.TooSoon => "Konfigürasyonu az önce değiştirdin; biraz bekle.",
        HangarError.NotForDrone => "Dronlara yalnızca lazer ve kalkan jeneratörü takılır.",
        HangarError.TooManyDrones => $"En fazla {MaxDrones} dronun olabilir.",
        HangarError.NothingSaved => "Kayıtlı bir dizilim yok; önce Kaydet'e bas.",
        _ => "İşlem yapılamadı.",
    };
}
