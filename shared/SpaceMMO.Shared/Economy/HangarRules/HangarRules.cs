using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Every change to a <see cref="HangarState"/>: buying, fitting (to ships, drones and the pet),
/// ammunition. Every ship has one layout of its own.
/// Items are a shared pool: fitting one to a ship does not take it off the other ships. The server applies them;
/// the client uses the same checks to enable its buttons. Whether the pilot is at the station (needed for all but
/// buying and ammunition) is the server's check, not part of these rules.
/// </summary>
public static class HangarRules
{
    /// <summary>Most items one purchase can buy; the inventory itself has no limit.</summary>
    public const int MaxItemsPerPurchase = 100;
    public const int MaxAmmoPerPurchase = 10_000;
    public const int MaxAmmo = 1_000_000;
    /// <summary>Most drones any ship takes (each model's own: <see cref="ShipStats.DroneBays"/>); a pilot may own as many as it likes.</summary>
    public const int MaxDronesPerShip = 10;
    public const int MaxShips = 100;
    /// <summary>A sold drone or item brings back this share of its price (in the currency it was bought with).</summary>
    public const float DroneSellShare = 0.5f;

    /// <summary>The refusal when the pilot's skills do not meet <paramref name="needs"/> (null: they do).</summary>
    internal static HangarResult? Locked(HangarState state, IReadOnlyList<Requirement> needs) =>
        Requirements.Missing(state.Skills, needs) is { } missing
            ? new HangarResult(HangarError.SkillTooLow, Missing: missing)
            : null;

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

    /// <summary>Items in slots of the same kind as <paramref name="item"/> on <paramref name="ship"/>.</summary>
    public static int UsedSlots(HangarState state, ShipId ship, ItemStats item) =>
        state.ItemsOn(ship).Count(other => ItemCatalog.Get(other.Type).Slot == item.Slot);

    /// <summary>Buys a ship, also one more of a model the pilot has already. It comes without drones or the pet.</summary>
    public static HangarResult BuyShip(HangarState state, ShipType ship)
    {
        if (!ShipCatalog.IsPlayerShip(ship)) return HangarError.UnknownShip;
        if (state.Ships.Count >= MaxShips) return HangarError.TooManyShips;
        if (Locked(state, Requirements.For(ship)) is { } locked) return locked;
        var price = ShipCatalog.Get(ship).Price;
        if (state.Credits < price) return HangarError.NotEnoughCredits;
        state.Credits -= price;
        state.AddShip(ship);
        return new HangarResult(HangarError.None, new Payment(Credits: price), $"ship:{ship}");
    }

    public static HangarResult ActivateShip(HangarState state, ShipId ship)
    {
        if (!state.Owns(ship)) return HangarError.NotOwned;
        if (state.ActiveShip == ship) return HangarError.None;
        if (Locked(state, Requirements.For(state.TypeOf(ship))) is { } locked) return locked;
        state.ActiveShip = ship;
        return new HangarResult(HangarError.None, LoadoutChanged: true);
    }

    /// <summary>
    /// What would go with <paramref name="ship"/> (default: the active one) if it were destroyed now: the ship and
    /// everything fitted to it, the drones that fly and its pet with what they carry. Changes nothing.
    /// </summary>
    public static ShipLoss LossOf(HangarState state, ShipId? ship = null)
    {
        var on = ShipFor(state, ship);
        var drones = state.FlyingDronesOf(on).ToList();
        return new ShipLoss
        {
            Ship = on,
            Type = state.TypeOf(on),
            ShipDrones = state.DronesOf(on).Select(drone => drone.Id).ToList(),
            Drones = drones,
            Items = state.Items.Where(item => item.IsIn(on) || item.IsOnPet(on)
                || (item.DroneIn(on) is { } id && drones.Exists(drone => drone.Id == id))).ToList(),
            Pet = state.PetOf(on) is { } pet
                ? new OwnedPet { Id = pet.Id, Fitted = [.. pet.Fitted], ActiveModule = pet.ActiveModule, CollectGroups = pet.CollectGroups }
                : null,
        };
    }

    /// <summary>
    /// <see cref="LossOf"/> without the lasers <see cref="HangarState.GiveStarterShip"/> would replace for free: what
    /// the pilot would really be short of, and the insurance counts.
    /// </summary>
    public static ShipLoss PaidLossOf(HangarState state, ShipId? ship = null)
    {
        var loss = LossOf(state, ship);
        var left = state.Items.Except(loss.Items).ToList();
        var starters = state.Ships.Where(owned => owned.Type == ShipType.Starter && owned.Id != loss.Ship).ToList();
        if (starters.Exists(starter => left.Exists(item => item.IsIn(starter.Id)))) return loss;
        var spare = state.StarterPicks(left.Where(item => starters.Count == 0 || !item.IsTakenIn(starters[0].Id)));
        RemoveReplaced(loss, HangarState.StarterLasers - spare.Count);
        return loss;
    }

    private static void RemoveReplaced(ShipLoss loss, int given)
    {
        for (; given > 0; given--)
            if (loss.Items.Find(item => item.Type == ItemType.Laser1) is { } replaced) loss.Items.Remove(replaced);
    }

    /// <summary>
    /// The active ship was destroyed: it is lost with everything on it (<see cref="LossOf"/>) and in its and the pet's
    /// holds. Other ships, items not in use on it, drones that did not fly and pets not put with it are safe in the hangar. The insurance pays
    /// (<see cref="Insurance"/>), the loss is kept to buy again, and the pilot goes on with its strongest ship
    /// that is armed, or a starter ship (<see cref="HangarState.GiveStarterShip"/>). The reference names what was lost.
    /// </summary>
    public static HangarResult LoseShip(HangarState state)
    {
        var loss = LossOf(state);
        var reference = "death:" + string.Join(',', new[] { loss.Type.ToString() }
            .Concat(loss.Items.GroupBy(item => item.Type).Select(group => $"{group.Key}x{group.Count()}"))
            .Concat(loss.Drones.GroupBy(drone => drone.Type).Select(group => $"{group.Key}x{group.Count()}"))
            .Concat(loss.Pet is null ? [] : ["pet"]));
        state.Ships.RemoveAll(owned => owned.Id == loss.Ship);
        state.Items.RemoveAll(loss.Items.Contains);
        foreach (var drone in loss.Drones) RemoveDrone(state, drone);
        if (loss.Pet is { } pet)
        {
            state.Pets.RemoveAll(owned => owned.Id == pet.Id);
            foreach (var owned in state.Ships.Where(owned => owned.Pet == pet.Id)) owned.Pet = 0;
        }
        state.TakeOffWhatIsGone();
        state.Materials.Clear();

        // Lasers given for free replace as many lost ones: those are neither paid nor to be bought again.
        RemoveReplaced(loss, state.GiveStarterShip());
        state.ActiveShip = state.Ships.Where(ship => IsReady(state, ship)).MaxBy(ship => ShipCatalog.Get(ship.Type).Price)!.Id;

        var insured = Insurance.For(Insurance.ValueOf(loss));
        if (!insured.IsNone)
        {
            state.Credits += insured.Credits;
            state.Eter += insured.Eter;
            loss.Id = state.NextItemId++;
            loss.InsuredCredits = insured.Credits;
            loss.InsuredEter = insured.Eter;
            state.Losses.Add(loss);
            if (state.Losses.Count > HangarState.MaxLosses) state.Losses.RemoveAt(0);
        }
        return new HangarResult(HangarError.None, -insured, reference, LoadoutChanged: true);
    }

    /// <summary>Whether a ship can go on after a loss: the pilot may fly it and it has a weapon that works (the starter always).</summary>
    private static bool IsReady(HangarState state, OwnedShip ship) =>
        ship.Type == ShipType.Starter
        || (Requirements.Meets(state.Skills, Requirements.For(ship.Type))
            && state.WorkingItems(ship.Id).Any(item => item.IsIn(ship.Id) && ItemCatalog.Get(item.Type) is { IsLaser: true } or { IsLauncher: true }));

    /// <summary>What buying a loss again costs, at shop prices: all of it (but for the starter ship, given anew).</summary>
    public static Payment RebuyPrice(HangarState state, ShipLoss loss) =>
        Insurance.Sum(state.Owns(loss.Ship) ? 0 : ShipCatalog.Get(loss.Type).Price, loss.Items, loss.Drones,
            loss.Pet is { } pet ? Insurance.PetPrice(pet) : 0);

    /// <summary>
    /// Buys everything of a loss again and puts it back where it was: the ship, its items, drones and pet, all or nothing;
    /// the ship is the one flown then. What was fitted to that ship meanwhile (on it or the pet) goes to the inventory;
    /// places on other ships taken since stay as they are. That the ship is at a base station is the server's check.
    /// </summary>
    public static HangarResult Rebuy(HangarState state, int lossId)
    {
        if (state.Losses.Find(entry => entry.Id == lossId) is not { } loss) return HangarError.NotOwned;
        if (Locked(state, [.. Requirements.For(loss.Type), .. loss.Items.SelectMany(item => Requirements.For(item.Type)),
                .. loss.Drones.SelectMany(drone => Requirements.For(drone.Type)),
                .. loss.Pet is null ? [] : Requirements.Pet]) is { } locked) return locked;
        var price = RebuyPrice(state, loss);
        if (state.Credits < price.Credits) return HangarError.NotEnoughCredits;
        if (state.Eter < price.Eter) return HangarError.NotEnoughEter;
        state.Credits -= price.Credits;
        state.Eter -= price.Eter;
        state.Losses.Remove(loss);

        var ship = state.FindShip(loss.Ship);
        if (ship is null) state.Ships.Add(ship = new OwnedShip { Id = loss.Ship, Type = loss.Type });
        var bays = ShipCatalog.Get(ship.Type);
        state.Drones.AddRange(loss.Drones);
        ship.Drones = loss.ShipDrones.Concat(ship.Drones).Where(id => state.FindDrone(id) is not null).Distinct().Take(bays.DroneBays).ToList();
        if (loss.Pet is { } pet)
        {
            state.Pets.Add(pet);
            state.TrimPetModules();
            if (bays.PetBay) ship.Pet = pet.Id;
        }
        state.TakeOffWhatIsGone();
        foreach (var item in state.Items.Where(item => item.IsIn(loss.Ship) || (loss.Pet is not null && item.IsOnPet(loss.Ship))))
            item.TakeOff(loss.Ship);
        var places = InFitOrder(loss.Items.SelectMany(item => item.Fits.Select(fit => (item, fit))));
        foreach (var item in loss.Items)
        {
            item.Fits = [];
            state.Items.Add(item);
        }
        foreach (var (item, place) in places) // refused where the ship, the drone or the slot is gone
        {
            PutAlong(state, place);
            _ = place.Pet ? EquipPet(state, item.Id, place.Ship)
                : place.Drone > 0 ? EquipDrone(state, item.Id, place.Drone, place.Ship)
                : Equip(state, item.Id, place.Ship);
        }
        state.ActiveShip = loss.Ship;
        return new HangarResult(HangarError.None, price, $"rebuy:{loss.Type}:{loss.Id}", LoadoutChanged: true);
    }

    /// <summary>
    /// Kept places in the order they were fitted, so that putting the items back leaves the same ones online; those kept
    /// before there was an order the strongest first.
    /// </summary>
    private static List<(OwnedItem Item, ItemFit Fit)> InFitOrder(IEnumerable<(OwnedItem Item, ItemFit Fit)> places) =>
        places.OrderBy(place => place.Fit.Order).ThenByDescending(place => ItemCatalog.Get(place.Item.Type).Power).ToList();

    /// <summary>Puts the drone or a pet an item was on with that ship again, if it is owned and the ship has room.</summary>
    private static void PutAlong(HangarState state, ItemFit place)
    {
        if (state.FindShip(place.Ship) is not { } ship) return;
        var stats = ShipCatalog.Get(ship.Type);
        if (place.Pet)
        {
            // Which pet it was is not kept with an item: any will do, one that is with no ship first.
            if (ship.Pet == 0 && stats.PetBay)
                ship.Pet = state.Pets.OrderBy(pet => state.Ships.Exists(owned => owned.Pet == pet.Id)).FirstOrDefault()?.Id ?? 0;
        }
        else if (place.Drone > 0 && state.FindDrone(place.Drone) is not null && !ship.Drones.Contains(place.Drone)
                 && ship.Drones.Count < stats.DroneBays) ship.Drones.Add(place.Drone);
    }

    /// <summary>A drone sold or lost: gone from every ship it was put with.</summary>
    private static void RemoveDrone(HangarState state, OwnedDrone drone)
    {
        state.Drones.Remove(drone);
        foreach (var ship in state.Ships) ship.Drones.Remove(drone.Id);
    }

    /// <summary>
    /// Puts a drone with <paramref name="ship"/> (<paramref name="on"/>) or takes it off again, back to the hangar; what it
    /// carried for that ship goes to the inventory then. <paramref name="droneId"/> 0: every drone there is room for,
    /// those with the most slots first, or all off. Other ships keep it: only one ship flies at a time. Weak ships take none
    /// (<see cref="ShipStats.DroneBays"/>).
    /// </summary>
    public static HangarResult SetShipDrone(HangarState state, int droneId, bool on, ShipId? ship = null)
    {
        var id = ShipFor(state, ship);
        if (state.FindShip(id) is not { } owned) return HangarError.NotOwned;
        if (droneId != 0 && state.FindDrone(droneId) is null) return HangarError.NotOwned;
        if (on)
        {
            var bays = ShipCatalog.Get(owned.Type).DroneBays;
            if (bays == 0) return HangarError.ShipTooWeak;
            if (droneId != 0 && owned.Drones.Contains(droneId)) return HangarError.AlreadyEquipped;
            if (owned.Drones.Count >= bays) return HangarError.TooManyOnShip;
            if (droneId != 0 && Locked(state, Requirements.For(state.FindDrone(droneId)!.Type)) is { } locked) return locked;
            var added = droneId != 0 ? [droneId]
                : state.Drones.Where(drone => !owned.Drones.Contains(drone.Id) && Requirements.Meets(state.Skills, Requirements.For(drone.Type)))
                    .OrderByDescending(drone => DroneCatalog.Get(drone.Type).Slots)
                    .Take(bays - owned.Drones.Count).Select(drone => drone.Id).ToList();
            if (added.Count == 0) return HangarError.NotOwned;
            foreach (var item in state.Items.Where(item => item.DroneIn(id) is { } was && added.Contains(was))) item.TakeOff(id);
            owned.Drones.AddRange(added);
        }
        else
        {
            var removed = droneId != 0 ? owned.Drones.Where(drone => drone == droneId).ToList() : owned.Drones.ToList();
            if (removed.Count == 0) return HangarError.DroneNotOnShip;
            foreach (var item in state.Items.Where(item => item.DroneIn(id) is { } was && removed.Contains(was))) item.TakeOff(id);
            owned.Drones.RemoveAll(removed.Contains);
        }
        return new HangarResult(HangarError.None, LoadoutChanged: Flies(state, id));
    }

    /// <summary>
    /// Puts pet <paramref name="petId"/> with <paramref name="ship"/> (<paramref name="on"/>), in place of the one there, whose
    /// lasers of that ship it takes over, or takes the ship's pet off again (whatever <paramref name="petId"/>); its lasers go
    /// to the inventory then. What a pet's hold carries and its modules stay in it, waiting in the hangar. Weak ships take none
    /// (<see cref="ShipStats.PetBay"/>).
    /// </summary>
    public static HangarResult SetShipPet(HangarState state, int petId, bool on, ShipId? ship = null)
    {
        var id = ShipFor(state, ship);
        if (state.FindShip(id) is not { } owned) return HangarError.NotOwned;
        if (!on)
        {
            if (owned.Pet == 0) return HangarError.PetNotOnShip;
            owned.Pet = 0;
            state.TakeOffWhatIsGone();
            return HangarError.None;
        }
        if (state.FindPet(petId) is null) return HangarError.NoPet;
        if (!ShipCatalog.Get(owned.Type).PetBay) return HangarError.ShipTooWeak;
        if (owned.Pet == petId) return HangarError.AlreadyEquipped;
        if (Locked(state, Requirements.Pet) is { } locked) return locked;
        owned.Pet = petId;
        return HangarError.None;
    }

    /// <summary>Buys <paramref name="count"/> of an item into storage (0 counts as one).</summary>
    public static HangarResult BuyItem(HangarState state, ItemType type, int count = 1)
    {
        if (!ItemCatalog.IsKnown(type)) return HangarError.UnknownItem;
        if (count == 0) count = 1;
        if (count < 1 || count > MaxItemsPerPurchase) return HangarError.InvalidCount;
        if (Locked(state, Requirements.For(type)) is { } locked) return locked;
        var stats = ItemCatalog.Get(type);
        var price = stats.Price * count;
        if (state.Balance(stats.Currency) < price) return NotEnough(stats.Currency);
        var paid = Pay(state, stats.Currency, price);
        for (var i = 0; i < count; i++) state.AddItem(type);
        return new HangarResult(HangarError.None, paid, count == 1 ? $"item:{type}" : $"item:{type}:{count}");
    }

    /// <summary>The ship a hangar command is for: <paramref name="ship"/> if given (edited without flying it), else the active one.</summary>
    private static ShipId ShipFor(HangarState state, ShipId? ship) => ship ?? state.ActiveShip;

    /// <summary>Whether a change to <paramref name="ship"/>'s layout changes what flies now.</summary>
    private static bool Flies(HangarState state, ShipId ship) => ship == state.ActiveShip;

    /// <summary>
    /// Fits an item to <paramref name="ship"/> (default: the active ship),
    /// in a free slot of its kind; one the ship's power or CPU does not feed stays offline there (<see cref="Fitting"/>). Other ships do not matter; on that ship's drones or pet it is in use and refused
    /// (an item is used once per ship).
    /// </summary>
    public static HangarResult Equip(HangarState state, int itemId, ShipId? ship = null)
    {
        var on = ShipFor(state, ship);
        if (!state.Owns(on)) return HangarError.NotOwned;
        if (state.FindItem(itemId) is not { } item) return HangarError.NotOwned;
        if (item.IsTakenIn(on)) return HangarError.AlreadyEquipped;
        if (Locked(state, Requirements.For(item.Type)) is { } locked) return locked;
        var stats = ItemCatalog.Get(item.Type);
        if (UsedSlots(state, on, stats) >= SlotsFor(state.TypeOf(on), stats)) return HangarError.NoFreeSlot;
        state.Fit(item, on);
        return new HangarResult(HangarError.None, LoadoutChanged: Flies(state, on));
    }

    /// <summary>
    /// Fits a laser to drone <paramref name="droneId"/>
    /// of <paramref name="ship"/> (every ship has its own drone layout). It may move from another of that ship's
    /// drones; on the ship itself or its pet there it is in use and refused.
    /// </summary>
    public static HangarResult EquipDrone(HangarState state, int itemId, int droneId, ShipId? ship = null)
    {
        var on = ShipFor(state, ship);
        if (!state.Owns(on)) return HangarError.NotOwned;
        if (state.FindItem(itemId) is not { } item || state.FindDrone(droneId) is not { } drone)
            return HangarError.NotOwned;
        if (!state.DronesOf(on).Contains(drone)) return HangarError.DroneNotOnShip;
        if (!DroneCatalog.Carries(ItemCatalog.Get(item.Type).Category)) return HangarError.NotForDrone;
        if (item.IsOnDrone(droneId, on) || item.IsIn(on) || item.IsOnPet(on))
            return HangarError.AlreadyEquipped;
        if (Locked(state, [.. Requirements.For(drone.Type), .. Requirements.For(item.Type)]) is { } locked) return locked;
        if (state.ItemsOnDrone(droneId, on).Count() >= DroneCatalog.Get(drone.Type).Slots)
            return HangarError.NoFreeSlot;
        state.Fit(item, on, droneId);
        return new HangarResult(HangarError.None, LoadoutChanged: Flies(state, on));
    }

    /// <summary>
    /// The drone an item dropped on the drones goes to for <paramref name="ship"/>:
    /// <paramref name="preferred"/> if it has a free slot, else the first drone that has one (0 if none), those that
    /// fly (<see cref="HangarState.FlyingDronesOf"/>) before the ship's others, where a laser does nothing.
    /// </summary>
    public static int DroneWithRoom(HangarState state, int preferred = 0, ShipId? ship = null)
    {
        var on = ShipFor(state, ship);
        bool HasRoom(OwnedDrone drone) => state.ItemsOnDrone(drone.Id, on).Count() < DroneCatalog.Get(drone.Type).Slots;
        var with = state.DronesOf(on).ToList();
        if (with.Find(drone => drone.Id == preferred) is { } wanted && HasRoom(wanted)) return wanted.Id;
        return state.FlyingDronesOf(on).Concat(with).FirstOrDefault(HasRoom)?.Id ?? 0;
    }

    /// <summary>
    /// Takes an item off <paramref name="ship"/> or its drones (other ships
    /// keep theirs).
    /// </summary>
    public static HangarResult Unequip(HangarState state, int itemId, ShipId? ship = null)
    {
        var on = ShipFor(state, ship);
        if (state.FindItem(itemId) is not { } item) return HangarError.NotOwned;
        if (item.FitOn(on) is not { Pet: false }) return HangarError.NotEquipped;
        item.TakeOff(on);
        return new HangarResult(HangarError.None, LoadoutChanged: Flies(state, on));
    }

    /// <summary>
    /// Empties <paramref name="ship"/>: every item comes off it, its drones
    /// and its pet (other ships keep theirs).
    /// </summary>
    public static HangarResult UnequipAll(HangarState state, ShipId? ship = null)
    {
        var on = ShipFor(state, ship);
        var items = state.Items.Where(item => item.IsTakenIn(on)).ToList();
        var modules = state.PetOf(on) is { Fitted.Count: > 0 } pet ? pet : null;
        if (items.Count == 0 && modules is null) return HangarError.NotEquipped;
        foreach (var item in items) item.TakeOff(on);
        // Every slot ends up empty, the pet's module slots included (modules are fitted on the pet itself).
        if (modules is not null)
        {
            foreach (var module in modules.Fitted) state.StorePetModule(module);
            modules.Fitted.Clear();
            modules.ActiveModule = PetModule.None;
        }
        return new HangarResult(HangarError.None, LoadoutChanged: items.Count > 0 && Flies(state, on));
    }

    /// <summary>What selling a drone of this kind brings back.</summary>
    public static long SellPrice(DroneType type) => (long)(DroneCatalog.Get(type).Price * DroneSellShare);

    /// <summary>Sells a drone for <see cref="SellPrice"/>; what it carried goes to the inventory.</summary>
    public static HangarResult SellDrone(HangarState state, int droneId)
    {
        if (state.FindDrone(droneId) is not { } drone) return HangarError.NotOwned;
        foreach (var item in state.Items) item.TakeOffDrone(droneId);
        RemoveDrone(state, drone);
        var price = SellPrice(drone.Type);
        state.Credits += price;
        return new HangarResult(HangarError.None, new Payment(Credits: -price), $"sell-drone:{drone.Type}", LoadoutChanged: true);
    }

    /// <summary>Keeps where every item is fitted, on every ship, drone and pet (replacing an older save).</summary>
    public static HangarResult SaveLayout(HangarState state)
    {
        state.SavedLayout = state.Items.Select(ItemPlacement.Of).ToList();
        return HangarError.None;
    }

    /// <summary>
    /// Puts every item back where <see cref="SaveLayout"/> kept it. Items bought since go to the inventory; drones and
    /// the pet are put with the ships they had items on; places on drones or ships no longer owned are left empty.
    /// </summary>
    public static HangarResult RestoreLayout(HangarState state)
    {
        if (state.SavedLayout is not { } saved) return HangarError.NothingSaved;
        var places = saved.GroupBy(place => place.Id).ToDictionary(group => group.Key, group => group.First());
        foreach (var item in state.Items) item.Fits.Clear();
        foreach (var (item, fit) in InFitOrder(state.Items.Where(item => places.ContainsKey(item.Id))
                     .SelectMany(item => places[item.Id].Fits.Select(fit => (item, fit)))))
        {
            // One place per ship; ships, drones and the pet no longer owned leave it in the inventory.
            if (!state.Owns(fit.Ship) || item.FitOn(fit.Ship) is not null) continue;
            PutAlong(state, fit);
            if (fit.Drone > 0 && !state.DronesOf(fit.Ship).Any(drone => drone.Id == fit.Drone)) continue;
            if (fit.Pet && state.PetOf(fit.Ship) is null) continue;
            state.Fit(item, fit.Ship, fit.Drone, fit.Pet);
        }
        return new HangarResult(HangarError.None, LoadoutChanged: true);
    }

    /// <summary>Buys <paramref name="count"/> drones (0 counts as one) into the hangar; <see cref="SetShipDrone"/> puts them with a ship.</summary>
    public static HangarResult BuyDrone(HangarState state, DroneType type, int count = 1)
    {
        if (!DroneCatalog.IsKnown(type)) return HangarError.UnknownItem;
        if (count == 0) count = 1;
        if (count < 1 || count > MaxItemsPerPurchase) return HangarError.InvalidCount;
        if (Locked(state, Requirements.For(type)) is { } locked) return locked;
        var price = DroneCatalog.Get(type).Price * count;
        if (state.Credits < price) return HangarError.NotEnoughCredits;
        state.Credits -= price;
        for (var i = 0; i < count; i++) state.AddDrone(type);
        return new HangarResult(HangarError.None, new Payment(Credits: price), count == 1 ? $"drone:{type}" : $"drone:{type}:{count}");
    }

    /// <summary>Buys a drone formation (once; it is chosen with <see cref="SelectFormation"/>).</summary>
    public static HangarResult BuyFormation(HangarState state, FormationType type)
    {
        if (type == FormationType.Default || !FormationCatalog.IsKnown(type)) return HangarError.UnknownItem;
        if (state.OwnsFormation(type)) return HangarError.AlreadyOwned;
        if (Locked(state, Requirements.For(type)) is { } locked) return locked;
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
        if (Locked(state, Requirements.For(type)) is { } locked) return locked;
        state.ActiveFormation = type;
        return new HangarResult(HangarError.None, LoadoutChanged: true);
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

    /// <summary>Whether a station buys this material: pirate materials only the outpost's (5-4).</summary>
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
            if (left > 0 && state.ActivePet is { } pet) Take(pet.Materials, sold, left);
        }
        if (credits == 0 && energy == 0) return HangarError.NotOwned;
        QuestRules.Progress(state.Quests, QuestGoal.SellMaterials, 0, unitsSold);
        state.Credits += credits;
        state.Energy += energy;
        return new HangarResult(HangarError.None, new Payment(Credits: -credits, Energy: -energy),
            credits > 0 || energy > 0 ? "sell-materials" : "");
    }

    /// <summary>Takes up to <paramref name="units"/> of a material from a hold; returns how many it still lacked.</summary>
    internal static int Take(Dictionary<MaterialType, int> hold, MaterialType type, int units)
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
        if (state.ActivePet is not { } pet) return NoActivePet(state);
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
    /// unit, titanium and xenon <see cref="MaterialCatalog.TimedBoostMs"/> of real time to the boost a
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
                    + (long)count * MaterialCatalog.TimedBoostMs;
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
    /// Drops the shield and speed boosts whose real time is up. Returns whether one ended (the ship's values change).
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
        if (Locked(state, Requirements.For(type)) is { } locked) return locked;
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
        if (Locked(state, Requirements.For(type)) is { } locked) return locked;
        switch (AmmoCatalog.KindOf(type))
        {
            case AmmoKind.Laser:
                state.SelectedAmmo = type;
                break;
            case AmmoKind.Rocket:
                state.SelectedRocket = type;
                break;
            default:
                return HangarError.UnknownAmmo;
        }
        return HangarError.None;
    }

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
        if (state.AmmoCount(state.SelectedAmmo) < rounds || !state.CanUse(state.SelectedAmmo))
        {
            var other = AmmoCatalog.Lasers.FirstOrDefault(type => state.AmmoCount(type) >= rounds && state.CanUse(type));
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
    /// Turns firing rockets on or off (<paramref name="what"/> 1): on, the loaded launchers fire on their own while the
    /// ship attacks; off, they keep their rockets.
    /// </summary>
    public static HangarResult SetAutomation(HangarState state, int what, bool on)
    {
        if (what != 1) return HangarError.UnknownItem;
        state.AutoRockets = on;
        return HangarError.None;
    }

    // ---- Pet ----

    /// <summary>The refusal when no pet goes with a ship: there is none at all, or none is put with it.</summary>
    private static HangarError NoActivePet(HangarState state) => state.Pets.Count == 0 ? HangarError.NoPet : HangarError.PetNotOnShip;

    /// <summary>Buys <paramref name="count"/> pets (0 counts as one), without modules, into the hangar; <see cref="SetShipPet"/> puts one with a ship.</summary>
    public static HangarResult BuyPet(HangarState state, int count = 1)
    {
        if (count == 0) count = 1;
        if (count < 1 || count > MaxItemsPerPurchase) return HangarError.InvalidCount;
        if (Locked(state, Requirements.Pet) is { } locked) return locked;
        var price = PetCatalog.Price * count;
        if (state.Credits < price) return HangarError.NotEnoughCredits;
        state.Credits -= price;
        for (var i = 0; i < count; i++) state.AddPet();
        return new HangarResult(HangarError.None, new Payment(Credits: price), count == 1 ? "pet" : $"pet:{count}");
    }

    /// <summary>Buys <paramref name="count"/> pet modules of a kind (0 counts as one) into the inventory; <see cref="FitPetModule"/> puts one in a pet.</summary>
    public static HangarResult BuyPetModule(HangarState state, PetModule module, int count = 1)
    {
        if (!PetCatalog.IsKnown(module)) return HangarError.UnknownItem;
        if (count == 0) count = 1;
        if (count < 1 || count > MaxItemsPerPurchase) return HangarError.InvalidCount;
        if (Locked(state, Requirements.For(module)) is { } locked) return locked;
        var price = PetCatalog.ModulePrice(module) * count;
        if (state.Credits < price) return HangarError.NotEnoughCredits;
        state.Credits -= price;
        state.StorePetModule(module, count);
        return new HangarResult(HangarError.None, new Payment(Credits: price), count == 1 ? $"pet-module:{module}" : $"pet-module:{module}:{count}");
    }

    /// <summary>
    /// Puts a spare module into a free module slot of the pet of <paramref name="ship"/> (each kind once), or
    /// (<paramref name="fit"/> false) takes it out. The pet keeps its modules whatever ship it is put with.
    /// </summary>
    public static HangarResult FitPetModule(HangarState state, PetModule module, bool fit, ShipId? ship = null)
    {
        if (state.PetOf(ShipFor(state, ship)) is not { } pet) return NoActivePet(state);
        if (!fit)
        {
            if (!pet.Fitted.Remove(module)) return HangarError.NotEquipped;
            state.StorePetModule(module);
            if (pet.ActiveModule == module) pet.ActiveModule = PetModule.None;
            return HangarError.None;
        }
        if (pet.Fitted.Contains(module)) return HangarError.AlreadyEquipped;
        if (state.PetModules.GetValueOrDefault(module) is var spare && spare <= 0) return HangarError.NotOwned;
        if (Locked(state, Requirements.For(module)) is { } locked) return locked;
        if (pet.Fitted.Count >= PetCatalog.ModuleSlots(state.PetLevel)) return HangarError.NoFreeSlot;
        if (spare == 1) state.PetModules.Remove(module);
        else state.PetModules[module] = spare - 1;
        pet.Fitted.Add(module);
        return HangarError.None;
    }

    /// <summary>Chooses what the active pet does: one of its fitted modules, or <see cref="PetModule.None"/> (it follows).</summary>
    public static HangarResult SetPetModule(HangarState state, PetModule module)
    {
        if (state.ActivePet is not { } pet) return NoActivePet(state);
        if (module != PetModule.None && !pet.Fitted.Contains(module)) return HangarError.NotEquipped;
        if (Locked(state, Requirements.For(module)) is { } locked) return locked;
        pet.ActiveModule = module;
        return HangarError.None;
    }

    /// <summary>Chooses what the active pet picks up when it collects.</summary>
    public static HangarResult SetPetCollect(HangarState state, PetCollectGroup groups)
    {
        if (state.ActivePet is not { } pet) return NoActivePet(state);
        pet.CollectGroups = groups & PetCollectGroup.All;
        return HangarError.None;
    }

    /// <summary>
    /// Fits a laser to the pet of
    /// <paramref name="ship"/> (every ship has its own pet layout), in a free slot of its kind. On that ship or its
    /// drones there it is in use and refused.
    /// </summary>
    public static HangarResult EquipPet(HangarState state, int itemId, ShipId? ship = null)
    {
        var on = ShipFor(state, ship);
        if (!state.Owns(on)) return HangarError.NotOwned;
        if (state.PetOf(on) is null) return NoActivePet(state);
        if (state.FindItem(itemId) is not { } item) return HangarError.NotOwned;
        var category = ItemCatalog.Get(item.Type).Category;
        if (!PetCatalog.Carries(category)) return HangarError.NotForDrone;
        if (item.IsTakenIn(on)) return HangarError.AlreadyEquipped;
        if (Locked(state, [.. Requirements.Pet, .. Requirements.For(item.Type)]) is { } locked) return locked;
        var used = state.ItemsOnPet(on).Count(other => ItemCatalog.Get(other.Type).Category == category);
        if (used >= PetCatalog.SlotsFor(category, state.PetLevel)) return HangarError.NoFreeSlot;
        state.Fit(item, on, pet: true);
        return HangarError.None;
    }

    /// <summary>Takes an item off the pet on <paramref name="ship"/>.</summary>
    public static HangarResult UnequipPet(HangarState state, int itemId, ShipId? ship = null)
    {
        var on = ShipFor(state, ship);
        if (state.FindItem(itemId) is not { } item) return HangarError.NotOwned;
        if (!item.IsOnPet(on)) return HangarError.NotEquipped;
        item.TakeOff(on);
        return HangarError.None;
    }

    /// <summary>A refusal in words, for the player (Turkish); <paramref name="missing"/> is the skill <see cref="HangarError.SkillTooLow"/> asks for.</summary>
    public static string Message(HangarError error, Requirement missing = default, SkillState? skills = null) => error switch
    {
        HangarError.SkillTooLow when SkillCatalog.IsKnown(missing.Skill) => $"{Requirements.Text(skills ?? new SkillState(), missing)}.",
        HangarError.SkillTooLow => "Yeteneğin buna yetmiyor.",
        HangarError.SkillClosed => "Bu yetenek henüz açık değil.",
        HangarError.NotEnoughFreeXp => "Serbest deneyimin yetmiyor.",
        HangarError.None => "",
        HangarError.NotEnoughCredits => "Yeterli kredin yok.",
        HangarError.UnknownShip => "Böyle bir gemi yok.",
        HangarError.UnknownItem => "Böyle bir eşya yok.",
        HangarError.UnknownAmmo => "Böyle bir cephane yok.",
        HangarError.AlreadyOwned => "Bu zaten sende.",
        HangarError.NotOwned => "Bu sende yok.",
        HangarError.NoFreeSlot => "Boş slot yok.",
        HangarError.AlreadyEquipped => "Bu eşya zaten takılı.",
        HangarError.NotEquipped => "Bu eşya takılı değil.",
        HangarError.MaxLevel => "Zaten en yüksek seviyede.",
        HangarError.InventoryFull => "Envanterde yer yok.",
        HangarError.InvalidCount => "Geçersiz miktar.",
        HangarError.NotDocked => "Bunun için üs istasyonunda olmalısın.",
        HangarError.NotAllowed => "Bu sunucuda izin verilmiyor.",
        HangarError.ShipDestroyed => "Gemin yok edilmişken olmaz.",
        HangarError.TooSoon => "Biraz bekle.",
        HangarError.NotForDrone => "Dronlara ve pete yalnızca lazer takılır.",
        HangarError.TooManyShips => $"En fazla {MaxShips} gemin olabilir.",
        HangarError.TooManyOnShip => $"Bu gemide dron için yer kalmadı (en fazla {MaxDronesPerShip}).",
        HangarError.ShipTooWeak => "Bu gemi dron ve pet taşıyamaz; daha güçlü bir gemi gerekir.",
        HangarError.DroneNotOnShip => "Bu dron o gemiye ekli değil.",
        HangarError.PetNotOnShip => "Bu gemide pet yok; üs istasyonunda envanterden geminin ekipman penceresine sürükleyerek ekleyebilirsin.",
        HangarError.NothingSaved => "Kayıtlı bir dizilim yok; önce Kaydet'e bas.",
        HangarError.NotEnoughEter => "Eterin yetmiyor.",
        HangarError.SellLocked => "Satış kilitli; önce şifreni gir.",
        HangarError.NoSuchMap => "Böyle bir harita yok.",
        HangarError.SameMap => "Zaten bu haritadasın.",
        HangarError.NoHangar => "Bu istasyonda hangar yok: donanım değiştirilemez.",
        HangarError.NotAtOutpost => "Korsan hammaddeleri yalnızca 5-4'teki karakolda Enerjiye çevrilir.",
        HangarError.NotAtTradePost => "Hammaddeler istasyonda satılır.",
        HangarError.CannotBoost => "Bu hammadde hiçbir şeyi güçlendirmez.",
        HangarError.NotForSale => "Gemiler satılamaz.",
        HangarError.NoPet => "Petin yok; mağazanın Pet bölümünden alabilirsin.",
        HangarError.PetTooFar => $"Hammadde aktarmak için petin dışarıda ve en fazla {PetCatalog.TransferRange:0} m yakınında olmalı.",
        HangarError.HoldFull => "Aktarılacak depoda yer yok.",
        HangarError.NoDepot => "Bu istasyonda depo, rafineri ve üretim yok; hepsi üslerde.",
        HangarError.NotEnoughMaterials => "İstasyon deposundaki hammadde buna yetmiyor.",
        HangarError.NoBlueprint => "Bunun planı sende yok.",
        HangarError.BlueprintInUse => "Bu plan başka bir işte kullanılıyor.",
        HangarError.NoJobSlot => "Başka iş başlatamazsın; önce süren işi bitir ve teslim al.",
        HangarError.NotEnoughParts => "Depodaki parçalar buna yetmiyor.",
        HangarError.NoSuchJob => "Böyle bir iş yok.",
        HangarError.JobNotDone => "İş henüz bitmedi.",
        HangarError.NotOriginal => "Kopya plan araştırılamaz ve kopyalanamaz.",
        HangarError.NotEnoughRuns => "Bu kopya o kadar üretime yetmiyor.",
        HangarError.NoResearchSlot => "Aynı anda tek araştırma ya da kopyalama yapılır; önce süreni bitir ve teslim al.",
        HangarError.TooManyCopies => $"En fazla {Industry.ResearchCatalog.MaxCopies} kopya planın olabilir.",
        HangarError.CannotDismantle => "Bu eşya sökülemez.",
        HangarError.AmmoFull => $"Bir cephaneden en fazla {MaxAmmo:N0} taşınır.",
        HangarError.QuestUnavailable => $"Bu görev alınamaz (en fazla {Progression.QuestCatalog.MaxActive} görev birden alınır, biten görev yeniden alınmaz).",
        HangarError.QuestNotActive => "Bu görevi almamışsın.",
        HangarError.QuestNotDone => "Görev henüz tamamlanmadı.",
        HangarError.PetNotReady => "Pet onarılıyor; biraz sonra yeniden çıkarabilirsin.",
        _ => "İşlem yapılamadı.",
    };
}
