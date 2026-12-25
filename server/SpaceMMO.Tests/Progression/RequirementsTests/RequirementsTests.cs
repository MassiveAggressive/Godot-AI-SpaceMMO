using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

/// <summary>What skills open, and that nothing else does.</summary>
public class RequirementsTests
{
    private static HangarState Rich()
    {
        var state = HangarState.CreateStarter(credits: 100_000_000);
        state.Eter = 1_000_000;
        return state;
    }

    [Fact]
    public void A_new_pilot_can_buy_only_the_first_laser_its_ammunition_and_ship()
    {
        var state = Rich();
        Assert.True(HangarRules.BuyItem(state, ItemType.Laser1).Ok);
        Assert.True(HangarRules.BuyAmmo(state, AmmoType.Standard, 100).Ok);
        foreach (var item in new[] { ItemType.Laser2, ItemType.Laser3, ItemType.Laser4, ItemType.RocketLauncher1, ItemType.RocketLauncher2 })
            Assert.Equal(HangarError.SkillTooLow, HangarRules.BuyItem(state, item).Error);
        foreach (var ammo in new[] { AmmoType.Dense, AmmoType.Plasma, AmmoType.Rocket1 })
        {
            Assert.Equal(HangarError.SkillTooLow, HangarRules.BuyAmmo(state, ammo, 10).Error);
            Assert.Equal(HangarError.SkillTooLow, HangarRules.SelectAmmo(state, ammo).Error);
        }
        foreach (var ship in ShipCatalog.PlayerShips.Where(ship => ship != ShipType.Starter))
            Assert.Equal(HangarError.SkillTooLow, HangarRules.BuyShip(state, ship).Error);
        Assert.Equal(HangarError.SkillTooLow, HangarRules.BuyDrone(state, DroneType.Spark).Error);
        Assert.Equal(HangarError.SkillTooLow, HangarRules.BuyPet(state).Error);
        Assert.Equal(HangarError.SkillTooLow, HangarRules.BuyFormation(state, FormationType.Ring).Error);
        Assert.Equal(100_000_000 - 2_000 - 100, state.Credits); // refusals cost nothing
        Assert.Equal(1_000_000, state.Eter);
    }

    [Fact]
    public void The_refusal_names_the_skill()
    {
        var result = HangarRules.BuyItem(Rich(), ItemType.Laser3);
        Assert.Equal(new Requirement(SkillType.Laser, 2), result.Missing);
        Assert.Equal("Lazer 2 gerekir.", HangarRules.Message(result.Error, result.Missing));
        var closed = HangarRules.BuyPet(Rich());
        Assert.Equal("Pet henüz açılmadı.", HangarRules.Message(closed.Error, closed.Missing));
    }

    [Fact]
    public void Laser_levels_open_the_models_and_their_ammunition()
    {
        var state = Rich();
        state.Skills.Set(SkillType.Laser, 2);
        Assert.True(HangarRules.BuyItem(state, ItemType.Laser3).Ok);
        Assert.True(HangarRules.BuyAmmo(state, AmmoType.Dense, 10).Ok);
        Assert.True(HangarRules.SelectAmmo(state, AmmoType.Dense).Ok);
        Assert.False(HangarRules.BuyItem(state, ItemType.Laser5).Ok);
        state.Skills.Set(SkillType.Laser, 5);
        Assert.True(HangarRules.BuyItem(state, ItemType.Laser6).Ok);
        Assert.True(HangarRules.BuyItem(state, ItemType.Laser4).Ok);
    }

    [Fact]
    public void Ships_open_one_after_another()
    {
        var state = Rich();
        var chain = new[] { (ShipType.Lancer, 2), (ShipType.Bastion, 3), (ShipType.Falcon, 3), (ShipType.Titan, 4), (ShipType.Admiral, 4) };
        var before = ShipType.Starter;
        foreach (var (ship, level) in chain)
        {
            state.Skills.Set(SkillCatalog.Of(before), level - 1);
            Assert.Equal(new Requirement(SkillCatalog.Of(before), level), HangarRules.BuyShip(state, ship).Missing);
            state.Skills.Set(SkillCatalog.Of(before), level);
            Assert.True(HangarRules.BuyShip(state, ship).Ok);
            Assert.True(HangarRules.ActivateShip(state, ship).Ok);
            before = ship;
        }
    }

    [Fact]
    public void Opened_lines_go_on_from_their_first_model()
    {
        var state = Rich().FlyBastion();
        state.Skills.Lines = [SkillLine.Launchers, SkillLine.Drones, SkillLine.Pet];
        Assert.True(HangarRules.BuyItem(state, ItemType.RocketLauncher1).Ok);
        Assert.False(HangarRules.BuyItem(state, ItemType.RocketLauncher2).Ok);
        Assert.True(HangarRules.BuyDrone(state, DroneType.Spark).Ok);
        HangarRules.SetShipDrone(state, 0, true);
        Assert.False(HangarRules.BuyDrone(state, DroneType.Sentinel).Ok);
        Assert.True(HangarRules.BuyPet(state).Ok);
        HangarRules.SetShipPet(state, state.Pets[^1].Id, true);
        Assert.True(HangarRules.BuyPetModule(state, PetModule.Defense).Ok);
        Assert.Equal(new Requirement(SkillType.PetControl, 4), HangarRules.BuyPetModule(state, PetModule.Kamikaze).Missing);
    }

    [Fact]
    public void What_the_skills_do_not_allow_is_not_fitted_and_does_nothing()
    {
        var state = Hangars.Veteran(100_000_000);
        HangarRules.BuyItem(state, ItemType.Laser3);
        var strong = state.Items[^1];
        Assert.True(HangarRules.Equip(state, strong.Id).Ok);
        var strongOne = 75 * state.Bonus(BonusKind.LaserDamage);
        var all = LoadoutMath.Compute(state).LaserDamageMin;
        Assert.Equal(90 * state.Bonus(BonusKind.LaserDamage) + strongOne, all, 0.51);

        state.Skills.Set(SkillType.Laser, 1);
        Assert.Equal(2, LoadoutMath.LaserCount(state));
        Assert.Equal(90 * state.Bonus(BonusKind.LaserDamage), LoadoutMath.Compute(state).LaserDamageMin, 0.51);
        HangarRules.Unequip(state, strong.Id);
        Assert.Equal(HangarError.SkillTooLow, HangarRules.Equip(state, strong.Id).Error);
    }

    [Fact]
    public void Firing_never_switches_to_ammunition_that_is_not_open()
    {
        var state = HangarState.CreateStarter();
        state.Ammo[AmmoType.Standard] = 3;
        state.Ammo[AmmoType.Plasma] = 1000;
        Assert.True(HangarRules.ConsumeAmmo(state, 3) > 0);
        Assert.Equal(0f, HangarRules.ConsumeAmmo(state, 3));
        Assert.Equal(1000, state.AmmoCount(AmmoType.Plasma));
    }

    [Fact]
    public void Drone_control_says_how_many_drones_fly_the_best_first()
    {
        var state = Hangars.VeteranWithHelpers(100_000_000);
        HangarRules.BuyDrone(state, DroneType.Spark, 4);
        HangarRules.SetShipDrone(state, 0, true);
        HangarRules.BuyDrone(state, DroneType.Sentinel, 1);
        HangarRules.SetShipDrone(state, 0, true);
        state.Skills.Set(SkillType.DroneControl, 1);
        Assert.Equal(3, Requirements.DroneLimit(state.Skills));
        Assert.Equal([DroneType.Sentinel, DroneType.Spark, DroneType.Spark], state.FlyingDrones.Select(drone => drone.Type));

        // An item on a drone that stays in the hangar does not count.
        HangarRules.BuyItem(state, ItemType.Laser1);
        Assert.True(HangarRules.EquipDrone(state, state.Items[^1].Id, state.Drones[3].Id).Ok);
        Assert.Equal(2, LoadoutMath.LaserCount(state));
        state.Skills.Set(SkillType.DroneControl, 5);
        Assert.Equal(3, LoadoutMath.LaserCount(state));

        state.Skills.Lines.Remove(SkillLine.Drones);
        Assert.Empty(state.FlyingDrones);
    }

    [Fact]
    public void Lasers_go_to_the_drones_that_fly_first()
    {
        var state = Hangars.VeteranWithHelpers(100_000_000);
        HangarRules.BuyDrone(state, DroneType.Spark, 3);
        HangarRules.SetShipDrone(state, 0, true);
        HangarRules.BuyDrone(state, DroneType.Sentinel, 1);
        HangarRules.SetShipDrone(state, 0, true);
        state.Skills.Set(SkillType.DroneControl, 0); // two fly: the Sentinel and the first Spark
        var flying = state.FlyingDrones.Select(drone => drone.Id).ToList();
        for (var i = 0; i < 4; i++)
        {
            HangarRules.BuyItem(state, ItemType.Laser1);
            var to = HangarRules.DroneWithRoom(state);
            Assert.Equal(i < 3, flying.Contains(to)); // two on the Sentinel, one on the Spark, then one that waits
            Assert.True(HangarRules.EquipDrone(state, state.Items[^1].Id, to).Ok);
        }
    }

    [Fact]
    public void What_a_level_opens_can_be_looked_up()
    {
        Assert.Equal(["LZ-3 Lazer", "Yoğun cephane", "Keskin Nişancı yeteneği"], Requirements.Unlocks(SkillType.Laser, 2));
        Assert.Equal(["Mızrak", "Köstebek"], Requirements.Unlocks(SkillType.ShipStarter, 2));
        Assert.Equal(["LZ-2 Lazer", "Atış Kontrolü yeteneği"], Requirements.Unlocks(SkillType.Laser, 1));
        Assert.Contains("Nöbetçi dronu", Requirements.Unlocks(SkillType.DroneSpark, 3));
        // Everything sold is in the table.
        Assert.All(ItemCatalog.All.Where(type => type != ItemType.Laser1), type => Assert.NotEmpty(Requirements.For(type)));
        Assert.All(AmmoCatalog.Lasers.Concat(AmmoCatalog.Rockets), type => Assert.NotEmpty(Requirements.For(type)));
        Assert.All(FormationCatalog.ForSale, type => Assert.NotEmpty(Requirements.For(type)));
        Assert.All(DroneCatalog.All, type => Assert.NotEmpty(Requirements.For(type)));
        Assert.All(PetCatalog.Modules, type => Assert.NotEmpty(Requirements.For(type)));
        Assert.All(ShipCatalog.PlayerShips.Skip(1), type => Assert.NotEmpty(Requirements.For(type)));
    }

    [Fact]
    public void Every_level_of_the_weapon_and_drone_lines_opens_something_stronger()
    {
        foreach (var skill in new[] { SkillType.Laser, SkillType.Launcher, SkillType.DroneControl })
            for (var level = 1; level <= SkillCatalog.MaxLevel; level++) Assert.NotEmpty(Requirements.Unlocks(skill, level));
        // A line lists its models from the weakest up: mastery is handed on along it.
        var lasers = ItemCatalog.In(ItemCategory.Laser).ToList();
        Assert.Equal(lasers.OrderBy(type => ItemCatalog.Get(type).DamageMin), lasers);
        Assert.Equal(lasers.OrderBy(type => Requirements.For(type)[0].Level), lasers);
        var launchers = ItemCatalog.In(ItemCategory.RocketLauncher).ToList();
        Assert.Equal(launchers.OrderByDescending(type => ItemCatalog.Get(type).ReloadMs), launchers);
        Assert.Equal(launchers.OrderBy(type => Requirements.For(type)[0].Level), launchers);
    }

    [Fact]
    public void The_guardian_asks_for_two_skills_and_carries_three_lasers()
    {
        var state = Rich().FlyBastion();
        state.Skills.Lines = [SkillLine.Drones];
        state.Skills.Set(SkillType.DroneSentinel, 4);
        state.Skills.Set(SkillType.DroneControl, 2);
        Assert.Equal(new Requirement(SkillType.DroneControl, 3), HangarRules.BuyDrone(state, DroneType.Guardian).Missing);
        state.Skills.Set(SkillType.DroneControl, 3);
        Assert.True(HangarRules.BuyDrone(state, DroneType.Guardian).Ok);
        HangarRules.SetShipDrone(state, 0, true);
        for (var i = 0; i < 3; i++)
        {
            HangarRules.BuyItem(state, ItemType.Laser1);
            Assert.True(HangarRules.EquipDrone(state, state.Items[^1].Id, state.Drones[0].Id).Ok);
        }
        Assert.Equal(6, LoadoutMath.LaserCount(state));
        Assert.Equal(state.Drones[0].Type, HangarJson.Load(HangarJson.Write(state), state.Credits).State!.Drones[0].Type);
    }

    [Fact]
    public void Hangars_from_before_skills_start_over()
    {
        var old = Hangars.Veteran(5_000_000);
        HangarRules.BuyShip(old, ShipType.Admiral);
        var json = HangarJson.Write(old).Replace($"\"SchemaVersion\":{HangarState.CurrentSchemaVersion}", "\"SchemaVersion\":4");
        var load = HangarJson.Load(json, credits: 5_000_000);
        Assert.True(load.Reset);
        Assert.Equal(HangarState.StarterCredits, load.State!.Credits);
        Assert.Equal([ShipType.Starter], load.State.Ships.Select(owned => owned.Type));
        Assert.Equal(3, load.State.ItemsOn(ShipType.Starter).Count(item => item.Type == ItemType.Laser1));
        Assert.Empty(load.State.Skills.Xp);
        Assert.False(load.State.Skills.IsOpen(SkillLine.Launchers));
    }
}
