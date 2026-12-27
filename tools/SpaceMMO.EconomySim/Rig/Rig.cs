using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.EconomySim;

/// <summary>
/// The ship a pilot of a <see cref="Career"/> fights or mines with, and what is on it. <see cref="Next"/> is what it would buy
/// next in the shop: the next ship of its line first, then stronger weapons, more and stronger drones, one by one; what a
/// purchase replaces is sold.
/// </summary>
internal sealed class Rig(bool miner)
{
    private static readonly ShipType[] Warships =
        [ShipType.Starter, ShipType.Lancer, ShipType.Bastion, ShipType.Falcon, ShipType.Titan, ShipType.Admiral];
    private static readonly ShipType[] MiningShips = [ShipType.Starter, ShipType.Mole, ShipType.Mule, ShipType.Mammoth];

    public bool Miner => miner;
    public ShipType Ship { get; private set; } = ShipType.Starter;
    public List<ItemType> Weapons { get; private set; } = Enumerable.Repeat(ItemType.Laser1, HangarState.StarterLasers).ToList();
    public List<(DroneType Type, List<ItemType> Lasers)> Drones { get; } = [];

    /// <summary>The lasers given for free: they sell for nothing.</summary>
    private int _free = HangarState.StarterLasers;

    public IReadOnlyList<ShipType> Line => miner ? MiningShips : Warships;
    public ItemCategory Weapon => miner ? ItemCategory.MiningLaser : ItemCategory.Laser;

    /// <summary>The next purchase: what it costs (less what the old one sells for) and how to make it; null: nothing better can be used yet.</summary>
    public (string What, Payment Cost, bool IsShip, Action Buy)? Next(SkillState skills)
    {
        var ship = Line.Last(type => Requirements.Meets(skills, Requirements.For(type)));
        if (ship != Ship) return (ShipCatalog.Get(ship).Name, new Payment(Credits: ShipCatalog.Get(ship).Price), true, () => Ship = ship);

        var slots = ShipCatalog.Get(Ship).WeaponSlots;
        foreach (var type in Usable(skills, Weapon))
        {
            if (Weapons.Count < slots && Feeds(Weapons.Append(type)))
                return (ItemCatalog.Get(type).Name, Price(type), false, () => Weapons.Add(type));
            var weakest = Weapons.Count == 0 ? -1 : Weapons.IndexOf(Weapons.MinBy(Rank));
            if (weakest >= 0 && Rank(Weapons[weakest]) < Rank(type) && Feeds(Weapons.Where((_, i) => i != weakest).Append(type)))
                return (ItemCatalog.Get(type).Name, Less(Price(type), Weapons[weakest]), false, () => Weapons[weakest] = Swap(Weapons[weakest], type));
        }

        var bays = Math.Min(ShipCatalog.Get(Ship).DroneBays, Requirements.DroneLimit(skills));
        if (bays == 0) return null;
        var laser = Usable(skills, ItemCategory.Laser).First();
        foreach (var drone in Drones)
        {
            if (drone.Lasers.Count < DroneCatalog.Get(drone.Type).Slots)
                return (ItemCatalog.Get(laser).Name, Price(laser), false, () => drone.Lasers.Add(laser));
            var weakest = drone.Lasers.IndexOf(drone.Lasers.MinBy(Rank));
            if (Rank(drone.Lasers[weakest]) < Rank(laser))
                return (ItemCatalog.Get(laser).Name, Less(Price(laser), drone.Lasers[weakest]), false, () => drone.Lasers[weakest] = laser);
        }
        var model = DroneCatalog.All.Last(type => Requirements.Meets(skills, Requirements.For(type)));
        var name = DroneCatalog.Get(model).Name;
        var price = DroneCatalog.Get(model).Price;
        if (Drones.Count < bays) return (name, new Payment(Credits: price), false, () => Drones.Add((model, [])));
        var worst = Drones.FindIndex(drone => drone.Type < model);
        return worst < 0 ? null
            : (name, new Payment(Credits: price - HangarRules.SellPrice(Drones[worst].Type)), false, () => Drones[worst] = (model, Drones[worst].Lasers));
    }

    /// <summary>The hangar of a pilot with these <paramref name="skills"/> flying it, put together by the game's own rules.</summary>
    public HangarState Build(SkillState skills, QuestState quests)
    {
        var state = HangarState.CreateStarter(0);
        state.Items.Clear();
        (state.Skills, state.Quests) = (skills, quests);
        (state.Credits, state.Eter) = (1_000_000_000, 1_000_000);
        if (Ship != ShipType.Starter)
        {
            Stage.Check(HangarRules.BuyShip(state, Ship));
            Stage.Check(HangarRules.ActivateShip(state, Ship));
        }
        foreach (var weapon in Weapons)
        {
            Stage.Check(HangarRules.BuyItem(state, weapon));
            Stage.Check(HangarRules.Equip(state, state.Items[^1].Id));
        }
        foreach (var (type, lasers) in Drones)
        {
            Stage.Check(HangarRules.BuyDrone(state, type));
            var drone = state.Drones[^1].Id;
            Stage.Check(HangarRules.SetShipDrone(state, drone, true));
            foreach (var laser in lasers)
            {
                Stage.Check(HangarRules.BuyItem(state, laser));
                Stage.Check(HangarRules.EquipDrone(state, state.Items[^1].Id, drone));
            }
        }
        var ammo = AmmoCatalog.Lasers.Last(state.CanUse);
        state.Ammo.Clear();
        state.Ammo[ammo] = AmmoRules.DefaultRounds;
        state.SelectedAmmo = ammo;
        return state;
    }

    public string Describe() => $"{ShipCatalog.Get(Ship).Name}: {Count(Weapons)}"
        + (Drones.Count == 0 ? "" : $" + {string.Join(", ", Drones.GroupBy(drone => drone.Type).Select(group => $"{group.Count()} {DroneCatalog.Get(group.Key).Name}"))} ({Count(Drones.SelectMany(drone => drone.Lasers))})");

    private static string Count(IEnumerable<ItemType> items) =>
        string.Join(", ", items.GroupBy(type => type).OrderByDescending(group => Rank(group.Key)).Select(group => $"{group.Count()} {ItemCatalog.Get(group.Key).Name.Split(' ')[0]}"));

    /// <summary>The models of a line the pilot may use, the strongest first.</summary>
    private static IEnumerable<ItemType> Usable(SkillState skills, ItemCategory line) =>
        ItemCatalog.In(line).Where(type => Requirements.Meets(skills, Requirements.For(type))).Reverse();

    /// <summary>Stronger is higher; a laser in a miner's slot is below every tool.</summary>
    private static int Rank(ItemType type) => (ItemCatalog.Get(type).IsMiningTool ? 100 : 0) + ItemCatalog.In(ItemCatalog.Get(type).Category).ToList().IndexOf(type);

    private bool Feeds(IEnumerable<ItemType> weapons)
    {
        var needs = weapons.Select(ItemCatalog.Get).ToList();
        return needs.Sum(item => item.Power) <= ShipCatalog.Get(Ship).Power && needs.Sum(item => item.Cpu) <= ShipCatalog.Get(Ship).Cpu;
    }

    private static Payment Price(ItemType type) => Payment.Of(ItemCatalog.Get(type).Currency, ItemCatalog.Get(type).Price);

    private Payment Less(Payment price, ItemType sold)
    {
        if (sold == ItemType.Laser1 && _free > 0) return price;
        var back = Payment.Of(ItemCatalog.Get(sold).Currency, ItemCatalog.Get(sold).Price / 2);
        return new Payment(Credits: price.Credits - back.Credits, Eter: price.Eter - back.Eter);
    }

    private ItemType Swap(ItemType sold, ItemType bought)
    {
        if (sold == ItemType.Laser1 && _free > 0) _free--;
        return bought;
    }
}
