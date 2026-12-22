using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Tests;

public class ShipUpgradeTests
{
    [Fact]
    public void New_ships_are_stronger_with_more_slots()
    {
        var ships = ShipCatalog.PlayerShips.Select(ShipCatalog.Get).ToList();
        Assert.Equal(6, ships.Count);
        for (var i = 1; i < ships.Count; i++)
        {
            Assert.True(ships[i].MaxHull > ships[i - 1].MaxHull);
            Assert.True(ships[i].Price > ships[i - 1].Price);
            Assert.True(ships[i].WeaponSlots >= ships[i - 1].WeaponSlots);
            Assert.True(ships[i].MaxShield > ships[i - 1].MaxShield);
        }
        Assert.All(ShipCatalog.PlayerShips, ship => Assert.True(ShipCatalog.IsPlayerShip(ship)));
    }

    [Fact]
    public void Ships_owned_are_upgraded_to_more_hull_shield_and_speed()
    {
        var state = HangarState.CreateStarter(credits: 10_000_000);
        Assert.Equal(HangarError.NotOwned, HangarRules.UpgradeShip(state, ShipType.Titan).Error);
        var bare = LoadoutMath.Compute(state);
        var cost = HangarRules.ShipUpgradeCost(ShipType.Starter, 0, state);
        Assert.Equal(HangarRules.MinShipUpgradeBase / 4, cost);
        var before = state.Credits;
        var result = HangarRules.UpgradeShip(state, ShipType.Starter);
        Assert.True(result.Ok);
        Assert.True(result.LoadoutChanged);
        Assert.Equal(cost, before - state.Credits);
        Assert.Equal(1, state.ShipLevel(ShipType.Starter));
        var upgraded = LoadoutMath.Compute(state);
        Assert.Equal((int)MathF.Round(bare.MaxHull * 1.1f), upgraded.MaxHull);
        Assert.Equal((int)MathF.Round(bare.MaxShield * 1.1f), upgraded.MaxShield);
        Assert.True(upgraded.Speed > bare.Speed);

        for (var level = 1; level < HangarRules.MaxLevel; level++) Assert.True(HangarRules.UpgradeShip(state, ShipType.Starter).Ok);
        Assert.Equal(HangarError.MaxLevel, HangarRules.UpgradeShip(state, ShipType.Starter).Error);

        // Ship engineering makes it cheaper.
        HangarRules.BuyShip(state, ShipType.Falcon);
        var full = HangarRules.ShipUpgradeCost(ShipType.Falcon, 0, state);
        state.Skills.Levels[SkillType.ShipEngineering] = 2;
        Assert.True(HangarRules.ShipUpgradeCost(ShipType.Falcon, 0, state) < full);
    }
}
