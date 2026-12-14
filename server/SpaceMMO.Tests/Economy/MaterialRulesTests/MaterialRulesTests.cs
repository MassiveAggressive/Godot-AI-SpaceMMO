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
    public void Lumen_put_in_strengthens_ten_laser_rounds_per_unit()
    {
        var state = WithMaterials((MaterialType.Lumen, 5));
        Assert.Equal(1f, HangarRules.ConsumeLaserBoost(state, 2, out var used)); // nothing put in
        Assert.False(used);

        Assert.True(HangarRules.UseMaterial(state, MaterialType.Lumen, 2).Ok);
        Assert.Equal(3, state.MaterialCount(MaterialType.Lumen));
        Assert.Equal(2 * MaterialCatalog.LaserRoundsPerUnit, state.LaserBoostRounds);
        for (var shot = 0; shot < 10; shot++) // 10 shots of 2 rounds
            Assert.Equal(MaterialCatalog.BoostFactor, HangarRules.ConsumeLaserBoost(state, 2, out _));
        Assert.Equal(1f, HangarRules.ConsumeLaserBoost(state, 2, out _));
        Assert.Equal(3, state.MaterialCount(MaterialType.Lumen)); // the rest stays in the hold
    }

    [Fact]
    public void Putting_in_more_than_carried_puts_in_all_there_is()
    {
        var state = WithMaterials((MaterialType.Pyrox, 3));
        Assert.True(HangarRules.UseMaterial(state, MaterialType.Pyrox, 1000).Ok);
        Assert.Equal(0, state.MaterialCount(MaterialType.Pyrox));
        Assert.Equal(3, state.RocketBoostRounds);
        Assert.False(HangarRules.UseMaterial(state, MaterialType.Pyrox, 1).Ok);
        for (var i = 0; i < 3; i++) Assert.Equal(MaterialCatalog.BoostFactor, HangarRules.ConsumeRocketBoost(state));
        Assert.Equal(1f, HangarRules.ConsumeRocketBoost(state));
    }

    [Fact]
    public void Aegit_strengthens_the_shield_for_ten_minutes_per_unit()
    {
        var state = WithMaterials((MaterialType.Aegit, 3));
        var bare = LoadoutMath.Compute(state).MaxShield;

        Assert.True(HangarRules.UseMaterial(state, MaterialType.Aegit, 2).LoadoutChanged);
        Assert.Equal(1, state.MaterialCount(MaterialType.Aegit));
        Assert.Equal((int)MathF.Round(bare * MaterialCatalog.BoostFactor), LoadoutMath.Compute(state).MaxShield);
        Assert.False(HangarRules.UseMaterial(state, MaterialType.Aegit, 1).LoadoutChanged); // only longer

        Assert.False(HangarRules.TickBoosts(state, 2 * MaterialCatalog.GeneratorBoostMs));
        Assert.True(state.IsBoosted(MaterialType.Aegit));
        Assert.True(HangarRules.TickBoosts(state, MaterialCatalog.GeneratorBoostMs));
        Assert.False(state.IsBoosted(MaterialType.Aegit));
        Assert.Equal(bare, LoadoutMath.Compute(state).MaxShield);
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
