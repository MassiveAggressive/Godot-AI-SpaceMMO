using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Tests;

public class LoadoutRulesTests
{
    private const long Rich = 10_000_000;

    private static List<int> Buy(HangarState state, ItemType type, int count)
    {
        Assert.True(HangarRules.BuyItem(state, type, count).Ok);
        return state.Items.TakeLast(count).Select(item => item.Id).ToList();
    }

    [Fact]
    public void Things_go_wherever_there_is_room()
    {
        var state = Hangars.VeteranWithHelpers(Rich); // a Bastion: two of seven weapon slots in use
        HangarRules.BuyDrone(state, DroneType.Sentinel, 1);
        HangarRules.BuyPet(state);
        HangarRules.BuyPetModule(state, PetModule.Collect);
        var (drone, pet) = (state.Drones[0], state.Pets[0]);
        var petSlots = PetCatalog.LaserSlots(state.PetLevel);
        var lasers = Buy(state, ItemType.Laser2, 5 + 2 + petSlots + 1);

        // All in one go, the lasers named first: the drone, the pet and the module still come before them.
        var keys = lasers.Concat([LoadoutRules.ModuleKey(PetModule.Collect), pet.Id, drone.Id]).ToList();
        var result = LoadoutRules.PutOn(state, keys);

        Assert.True(result.Ok);
        Assert.True(result.LoadoutChanged);
        Assert.Equal(7, state.ItemsOn(state.ActiveShip).Count());
        Assert.Equal(2, state.ItemsOnDrone(drone.Id, state.ActiveShip).Count());
        Assert.Equal(petSlots, state.ItemsOnPet(state.ActiveShip).Count());
        Assert.Same(pet, state.ActivePet);
        Assert.Contains(PetModule.Collect, pet.Fitted);
        Assert.Single(state.Items, item => item.IsStored); // the one too many
    }

    [Fact]
    public void Aimed_at_the_drones_lasers_fill_them_before_the_ship()
    {
        var state = Hangars.VeteranWithHelpers(Rich); // a Bastion: two of seven weapon slots in use
        HangarRules.BuyDrone(state, DroneType.Sentinel, 2);
        LoadoutRules.PutOn(state, state.Drones.Select(drone => drone.Id).ToList());
        var ship = state.ActiveShip;
        var launcher = Buy(state, ItemType.RocketLauncher1, 1);
        var lasers = Buy(state, ItemType.Laser2, 5);

        Assert.True(LoadoutRules.PutOn(state, [.. launcher, .. lasers], LoadoutRules.Drones).Ok);

        // Two drones of two slots; the fifth laser and the launcher, which drones do not carry, go to the ship.
        Assert.All(state.Drones, drone => Assert.Equal(2, state.ItemsOnDrone(drone.Id, ship).Count()));
        Assert.True(state.FindItem(launcher[0])!.IsIn(ship));
        Assert.Equal(4, state.ItemsOn(ship).Count());
        // Already on the drones: nothing moves.
        Assert.False(LoadoutRules.PutOn(state, lasers.Take(4).ToList(), LoadoutRules.Drones).Ok);
    }

    [Fact]
    public void A_place_named_fills_first_and_what_is_in_use_moves_only_there()
    {
        var state = Hangars.VeteranWithHelpers(Rich);
        HangarRules.BuyDrone(state, DroneType.Sentinel, 1);
        var drone = state.Drones[0].Id;
        LoadoutRules.PutOn(state, [drone]);
        var fitted = state.ItemsOn(state.ActiveShip).Select(item => item.Id).ToList();
        var bought = Buy(state, ItemType.Laser2, 2);

        Assert.True(LoadoutRules.PutOn(state, [bought[0]], drone).Ok);
        Assert.True(state.FindItem(bought[0])!.IsOnDrone(drone, state.ActiveShip));
        // In use on the ship: "anywhere" leaves it, the drone's last slot takes one of the two.
        Assert.Equal(HangarError.AlreadyEquipped, LoadoutRules.PutOn(state, fitted).Error);
        Assert.True(LoadoutRules.PutOn(state, fitted, drone).Ok);
        Assert.True(state.FindItem(fitted[0])!.IsOnDrone(drone, state.ActiveShip));
        Assert.True(state.FindItem(fitted[1])!.IsIn(state.ActiveShip));
        // The drone is full: a free one goes to the ship, and one moves back when the ship is named.
        Assert.True(LoadoutRules.PutOn(state, [bought[1]], drone).Ok);
        Assert.True(state.FindItem(bought[1])!.IsIn(state.ActiveShip));
        Assert.True(LoadoutRules.PutOn(state, [fitted[0]], LoadoutRules.ShipItself).Ok);
        Assert.True(state.FindItem(fitted[0])!.IsIn(state.ActiveShip));
    }

    [Fact]
    public void Only_the_ship_takes_launchers_and_a_weak_ship_no_helpers()
    {
        var state = Hangars.VeteranWithHelpers(Rich);
        HangarRules.BuyDrone(state, DroneType.Sentinel, 1);
        HangarRules.BuyPet(state);
        var (drone, pet) = (state.Drones[0].Id, state.Pets[0].Id);
        LoadoutRules.PutOn(state, [drone, pet]);
        var launchers = Buy(state, ItemType.RocketLauncher1, 6);

        Assert.True(LoadoutRules.PutOn(state, launchers, drone).Ok);
        Assert.Equal(5, launchers.Count(id => state.FindItem(id)!.IsIn(state.ActiveShip)));
        Assert.Equal(HangarError.NoFreeSlot, LoadoutRules.PutOn(state, [launchers[5]]).Error);

        Assert.Equal(HangarError.ShipTooWeak, LoadoutRules.PutOn(state, [drone], ship: ShipType.Starter).Error);
        Assert.Equal(HangarError.ShipTooWeak, LoadoutRules.PutOn(state, [pet], ship: ShipType.Starter).Error);
        Assert.Equal(HangarError.AlreadyEquipped, LoadoutRules.WhyNot(state, drone).Error);
        state.Skills.Xp.Remove(SkillType.Laser);
        state.Items.Add(new OwnedItem { Id = 9999, Type = ItemType.Laser5, At = Hangars.Home });
        const int strong = 9999;
        Assert.Equal(HangarError.SkillTooLow, LoadoutRules.WhyNot(state, strong, ShipType.Starter).Error);
    }

    [Fact]
    public void Things_come_off_together()
    {
        var state = Hangars.VeteranWithHelpers(Rich);
        HangarRules.BuyDrone(state, DroneType.Spark, 2);
        HangarRules.BuyPet(state);
        HangarRules.BuyPetModule(state, PetModule.Defense);
        var pet = state.Pets[0];
        var module = LoadoutRules.ModuleKey(PetModule.Defense);
        LoadoutRules.PutOn(state, [.. state.Drones.Select(drone => drone.Id), pet.Id, module]);
        var onDrone = Buy(state, ItemType.Laser2, 1)[0];
        LoadoutRules.PutOn(state, [onDrone], state.Drones[0].Id);
        var onShip = state.ItemsOn(state.ActiveShip).First().Id;

        Assert.True(LoadoutRules.TakeOff(state, [pet.Id, module, state.Drones[0].Id, onShip]).Ok);
        Assert.Null(state.ActivePet);
        Assert.Empty(pet.Fitted);
        Assert.Equal(1, state.Here().PetModules[PetModule.Defense]);
        Assert.Equal([state.Drones[1].Id], state.DronesOf(state.ActiveShip).Select(drone => drone.Id));
        Assert.True(state.FindItem(onDrone)!.IsStored);
        Assert.True(state.FindItem(onShip)!.IsStored);
        Assert.Equal(HangarError.NotEquipped, LoadoutRules.TakeOff(state, [pet.Id, module]).Error);
    }
}
