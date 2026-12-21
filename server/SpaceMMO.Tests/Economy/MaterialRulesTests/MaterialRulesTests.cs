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
    public void Titanium_strengthens_the_shield_for_ten_minutes_of_real_time_per_unit()
    {
        var state = WithMaterials((MaterialType.Aegit, 3));
        var bare = LoadoutMath.Compute(state).MaxShield;
        var before = HangarState.UtcNowMs();

        Assert.True(HangarRules.UseMaterial(state, MaterialType.Aegit, 2).LoadoutChanged);
        Assert.Equal(1, state.MaterialCount(MaterialType.Aegit));
        Assert.Equal((int)MathF.Round(bare * MaterialCatalog.BoostFactor), LoadoutMath.Compute(state).MaxShield);
        Assert.InRange(state.BoostEndsMs[MaterialType.Aegit] - before, 2L * MaterialCatalog.GeneratorBoostMs,
            2L * MaterialCatalog.GeneratorBoostMs + 5000);
        Assert.False(HangarRules.UseMaterial(state, MaterialType.Aegit, 1).LoadoutChanged); // only longer
        Assert.InRange(state.BoostLeft(MaterialType.Aegit), 3L * MaterialCatalog.GeneratorBoostMs - 5000,
            3L * MaterialCatalog.GeneratorBoostMs);

        Assert.False(HangarRules.ExpireBoosts(state));
        state.BoostEndsMs[MaterialType.Aegit] -= 3L * MaterialCatalog.GeneratorBoostMs; // the real time went by
        Assert.False(state.IsBoosted(MaterialType.Aegit));
        Assert.True(HangarRules.ExpireBoosts(state));
        Assert.Empty(state.BoostEndsMs);
        Assert.Equal(bare, LoadoutMath.Compute(state).MaxShield);
    }

    [Fact]
    public void A_boost_from_an_old_save_runs_on_in_real_time()
    {
        var state = HangarState.CreateStarter();
        state.BoostLeftMs = new() { [MaterialType.Velox] = 60_000, [MaterialType.Lumen] = 5 };
        state.Normalize();
        Assert.Null(state.BoostLeftMs);
        Assert.InRange(state.BoostLeft(MaterialType.Velox), 55_000, 60_000);
        Assert.False(state.BoostEndsMs.ContainsKey(MaterialType.Lumen)); // not a timed boost
    }

    [Fact]
    public void Pirate_materials_strengthen_nothing()
    {
        var state = WithMaterials((MaterialType.Helium3, 3));
        Assert.Equal(HangarError.CannotBoost, HangarRules.UseMaterial(state, MaterialType.Helium3, 1).Error);
        Assert.Equal(3, state.MaterialCount(MaterialType.Helium3));
        Assert.All(MaterialCatalog.All, type =>
            Assert.Equal(MaterialCatalog.Get(type).Pirate, !MaterialCatalog.Boosting.Contains(type)));
    }

    [Fact]
    public void A_trade_post_buys_the_usual_materials_for_credits_and_leaves_pirate_ones()
    {
        var state = WithMaterials((MaterialType.Lumen, 10), (MaterialType.Velox, 2), (MaterialType.Quartz, 4));
        var credits = state.Credits;
        var result = HangarRules.SellMaterials(state, 0, 0, atOutpost: false);
        Assert.True(result.Ok);
        Assert.Equal(10 * MaterialCatalog.Get(MaterialType.Lumen).SellPrice + 2 * MaterialCatalog.Get(MaterialType.Velox).SellPrice,
            state.Credits - credits);
        Assert.Equal(-(state.Credits - credits), result.Spent.Credits);
        Assert.Equal(4, state.MaterialCount(MaterialType.Quartz));
        Assert.Equal(0, state.Energy);
        Assert.False(HangarRules.SellMaterials(state, 0, 0, atOutpost: false).Ok);
        Assert.Equal(HangarError.NotAtOutpost, HangarRules.SellMaterials(state, MaterialType.Quartz, 0, atOutpost: false).Error);
    }

    [Fact]
    public void Some_units_of_one_material_can_be_sold()
    {
        var state = WithMaterials((MaterialType.Pyrox, 10), (MaterialType.Lumen, 3));
        var credits = state.Credits;
        Assert.True(HangarRules.SellMaterials(state, MaterialType.Pyrox, 4, atOutpost: false).Ok);
        Assert.Equal(6, state.MaterialCount(MaterialType.Pyrox));
        Assert.Equal(3, state.MaterialCount(MaterialType.Lumen));
        Assert.Equal(4 * MaterialCatalog.Get(MaterialType.Pyrox).SellPrice, state.Credits - credits);
        Assert.True(HangarRules.SellMaterials(state, MaterialType.Pyrox, 100, atOutpost: false).Ok); // all there is
        Assert.Equal(0, state.MaterialCount(MaterialType.Pyrox));
    }

    [Fact]
    public void The_outpost_trades_pirate_materials_for_energy()
    {
        var state = WithMaterials((MaterialType.Quartz, 10), (MaterialType.Iridium, 2), (MaterialType.Tritium, 1),
            (MaterialType.Lumen, 1));
        var credits = state.Credits;
        var sold = HangarRules.SellMaterials(state, 0, 0, atOutpost: true);
        Assert.True(sold.Ok);
        Assert.Equal(new Payment(Credits: -(state.Credits - credits), Energy: -state.Energy), sold.Spent); // both logged
        Assert.Equal(10 * MaterialCatalog.Get(MaterialType.Quartz).Energy + 2 * MaterialCatalog.Get(MaterialType.Iridium).Energy
            + MaterialCatalog.Get(MaterialType.Tritium).Energy, state.Energy);
        Assert.Equal(MaterialCatalog.Get(MaterialType.Lumen).SellPrice, state.Credits - credits); // the usual one for credits
        Assert.Empty(state.Materials);
    }

    [Fact]
    public void The_hold_takes_as_much_as_the_ship_allows()
    {
        var state = WithMaterials((MaterialType.Lumen, 300), (MaterialType.Quartz, 200));
        Assert.Equal(500, state.MaterialsHeld);
        Assert.Equal(Shared.Gameplay.ShipCatalog.Get(state.ActiveShip).Cargo, state.CargoCapacity);
        Assert.Equal(state.CargoCapacity - 500, state.CargoRoom);
        state.Materials[MaterialType.Lumen] = state.CargoCapacity;
        Assert.Equal(0, state.CargoRoom);
    }

    [Fact]
    public void Stronger_npcs_leave_more_behind()
    {
        var random = new Random(3);
        var weak = MaterialCatalog.RollDrop(Shared.Gameplay.ShipType.Ikarus, random).Values.Sum();
        var strong = MaterialCatalog.RollDrop(Shared.Gameplay.ShipType.Korybant, random).Values.Sum();
        Assert.Equal(MaterialCatalog.DropAmount(Shared.Gameplay.ShipType.Ikarus), weak);
        Assert.True(strong > weak);
    }

    [Fact]
    public void Pirates_leave_pirate_materials_on_top_others_never()
    {
        var random = new Random(4);
        var pirate = MaterialCatalog.RollDrop(Shared.Gameplay.ShipType.Turgut, random);
        Assert.Equal(MaterialCatalog.PirateDropAmount(Shared.Gameplay.ShipType.Turgut),
            pirate.Where(p => MaterialCatalog.Get(p.Key).Pirate).Sum(p => p.Value));
        Assert.Equal(MaterialCatalog.DropAmount(Shared.Gameplay.ShipType.Turgut),
            pirate.Where(p => !MaterialCatalog.Get(p.Key).Pirate).Sum(p => p.Value));
        for (var i = 0; i < 50; i++)
            Assert.DoesNotContain(MaterialCatalog.RollDrop(Shared.Gameplay.ShipType.Ymir, random).Keys,
                type => MaterialCatalog.Get(type).Pirate);
    }

    [Fact]
    public void Crystal_rolls_follow_the_weights()
    {
        var random = new Random(5);
        var rolls = Enumerable.Range(0, 10_000).Select(_ => MaterialCatalog.RollCrystal(random)).ToList();
        var quartz = rolls.Count(r => r == MaterialType.Quartz);
        var iridium = rolls.Count(r => r == MaterialType.Iridium);
        Assert.InRange(quartz, 5500, 6500);
        Assert.InRange(iridium, 700, 1300);
        Assert.All(MaterialCatalog.CrystalTypes, type => Assert.Contains(type, rolls));
    }

    private static HangarState WithPet()
    {
        var state = HangarState.CreateStarter(credits: 10_000_000);
        Assert.True(HangarRules.BuyPet(state).Ok);
        return state;
    }

    [Fact]
    public void Materials_pass_between_the_ship_and_the_pet_as_far_as_they_fit()
    {
        var state = WithPet();
        state.Materials[MaterialType.Lumen] = 50;
        Assert.True(HangarRules.TransferMaterial(state, MaterialType.Lumen, 20, toPet: true).Ok);
        Assert.Equal(30, state.MaterialCount(MaterialType.Lumen));
        Assert.Equal(20, state.PetMaterialCount(MaterialType.Lumen));

        Assert.True(HangarRules.TransferMaterial(state, MaterialType.Lumen, 0, toPet: false).Ok); // all of it back
        Assert.Equal(50, state.MaterialCount(MaterialType.Lumen));
        Assert.Equal(0, state.PetMaterialCount(MaterialType.Lumen));
        Assert.Equal(HangarError.NotOwned, HangarRules.TransferMaterial(state, MaterialType.Lumen, 5, toPet: false).Error);

        state.Pet!.Materials[MaterialType.Quartz] = state.PetCargoCapacity - 10; // room for ten
        Assert.True(HangarRules.TransferMaterial(state, MaterialType.Lumen, 0, toPet: true).Ok);
        Assert.Equal(10, state.PetMaterialCount(MaterialType.Lumen));
        Assert.Equal(40, state.MaterialCount(MaterialType.Lumen));
        Assert.Equal(HangarError.HoldFull, HangarRules.TransferMaterial(state, MaterialType.Lumen, 1, toPet: true).Error);
        Assert.Equal(HangarError.NoPet, HangarRules.TransferMaterial(HangarState.CreateStarter(), MaterialType.Lumen, 1, true).Error);
    }

    [Fact]
    public void Selling_takes_from_the_pets_hold_too_after_the_ships()
    {
        var state = WithPet();
        state.Materials[MaterialType.Lumen] = 5;
        state.Pet!.Materials[MaterialType.Lumen] = 7;
        var price = MaterialCatalog.Get(MaterialType.Lumen).SellPrice;
        Assert.Equal((12 * price, 0L), HangarRules.MaterialsValue(state, atOutpost: false));
        var credits = state.Credits;

        Assert.True(HangarRules.SellMaterials(state, MaterialType.Lumen, 8, atOutpost: false).Ok);
        Assert.Equal(0, state.MaterialCount(MaterialType.Lumen));
        Assert.Equal(4, state.PetMaterialCount(MaterialType.Lumen));
        Assert.Equal(credits + 8 * price, state.Credits);

        Assert.True(HangarRules.SellMaterials(state, 0, 0, atOutpost: false).Ok);
        Assert.Equal(0, state.AllMaterialCount(MaterialType.Lumen));
    }
}
