using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Tests;

public class MaterialRulesTests
{
    private static HangarState WithMaterials(params (MaterialType Type, int Count)[] materials)
    {
        var state = HangarState.CreateStarter();
        foreach (var (type, count) in materials) state.Materials[type] = count;
        return state;
    }

    [Fact]
    public void Lumen_strengthens_ten_laser_rounds_per_unit_only_while_in_use()
    {
        var state = WithMaterials((MaterialType.Lumen, 2));
        Assert.Equal(1f, HangarRules.ConsumeLaserBoost(state, 2, out _)); // not in use
        Assert.Equal(2, state.MaterialCount(MaterialType.Lumen));

        HangarRules.UseMaterial(state, MaterialType.Lumen, on: true);
        for (var shot = 0; shot < 5; shot++) // 5 shots of 2 rounds: one unit
            Assert.Equal(MaterialCatalog.BoostFactor, HangarRules.ConsumeLaserBoost(state, 2, out _));
        Assert.Equal(1, state.MaterialCount(MaterialType.Lumen));
        for (var shot = 0; shot < 5; shot++)
            Assert.Equal(MaterialCatalog.BoostFactor, HangarRules.ConsumeLaserBoost(state, 2, out _));
        Assert.Equal(0, state.MaterialCount(MaterialType.Lumen));
        Assert.Equal(1f, HangarRules.ConsumeLaserBoost(state, 2, out var used)); // none left
        Assert.False(used);
    }

    [Fact]
    public void Pyrox_strengthens_one_rocket_per_unit()
    {
        var state = WithMaterials((MaterialType.Pyrox, 1));
        HangarRules.UseMaterial(state, MaterialType.Pyrox, on: true);
        Assert.Equal(MaterialCatalog.BoostFactor, HangarRules.ConsumeRocketBoost(state));
        Assert.Equal(1f, HangarRules.ConsumeRocketBoost(state));
    }

    [Fact]
    public void Aegit_strengthens_the_shield_for_ten_minutes_per_unit()
    {
        var state = WithMaterials((MaterialType.Aegit, 2));
        var bare = LoadoutMath.Compute(state).MaxShield;

        Assert.True(HangarRules.UseMaterial(state, MaterialType.Aegit, on: true).LoadoutChanged);
        Assert.Equal(1, state.MaterialCount(MaterialType.Aegit));
        Assert.Equal((int)MathF.Round(bare * MaterialCatalog.BoostFactor), LoadoutMath.Compute(state).MaxShield);

        // Ten minutes later the next unit takes over: the values stay up.
        Assert.False(HangarRules.TickBoosts(state, MaterialCatalog.GeneratorBoostMs, out var used));
        Assert.True(used);
        Assert.Equal(0, state.MaterialCount(MaterialType.Aegit));
        Assert.True(state.IsBoosted(MaterialType.Aegit));

        // And when that runs out with none left, the boost ends.
        Assert.True(HangarRules.TickBoosts(state, MaterialCatalog.GeneratorBoostMs, out _));
        Assert.False(state.IsBoosted(MaterialType.Aegit));
        Assert.Equal(bare, LoadoutMath.Compute(state).MaxShield);
    }

    [Fact]
    public void A_boost_paid_for_runs_on_when_switched_off_but_is_not_renewed()
    {
        var state = WithMaterials((MaterialType.Velox, 3));
        HangarRules.UseMaterial(state, MaterialType.Velox, on: true);
        HangarRules.UseMaterial(state, MaterialType.Velox, on: false);
        Assert.True(state.IsBoosted(MaterialType.Velox));
        HangarRules.TickBoosts(state, MaterialCatalog.GeneratorBoostMs, out var used);
        Assert.False(used);
        Assert.False(state.IsBoosted(MaterialType.Velox));
        Assert.Equal(2, state.MaterialCount(MaterialType.Velox));
    }

    [Fact]
    public void Stations_buy_every_material()
    {
        var state = WithMaterials((MaterialType.Lumen, 10), (MaterialType.Velox, 2));
        var credits = state.Credits;
        var result = HangarRules.SellMaterials(state);
        Assert.True(result.Ok);
        Assert.Equal(10 * MaterialCatalog.Get(MaterialType.Lumen).SellPrice + 2 * MaterialCatalog.Get(MaterialType.Velox).SellPrice,
            state.Credits - credits);
        Assert.Empty(state.Materials);
        Assert.False(HangarRules.SellMaterials(state).Ok);
    }

    [Fact]
    public void Stronger_npcs_leave_more_behind()
    {
        var random = new Random(3);
        var weak = MaterialCatalog.RollDrop(Shared.Gameplay.ShipType.Drifter, random).Values.Sum();
        var strong = MaterialCatalog.RollDrop(Shared.Gameplay.ShipType.Colossus, random).Values.Sum();
        Assert.Equal(MaterialCatalog.DropAmount(Shared.Gameplay.ShipType.Drifter), weak);
        Assert.True(strong > weak);
    }
}
