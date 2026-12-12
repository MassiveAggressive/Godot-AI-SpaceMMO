using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Every change to a <see cref="HangarState"/>: buying, fitting, upgrading, ammunition. The server applies them;
/// the client uses the same checks to enable its buttons. Whether the pilot is at the station is the server's
/// check, not part of these rules.
/// </summary>
public static class HangarRules
{
    public const int MaxItems = 60;
    public const int MaxLevel = 5;
    /// <summary>Each upgrade level adds this share of the item's level-0 value.</summary>
    public const float LevelBonus = 0.06f;
    public const int MaxAmmoPerPurchase = 10_000;
    public const int MaxAmmo = 1_000_000;

    /// <summary>Cost of raising <paramref name="item"/> to the next level.</summary>
    public static long UpgradeCost(OwnedItem item) => ItemCatalog.Get(item.Type).Price / 4 * (item.Level + 1);

    /// <summary>Slots of the item's kind on <paramref name="ship"/>.</summary>
    public static int SlotsFor(ShipType ship, ItemStats item)
    {
        var stats = ShipCatalog.Get(ship);
        return item.UsesLaserSlot ? stats.LaserSlots : stats.GeneratorSlots;
    }

    /// <summary>Items in slots of the same kind as <paramref name="item"/> on <paramref name="ship"/>.</summary>
    public static int UsedSlots(HangarState state, ShipType ship, ItemStats item) =>
        state.ItemsOn(ship).Count(other => ItemCatalog.Get(other.Type).UsesLaserSlot == item.UsesLaserSlot);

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

    /// <summary>Buys an item into storage.</summary>
    public static HangarResult BuyItem(HangarState state, ItemType type)
    {
        if (!ItemCatalog.IsKnown(type)) return HangarError.UnknownItem;
        if (state.Items.Count >= MaxItems) return HangarError.InventoryFull;
        var price = ItemCatalog.Get(type).Price;
        if (state.Credits < price) return HangarError.NotEnoughCredits;
        state.Credits -= price;
        state.AddItem(type);
        return new HangarResult(HangarError.None, price, $"item:{type}");
    }

    /// <summary>Fits an item to the active ship (from storage or from another ship), in a free slot of its kind.</summary>
    public static HangarResult Equip(HangarState state, int itemId)
    {
        if (state.FindItem(itemId) is not { } item) return HangarError.NotOwned;
        var ship = state.ActiveShip;
        if (item.EquippedOn == ship) return HangarError.AlreadyEquipped;
        var stats = ItemCatalog.Get(item.Type);
        if (UsedSlots(state, ship, stats) >= SlotsFor(ship, stats)) return HangarError.NoFreeSlot;
        item.EquippedOn = ship;
        return new HangarResult(HangarError.None, LoadoutChanged: true);
    }

    /// <summary>Takes an item off whatever ship it is on, into storage.</summary>
    public static HangarResult Unequip(HangarState state, int itemId)
    {
        if (state.FindItem(itemId) is not { } item) return HangarError.NotOwned;
        if (item.EquippedOn is not { } ship) return HangarError.NotEquipped;
        item.EquippedOn = null;
        return new HangarResult(HangarError.None, LoadoutChanged: ship == state.ActiveShip);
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
            LoadoutChanged: item.EquippedOn == state.ActiveShip);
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

    /// <summary>Chooses the ammunition for the next shots. Allowed with none left; firing falls back to standard.</summary>
    public static HangarResult SelectAmmo(HangarState state, AmmoType type)
    {
        if (!AmmoCatalog.IsKnown(type)) return HangarError.UnknownAmmo;
        state.SelectedAmmo = type;
        return HangarError.None;
    }

    /// <summary>
    /// Takes <paramref name="rounds"/> of the selected ammunition for one shot and returns its damage multiplier.
    /// When there are not enough, switches to standard ammunition (and returns its multiplier).
    /// </summary>
    public static float ConsumeAmmo(HangarState state, int rounds)
    {
        var type = state.SelectedAmmo;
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
        HangarError.InventoryFull => $"Envanter dolu (en fazla {MaxItems} eşya).",
        HangarError.InvalidCount => "Geçersiz miktar.",
        HangarError.NotDocked => "Bunun için üs istasyonunda olmalısın.",
        HangarError.NotAllowed => "Bu sunucuda izin verilmiyor.",
        HangarError.ShipDestroyed => "Gemin yok edilmişken olmaz.",
        _ => "İşlem yapılamadı.",
    };
}
