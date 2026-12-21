using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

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
    /// <summary>
    /// How long after using the teleporter the ship goes (it stays where it is meanwhile). 0 while testing
    /// (docs/TEST-NOTLARI.md).
    /// </summary>
    public const int TeleportDelayMs = 0;
    /// <summary>Each upgrade level adds this share of the item's level-0 value.</summary>
    public const float LevelBonus = 0.06f;
    public const int MaxAmmoPerPurchase = 10_000;
    public const int MaxAmmo = 1_000_000;
    /// <summary>The server takes a configuration change at most this often.</summary>
    public const long ConfigSwitchCooldownMs = 5000;
    public const int MaxDrones = 10;
    /// <summary>A sold drone or item brings back this share of its price (in the currency it was bought with).</summary>
    public const float DroneSellShare = 0.5f;

    /// <summary>
    /// Cost of raising <paramref name="item"/> to the next level, in the item's currency (cheaper with item
    /// engineering in <paramref name="state"/>).
    /// </summary>
    public static long UpgradeCost(OwnedItem item, HangarState? state = null) =>
        ItemDiscount(ItemCatalog.Get(item.Type).Price / 4 * (item.Level + 1), state);

    /// <summary>Cost in credits of raising <paramref name="drone"/> to the next level.</summary>
    public static long UpgradeCost(OwnedDrone drone, HangarState? state = null) =>
        ItemDiscount(DroneCatalog.Get(drone.Type).Price / 4 * (drone.Level + 1), state);

    /// <summary>Cost in credits of raising the pet from <paramref name="level"/>.</summary>
    public static long PetUpgradeCost(int level, HangarState? state = null) => ItemDiscount(PetCatalog.UpgradeCost(level), state);

    /// <summary>
    /// Cost in credits of raising <paramref name="ship"/> from <paramref name="level"/>: a quarter of its price (at
    /// least of <see cref="MinShipUpgradeBase"/>) times the next level, cheaper with ship engineering.
    /// </summary>
    public static long ShipUpgradeCost(ShipType ship, int level, HangarState? state = null) =>
        SkillCatalog.Discounted(Math.Max(ShipCatalog.Get(ship).Price, MinShipUpgradeBase) / 4 * (level + 1),
            state?.Skills.Level(SkillType.ShipEngineering) ?? 0);

    /// <summary>The free starter ship is upgraded as though it cost this much.</summary>
    public const long MinShipUpgradeBase = 20_000;
    /// <summary>Each ship upgrade level adds this share of its hull and <see cref="ShipSpeedBonus"/> of its speed.</summary>
    public const float ShipHullBonus = 0.1f;
    public const float ShipSpeedBonus = 0.02f;

    /// <summary>Anything upgraded: engineering progress and the quests that ask for upgrades.</summary>
    private static void Upgraded(HangarState state)
    {
        SkillRules.AddProgress(state.Skills, SkillTree.Engineering, 1);
        QuestRules.Progress(state.Quests, QuestGoal.Upgrade, 0, 1);
    }

    private static long ItemDiscount(long cost, HangarState? state) =>
        SkillCatalog.Discounted(cost, state?.Skills.Level(SkillType.ItemEngineering) ?? 0);

    /// <summary>The error for too little of <paramref name="currency"/>.</summary>
    public static HangarError NotEnough(Currency currency) =>
        currency == Currency.Eter ? HangarError.NotEnoughEter : HangarError.NotEnoughCredits;

    /// <summary>Takes <paramref name="amount"/> of <paramref name="currency"/>; the credits it spent, for the ledger.</summary>
    private static Payment Pay(HangarState state, Currency currency, long amount)
    {
        if (currency == Currency.Eter) state.Eter -= amount;
        else state.Credits -= amount;
        return Payment.Of(currency, amount);
    }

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
        return new HangarResult(HangarError.None, new Payment(Credits: price), $"ship:{ship}");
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
        var stats = ItemCatalog.Get(type);
        var price = stats.Price * count;
        if (state.Balance(stats.Currency) < price) return NotEnough(stats.Currency);
        var paid = Pay(state, stats.Currency, price);
        for (var i = 0; i < count; i++) state.AddItem(type);
        return new HangarResult(HangarError.None, paid, count == 1 ? $"item:{type}" : $"item:{type}:{count}");
    }

    /// <summary>The ship a hangar command is for: <paramref name="ship"/> if given (edited without flying it), else the active one.</summary>
    private static ShipType ShipFor(HangarState state, ShipType? ship) => ship ?? state.ActiveShip;

    /// <summary>Whether a change to <paramref name="ship"/>'s configuration <paramref name="config"/> changes what flies now.</summary>
    private static bool Flies(HangarState state, ShipType ship, int config) =>
        ship == state.ActiveShip && config == state.ActiveConfig;

    /// <summary>
    /// Fits an item to configuration <paramref name="config"/> of <paramref name="ship"/> (default: the active ship),
    /// in a free slot of its kind. Other ships do not matter; on that ship's drones or pet it is in use and refused
    /// (an item is used once per ship and configuration). The other configuration is not touched.
    /// </summary>
    public static HangarResult Equip(HangarState state, int itemId, int config, ShipType? ship = null)
    {
        if (!HangarState.IsValidConfig(config)) return HangarError.InvalidCount;
        var on = ShipFor(state, ship);
        if (!state.Owns(on)) return HangarError.NotOwned;
        if (state.FindItem(itemId) is not { } item) return HangarError.NotOwned;
        if (item.IsTakenIn(on, config)) return HangarError.AlreadyEquipped;
        var stats = ItemCatalog.Get(item.Type);
        if (UsedSlots(state, on, config, stats) >= SlotsFor(on, stats)) return HangarError.NoFreeSlot;
        item.Place(config, on);
        return new HangarResult(HangarError.None, LoadoutChanged: Flies(state, on, config));
    }

    /// <summary>
    /// Fits a laser or shield generator to drone <paramref name="droneId"/> in configuration <paramref name="config"/>
    /// of <paramref name="ship"/> (every ship has its own drone layout). It may move from another of that ship's
    /// drones; on the ship itself or its pet there it is in use and refused.
    /// </summary>
    public static HangarResult EquipDrone(HangarState state, int itemId, int droneId, int config, ShipType? ship = null)
    {
        if (!HangarState.IsValidConfig(config)) return HangarError.InvalidCount;
        var on = ShipFor(state, ship);
        if (!state.Owns(on)) return HangarError.NotOwned;
        if (state.FindItem(itemId) is not { } item || state.FindDrone(droneId) is not { } drone)
            return HangarError.NotOwned;
        if (!DroneCatalog.Carries(ItemCatalog.Get(item.Type).Category)) return HangarError.NotForDrone;
        if (item.IsOnDrone(droneId, on, config) || item.IsIn(on, config) || item.IsOnPet(on, config))
            return HangarError.AlreadyEquipped;
        if (state.ItemsOnDrone(droneId, on, config).Count() >= DroneCatalog.Get(drone.Type).Slots)
            return HangarError.NoFreeSlot;
        item.Place(config, on, droneId);
        return new HangarResult(HangarError.None, LoadoutChanged: Flies(state, on, config));
    }

    /// <summary>
    /// The drone an item dropped on the drones goes to in <paramref name="config"/> of <paramref name="ship"/>:
    /// <paramref name="preferred"/> if it has a free slot, else the first drone that has one (0 if none).
    /// </summary>
    public static int DroneWithRoom(HangarState state, int config, int preferred = 0, ShipType? ship = null)
    {
        var on = ShipFor(state, ship);
        bool HasRoom(OwnedDrone drone) => state.ItemsOnDrone(drone.Id, on, config).Count() < DroneCatalog.Get(drone.Type).Slots;
        if (state.FindDrone(preferred) is { } wanted && HasRoom(wanted)) return wanted.Id;
        return state.Drones.FirstOrDefault(HasRoom)?.Id ?? 0;
    }

    /// <summary>
    /// Takes an item off <paramref name="ship"/> or its drones in configuration <paramref name="config"/> (other ships
    /// keep theirs).
    /// </summary>
    public static HangarResult Unequip(HangarState state, int itemId, int config, ShipType? ship = null)
    {
        if (!HangarState.IsValidConfig(config)) return HangarError.InvalidCount;
        var on = ShipFor(state, ship);
        if (state.FindItem(itemId) is not { } item) return HangarError.NotOwned;
        if (item.FitOn(on, config) is not { Pet: false }) return HangarError.NotEquipped;
        item.TakeOff(config, on);
        return new HangarResult(HangarError.None, LoadoutChanged: Flies(state, on, config));
    }

    /// <summary>
    /// Empties configuration <paramref name="config"/> of <paramref name="ship"/>: every item comes off it, its drones
    /// and its pet (other ships keep theirs).
    /// </summary>
    public static HangarResult UnequipAll(HangarState state, int config, ShipType? ship = null)
    {
        if (!HangarState.IsValidConfig(config)) return HangarError.InvalidCount;
        var on = ShipFor(state, ship);
        var items = state.Items.Where(item => item.IsTakenIn(on, config)).ToList();
        var modules = state.Pet is { Fitted.Count: > 0 } pet ? pet : null;
        if (items.Count == 0 && modules is null) return HangarError.NotEquipped;
        foreach (var item in items) item.TakeOff(config, on);
        // Every slot ends up empty, the pet's module slots included (modules are fitted on the pet itself).
        if (modules is not null)
        {
            modules.Fitted.Clear();
            modules.ActiveModule = PetModule.None;
        }
        return new HangarResult(HangarError.None, LoadoutChanged: items.Count > 0 && Flies(state, on, config));
    }

    /// <summary>What selling a drone of this kind brings back.</summary>
    public static long SellPrice(DroneType type) => (long)(DroneCatalog.Get(type).Price * DroneSellShare);

    /// <summary>Sells a drone for <see cref="SellPrice"/>; what it carried goes to the inventory.</summary>
    public static HangarResult SellDrone(HangarState state, int droneId)
    {
        if (state.FindDrone(droneId) is not { } drone) return HangarError.NotOwned;
        foreach (var item in state.Items) item.TakeOffDrone(droneId);
        state.Drones.Remove(drone);
        var price = SellPrice(drone.Type);
        state.Credits += price;
        return new HangarResult(HangarError.None, new Payment(Credits: -price), $"sell-drone:{drone.Type}", LoadoutChanged: true);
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
            for (var config = 1; config <= HangarState.ConfigCount; config++)
            {
                item.FitsIn(config).Clear();
                if (place is null) continue;
                foreach (var fit in place.FitsIn(config))
                {
                    // One place per ship; ships, drones and the pet no longer owned leave it in the inventory.
                    if (!state.Owns(fit.Ship) || item.FitOn(fit.Ship, config) is not null) continue;
                    if (fit.Drone > 0 && state.FindDrone(fit.Drone) is null) continue;
                    if (fit.Pet && state.Pet is null) continue;
                    item.Place(config, fit.Ship, fit.Drone, fit.Pet);
                }
            }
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
        return new HangarResult(HangarError.None, new Payment(Credits: price), count == 1 ? $"drone:{type}" : $"drone:{type}:{count}",
            LoadoutChanged: true);
    }

    /// <summary>Buys a drone formation (once; it is chosen with <see cref="SelectFormation"/>).</summary>
    public static HangarResult BuyFormation(HangarState state, FormationType type)
    {
        if (type == FormationType.Default || !FormationCatalog.IsKnown(type)) return HangarError.UnknownItem;
        if (state.OwnsFormation(type)) return HangarError.AlreadyOwned;
        var stats = FormationCatalog.Get(type);
        if (state.Balance(stats.Currency) < stats.Price) return NotEnough(stats.Currency);
        var paid = Pay(state, stats.Currency, stats.Price);
        state.Formations.Add(type);
        return new HangarResult(HangarError.None, paid, $"formation:{type}");
    }

    /// <summary>Flies the drones in <paramref name="type"/> from now on (bought, or the default).</summary>
    public static HangarResult SelectFormation(HangarState state, FormationType type)
    {
        if (!FormationCatalog.IsKnown(type)) return HangarError.UnknownItem;
        if (!state.OwnsFormation(type)) return HangarError.NotOwned;
        if (state.ActiveFormation == type) return HangarError.None;
        state.ActiveFormation = type;
        return new HangarResult(HangarError.None, LoadoutChanged: true);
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
        if (ItemCatalog.Get(item.Type).IsExtra) return HangarError.NotAllowed; // nothing to strengthen
        if (item.Level >= MaxLevel) return HangarError.MaxLevel;
        var cost = UpgradeCost(item, state);
        var currency = ItemCatalog.Get(item.Type).Currency;
        if (state.Balance(currency) < cost) return NotEnough(currency);
        var paid = Pay(state, currency, cost);
        item.Level++;
        Upgraded(state);
        return new HangarResult(HangarError.None, paid, $"upgrade:{item.Type}:{item.Level}",
            LoadoutChanged: state.ActiveItems.Contains(item));
    }

    /// <summary>Raises a ship owned a level (anywhere): more hull and a little speed (<see cref="LoadoutMath"/>).</summary>
    public static HangarResult UpgradeShip(HangarState state, ShipType ship)
    {
        if (!ShipCatalog.IsPlayerShip(ship)) return HangarError.UnknownItem;
        if (!state.Owns(ship)) return HangarError.NotOwned;
        var level = state.ShipLevel(ship);
        if (level >= MaxLevel) return HangarError.MaxLevel;
        var cost = ShipUpgradeCost(ship, level, state);
        if (state.Credits < cost) return HangarError.NotEnoughCredits;
        state.Credits -= cost;
        state.ShipLevels[ship] = level + 1;
        Upgraded(state);
        return new HangarResult(HangarError.None, new Payment(Credits: cost), $"upgrade-ship:{ship}:{level + 1}",
            LoadoutChanged: ship == state.ActiveShip);
    }

    /// <summary>Raises a drone a level: what it carries gets stronger (<see cref="LoadoutMath.DroneFactor"/>).</summary>
    public static HangarResult UpgradeDrone(HangarState state, int droneId)
    {
        if (state.FindDrone(droneId) is not { } drone) return HangarError.NotOwned;
        if (drone.Level >= MaxLevel) return HangarError.MaxLevel;
        var cost = UpgradeCost(drone, state);
        if (state.Credits < cost) return HangarError.NotEnoughCredits;
        state.Credits -= cost;
        drone.Level++;
        Upgraded(state);
        return new HangarResult(HangarError.None, new Payment(Credits: cost), $"upgrade-drone:{drone.Type}:{drone.Level}", LoadoutChanged: true);
    }

    /// <summary>What selling <paramref name="item"/> brings back, in its currency.</summary>
    public static long SellPrice(OwnedItem item) => (long)(ItemCatalog.Get(item.Type).Price * DroneSellShare);

    /// <summary>Sells an item for <see cref="SellPrice(OwnedItem)"/>, taking it off every ship and drone first.</summary>
    public static HangarResult SellItem(HangarState state, int itemId)
    {
        if (state.FindItem(itemId) is not { } item) return HangarError.NotOwned;
        var wasInUse = state.ActiveItems.Contains(item);
        state.Items.Remove(item);
        var price = SellPrice(item);
        var currency = ItemCatalog.Get(item.Type).Currency;
        if (currency == Currency.Eter) state.Eter += price;
        else state.Credits += price;
        return new HangarResult(HangarError.None, -Payment.Of(currency, price), $"sell-item:{item.Type}",
            LoadoutChanged: wasInUse);
    }

    /// <summary>Whether a station buys this material: pirate materials only the outpost's (5-2).</summary>
    public static bool SellsHere(MaterialType type, bool atOutpost) =>
        MaterialCatalog.IsKnown(type) && (!MaterialCatalog.Get(type).Pirate || atOutpost);

    /// <summary>The materials in the ship's or the pet's hold.</summary>
    public static IEnumerable<MaterialType> HeldMaterials(HangarState state) =>
        MaterialCatalog.All.Where(type => state.AllMaterialCount(type) > 0);

    /// <summary>
    /// What a station pays for all the materials carried (in the ship's and the pet's holds) that it takes:
    /// credits and energy.
    /// </summary>
    public static (long Credits, long Energy) MaterialsValue(HangarState state, bool atOutpost)
    {
        long credits = 0, energy = 0;
        foreach (var type in HeldMaterials(state))
        {
            var count = state.AllMaterialCount(type);
            if (!SellsHere(type, atOutpost)) continue;
            var stats = MaterialCatalog.Get(type);
            credits += (long)stats.SellPrice * count;
            energy += (long)stats.Energy * count;
        }
        return (credits, energy);
    }

    /// <summary>
    /// Sells <paramref name="count"/> units (0: all) of a material (<paramref name="type"/> 0: every one the station
    /// takes) at a station: the usual materials for credits, the pirate ones for energy and only at the
    /// outpost (<paramref name="atOutpost"/>). The pet's hold counts too: the ship's units go first. That the ship is at
    /// a station is the server's check.
    /// </summary>
    public static HangarResult SellMaterials(HangarState state, MaterialType type, int count, bool atOutpost)
    {
        if (type != 0 && !MaterialCatalog.IsKnown(type)) return HangarError.UnknownItem;
        if (type != 0 && !SellsHere(type, atOutpost)) return HangarError.NotAtOutpost;
        var types = type == 0
            ? HeldMaterials(state).Where(t => SellsHere(t, atOutpost)).ToList()
            : [type];
        long credits = 0, energy = 0;
        var unitsSold = 0;
        foreach (var sold in types)
        {
            var held = state.AllMaterialCount(sold);
            var units = type == 0 || count <= 0 ? held : Math.Min(count, held);
            if (units <= 0) continue;
            var stats = MaterialCatalog.Get(sold);
            credits += (long)stats.SellPrice * units;
            energy += (long)stats.Energy * units;
            unitsSold += units;
            var left = Take(state.Materials, sold, units);
            if (left > 0 && state.Pet is { } pet) Take(pet.Materials, sold, left);
        }
        if (credits == 0 && energy == 0) return HangarError.NotOwned;
        QuestRules.Progress(state.Quests, QuestGoal.SellMaterials, 0, unitsSold);
        state.Credits += credits;
        state.Energy += energy;
        return new HangarResult(HangarError.None, new Payment(Credits: -credits, Energy: -energy),
            credits > 0 || energy > 0 ? "sell-materials" : "");
    }

    /// <summary>Takes up to <paramref name="units"/> of a material from a hold; returns how many it still lacked.</summary>
    private static int Take(Dictionary<MaterialType, int> hold, MaterialType type, int units)
    {
        var held = hold.GetValueOrDefault(type);
        var taken = Math.Min(held, units);
        if (taken == held) hold.Remove(type);
        else hold[type] = held - taken;
        return units - taken;
    }

    /// <summary>
    /// Moves <paramref name="count"/> units (0: all) of a material between the ship's hold and the pet's
    /// (<paramref name="toPet"/>: into the pet's), as many as fit. That the pet is out and close
    /// (<see cref="PetCatalog.TransferRange"/>) is the server's check.
    /// </summary>
    public static HangarResult TransferMaterial(HangarState state, MaterialType type, int count, bool toPet)
    {
        if (state.Pet is not { } pet) return HangarError.NoPet;
        if (!MaterialCatalog.IsKnown(type)) return HangarError.UnknownItem;
        if (count < 0) return HangarError.InvalidCount;
        var (from, into) = toPet ? (state.Materials, pet.Materials) : (pet.Materials, state.Materials);
        var held = from.GetValueOrDefault(type);
        if (held <= 0) return HangarError.NotOwned;
        var room = toPet ? state.PetCargoRoom : state.CargoRoom;
        if (room <= 0) return HangarError.HoldFull;
        var units = Math.Min(count == 0 ? held : Math.Min(count, held), room);
        Take(from, type, units);
        into[type] = into.GetValueOrDefault(type) + units;
        return HangarError.None;
    }

    /// <summary>
    /// Puts <paramref name="count"/> units of a material into what it strengthens (all the pilot has at most): neon
    /// adds <see cref="MaterialCatalog.LaserRoundsPerUnit"/> strengthened laser rounds a unit, hydrazine one rocket a
    /// unit, titanium and xenon <see cref="MaterialCatalog.GeneratorBoostMs"/> of real time to their generator boost a
    /// unit (from now if it is not running).
    /// </summary>
    public static HangarResult UseMaterial(HangarState state, MaterialType type, int count)
    {
        if (!MaterialCatalog.IsKnown(type)) return HangarError.UnknownItem;
        if (MaterialCatalog.Get(type).Use == MaterialUse.None) return HangarError.CannotBoost;
        count = Math.Min(count, state.MaterialCount(type));
        if (count <= 0) return HangarError.NotOwned;
        var wasOn = state.IsActive(type);
        var left = state.MaterialCount(type) - count;
        if (left == 0) state.Materials.Remove(type);
        else state.Materials[type] = left;
        switch (MaterialCatalog.Get(type).Use)
        {
            case MaterialUse.LaserAmmo:
                state.LaserBoostRounds = (int)Math.Min(int.MaxValue,
                    (long)state.LaserBoostRounds + (long)count * MaterialCatalog.LaserRoundsPerUnit);
                break;
            case MaterialUse.Rocket:
                state.RocketBoostRounds = (int)Math.Min(int.MaxValue, (long)state.RocketBoostRounds + count);
                break;
            default:
                state.BoostEndsMs[type] = Math.Max(HangarState.UtcNowMs(), state.BoostEndsMs.GetValueOrDefault(type))
                    + (long)count * MaterialCatalog.GeneratorBoostMs;
                break;
        }
        return new HangarResult(HangarError.None, LoadoutChanged: MaterialCatalog.IsTimed(type) && !wasOn);
    }

    /// <summary>
    /// The damage factor of a laser shot that uses <paramref name="rounds"/> rounds: <see cref="MaterialCatalog.BoostFactor"/>
    /// while strengthened rounds are left (they are counted off), otherwise 1. Sets <paramref name="used"/> when some were.
    /// </summary>
    public static float ConsumeLaserBoost(HangarState state, int rounds, out bool used)
    {
        used = rounds > 0 && state.LaserBoostRounds > 0;
        if (!used) return 1f;
        state.LaserBoostRounds = Math.Max(0, state.LaserBoostRounds - rounds);
        return MaterialCatalog.BoostFactor;
    }

    /// <summary>The damage factor of one rocket: <see cref="MaterialCatalog.BoostFactor"/> while strengthened rockets are left.</summary>
    public static float ConsumeRocketBoost(HangarState state)
    {
        if (state.RocketBoostRounds <= 0) return 1f;
        state.RocketBoostRounds--;
        return MaterialCatalog.BoostFactor;
    }

    /// <summary>
    /// Drops the generator boosts whose real time is up. Returns whether one ended (the ship's values change).
    /// </summary>
    public static bool ExpireBoosts(HangarState state)
    {
        var ended = false;
        foreach (var type in state.BoostEndsMs.Keys.ToList())
            if (!state.IsBoosted(type))
            {
                state.BoostEndsMs.Remove(type);
                ended = true;
            }
        return ended;
    }

    public static HangarResult BuyAmmo(HangarState state, AmmoType type, int count)
    {
        if (!AmmoCatalog.IsKnown(type)) return HangarError.UnknownAmmo;
        if (count < 1 || count > MaxAmmoPerPurchase || state.AmmoCount(type) + (long)count > MaxAmmo)
            return HangarError.InvalidCount;
        var price = AmmoCatalog.Get(type).PricePerRound * count;
        if (state.Credits < price) return HangarError.NotEnoughCredits;
        state.Credits -= price;
        state.Ammo[type] = state.AmmoCount(type) + count;
        return new HangarResult(HangarError.None, new Payment(Credits: price), $"ammo:{type}:{count}");
    }

    /// <summary>
    /// Chooses the laser ammunition for the next shots, or the rockets for the launchers. Allowed with none left:
    /// lasers then take another ammunition in stock, launchers wait.
    /// </summary>
    public static HangarResult SelectAmmo(HangarState state, AmmoType type)
    {
        switch (AmmoCatalog.KindOf(type))
        {
            case AmmoKind.Laser:
                state.SelectedAmmo = type;
                break;
            case AmmoKind.Rocket:
                state.SelectedRocket = type;
                break;
            case AmmoKind.Salvo:
                state.SelectedSalvo = type;
                break;
            default: // mines are laid, not selected
                return HangarError.UnknownAmmo;
        }
        return HangarError.None;
    }

    /// <summary>Takes up to <paramref name="wanted"/> of the selected rockets; returns how many there were.</summary>
    public static int ConsumeRockets(HangarState state, int wanted) =>
        AmmoCatalog.IsRocket(state.SelectedRocket) ? Take(state, state.SelectedRocket, wanted) : 0;

    /// <summary>Takes up to <paramref name="wanted"/> of the multi rocket launcher's selected rockets.</summary>
    public static int ConsumeSalvo(HangarState state, int wanted) =>
        AmmoCatalog.IsSalvo(state.SelectedSalvo) ? Take(state, state.SelectedSalvo, wanted) : 0;

    /// <summary>Takes up to <paramref name="wanted"/> rounds of <paramref name="type"/>; returns how many there were.</summary>
    public static int Take(HangarState state, AmmoType type, int wanted)
    {
        if (wanted <= 0) return 0;
        var left = state.AmmoCount(type);
        var taken = Math.Min(left, wanted);
        if (taken == left) state.Ammo.Remove(type);
        else state.Ammo[type] = left - taken;
        return taken;
    }

    /// <summary>
    /// Takes <paramref name="rounds"/> of the selected ammunition for one shot and returns its damage multiplier.
    /// When there are not enough, selects another laser ammunition that has enough (the weakest first) and takes
    /// those; when none has, returns 0: no shot.
    /// </summary>
    public static float ConsumeAmmo(HangarState state, int rounds)
    {
        if (!AmmoCatalog.IsLaser(state.SelectedAmmo)) state.SelectedAmmo = AmmoType.Standard; // only from a tampered save
        if (rounds <= 0) return AmmoCatalog.Get(state.SelectedAmmo).DamageMultiplier;
        if (state.AmmoCount(state.SelectedAmmo) < rounds)
        {
            var other = AmmoCatalog.Lasers.FirstOrDefault(type => state.AmmoCount(type) >= rounds);
            if (other == default) return 0f;
            state.SelectedAmmo = other;
        }
        var type = state.SelectedAmmo;
        var left = state.AmmoCount(type);
        if (left == rounds) state.Ammo.Remove(type);
        else state.Ammo[type] = left - rounds;
        return AmmoCatalog.Get(type).DamageMultiplier;
    }

    /// <summary>
    /// Turns firing on its own while attacking on or off for the rocket launcher (<paramref name="launcher"/> 1) or
    /// the multi rocket launcher (2). Off, it fires only when the pilot launches (Space).
    /// </summary>
    public static HangarResult SetAutomation(HangarState state, int launcher, bool on)
    {
        if (launcher == 1) state.AutoRockets = on;
        else if (launcher == 2) state.AutoSalvo = on;
        else return HangarError.UnknownItem;
        return HangarError.None;
    }

    // ---- Pet ----

    /// <summary>Buys the pet (once). It starts at level 0, without modules, in the hangar.</summary>
    public static HangarResult BuyPet(HangarState state)
    {
        if (state.Pet is not null) return HangarError.AlreadyOwned;
        if (state.Credits < PetCatalog.Price) return HangarError.NotEnoughCredits;
        state.Credits -= PetCatalog.Price;
        state.Pet = new OwnedPet();
        return new HangarResult(HangarError.None, new Payment(Credits: PetCatalog.Price), "pet");
    }

    /// <summary>Raises the pet a level: more hull, and now and then another slot.</summary>
    public static HangarResult UpgradePet(HangarState state)
    {
        if (state.Pet is not { } pet) return HangarError.NoPet;
        if (pet.Level >= PetCatalog.MaxLevel) return HangarError.MaxLevel;
        var cost = PetUpgradeCost(pet.Level, state);
        if (state.Credits < cost) return HangarError.NotEnoughCredits;
        state.Credits -= cost;
        pet.Level++;
        Upgraded(state);
        return new HangarResult(HangarError.None, new Payment(Credits: cost), $"upgrade-pet:{pet.Level}");
    }

    /// <summary>Buys a pet module (once); it goes into a free module slot if there is one.</summary>
    public static HangarResult BuyPetModule(HangarState state, PetModule module)
    {
        if (state.Pet is not { } pet) return HangarError.NoPet;
        if (!PetCatalog.IsKnown(module)) return HangarError.UnknownItem;
        if (pet.Modules.Contains(module)) return HangarError.AlreadyOwned;
        var price = PetCatalog.ModulePrice(module);
        if (state.Credits < price) return HangarError.NotEnoughCredits;
        state.Credits -= price;
        pet.Modules.Add(module);
        if (pet.Fitted.Count < PetCatalog.ModuleSlots(pet.Level)) pet.Fitted.Add(module);
        return new HangarResult(HangarError.None, new Payment(Credits: price), $"pet-module:{module}");
    }

    /// <summary>Puts a module bought into a free module slot, or (<paramref name="fit"/> false) takes it out.</summary>
    public static HangarResult FitPetModule(HangarState state, PetModule module, bool fit)
    {
        if (state.Pet is not { } pet) return HangarError.NoPet;
        if (!pet.Modules.Contains(module)) return HangarError.NotOwned;
        if (!fit)
        {
            if (!pet.Fitted.Remove(module)) return HangarError.NotEquipped;
            if (pet.ActiveModule == module) pet.ActiveModule = PetModule.None;
            return HangarError.None;
        }
        if (pet.Fitted.Contains(module)) return HangarError.AlreadyEquipped;
        if (pet.Fitted.Count >= PetCatalog.ModuleSlots(pet.Level)) return HangarError.NoFreeSlot;
        pet.Fitted.Add(module);
        return HangarError.None;
    }

    /// <summary>Chooses what the pet does: one of its fitted modules, or <see cref="PetModule.None"/> (it follows).</summary>
    public static HangarResult SetPetModule(HangarState state, PetModule module)
    {
        if (state.Pet is not { } pet) return HangarError.NoPet;
        if (module != PetModule.None && !pet.Fitted.Contains(module)) return HangarError.NotEquipped;
        pet.ActiveModule = module;
        return HangarError.None;
    }

    /// <summary>Chooses what the collecting pet picks up.</summary>
    public static HangarResult SetPetCollect(HangarState state, PetCollectGroup groups)
    {
        if (state.Pet is not { } pet) return HangarError.NoPet;
        pet.CollectGroups = groups & PetCollectGroup.All;
        return HangarError.None;
    }

    /// <summary>
    /// Fits a laser or shield generator to the pet in configuration <paramref name="config"/> of
    /// <paramref name="ship"/> (every ship has its own pet layout), in a free slot of its kind. On that ship or its
    /// drones there it is in use and refused.
    /// </summary>
    public static HangarResult EquipPet(HangarState state, int itemId, int config, ShipType? ship = null)
    {
        if (!HangarState.IsValidConfig(config)) return HangarError.InvalidCount;
        if (state.Pet is not { } pet) return HangarError.NoPet;
        var on = ShipFor(state, ship);
        if (!state.Owns(on)) return HangarError.NotOwned;
        if (state.FindItem(itemId) is not { } item) return HangarError.NotOwned;
        var category = ItemCatalog.Get(item.Type).Category;
        if (!PetCatalog.Carries(category)) return HangarError.NotForDrone;
        if (item.IsTakenIn(on, config)) return HangarError.AlreadyEquipped;
        var used = state.ItemsOnPet(on, config).Count(other => ItemCatalog.Get(other.Type).Category == category);
        if (used >= PetCatalog.SlotsFor(category, pet.Level)) return HangarError.NoFreeSlot;
        item.Place(config, on, pet: true);
        return HangarError.None;
    }

    /// <summary>Takes an item off the pet in configuration <paramref name="config"/> of <paramref name="ship"/>.</summary>
    public static HangarResult UnequipPet(HangarState state, int itemId, int config, ShipType? ship = null)
    {
        if (!HangarState.IsValidConfig(config)) return HangarError.InvalidCount;
        var on = ShipFor(state, ship);
        if (state.FindItem(itemId) is not { } item) return HangarError.NotOwned;
        if (!item.IsOnPet(on, config)) return HangarError.NotEquipped;
        item.TakeOff(config, on);
        return HangarError.None;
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
        HangarError.NotEnoughEter => "Eterin yetmiyor.",
        HangarError.SellLocked => "Satış kilitli; önce şifreni gir.",
        HangarError.NoMineLayer => "Gemide mayın bırakıcı yok (mağaza: Silahlar ▸ Mayın Bırakıcı).",
        HangarError.NotReady => "Mayın bırakıcı henüz hazır değil.",
        HangarError.NoRounds => "Bu cephaneden kalmadı (mağaza: Cephane).",
        HangarError.InSafeZone => "İstasyonun güvenli bölgesinde olmaz.",
        HangarError.NoExtra => "Bu ekstra gemine takılı değil.",
        HangarError.NoSuchMap => "Böyle bir harita yok.",
        HangarError.SameMap => "Zaten bu haritadasın.",
        HangarError.NoHangar => "Bu istasyonda hangar yok: donanım değiştirilemez.",
        HangarError.NoTeleport => "Korsan haritalarına ve oradan dışarı ışınlanılamaz.",
        HangarError.NotAtOutpost => "Korsan hammaddeleri yalnızca 5-2'deki karakolda Enerjiye çevrilir.",
        HangarError.NotAtTradePost => "Hammaddeler istasyonda satılır.",
        HangarError.CannotBoost => "Bu hammadde hiçbir şeyi güçlendirmez.",
        HangarError.NotForSale => "Gemiler satılamaz.",
        HangarError.NoPet => "Petin yok; mağazanın Pet bölümünden alabilirsin.",
        HangarError.PetTooFar => $"Hammadde aktarmak için petin dışarıda ve en fazla {PetCatalog.TransferRange:0} m yakınında olmalı.",
        HangarError.HoldFull => "Aktarılacak depoda yer yok.",
        HangarError.NotEnoughSkillPoints => "Yeterli yetenek puanın yok.",
        HangarError.QuestUnavailable => $"Bu görev alınamaz (en fazla {Progression.QuestCatalog.MaxActive} görev birden alınır, biten görev yeniden alınmaz).",
        HangarError.QuestNotActive => "Bu görevi almamışsın.",
        HangarError.QuestNotDone => "Görev henüz tamamlanmadı.",
        HangarError.PetNotReady => "Pet onarılıyor; biraz sonra yeniden çıkarabilirsin.",
        _ => "İşlem yapılamadı.",
    };
}
