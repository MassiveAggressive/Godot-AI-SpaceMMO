using SpaceMMO.Shared.Combat;

namespace SpaceMMO.Tests;

public class CombatMathTests
{
    [Fact]
    public void Shield_takes_its_share_while_it_lasts()
    {
        var result = CombatMath.Apply(hull: 1000, shield: 500, damage: 100);
        Assert.Equal(new DamageResult(Hull: 980, Shield: 420, ShieldDamage: 80, HullDamage: 20), result);
    }

    [Fact]
    public void Damage_beyond_the_shield_goes_to_the_hull()
    {
        var result = CombatMath.Apply(hull: 1000, shield: 30, damage: 100);
        Assert.Equal(new DamageResult(Hull: 930, Shield: 0, ShieldDamage: 30, HullDamage: 70), result);
    }

    [Fact]
    public void Hull_never_goes_below_zero()
    {
        var result = CombatMath.Apply(hull: 50, shield: 0, damage: 500);
        Assert.Equal(0, result.Hull);
        Assert.Equal(50, result.HullDamage);
    }

    [Fact]
    public void Damage_rolls_stay_in_range_and_hit_rate_matches_chance()
    {
        var random = new Random(7);
        var hits = 0;
        for (var i = 0; i < 10_000; i++)
        {
            var damage = CombatMath.RollDamage(random, 90, 130);
            Assert.InRange(damage, 90, 130);
            if (CombatMath.RollHit(random, 0.85f)) hits++;
        }
        Assert.InRange(hits, 8300, 8700);
    }

    [Fact]
    public void Regen_amount_is_at_least_one()
    {
        Assert.Equal(200, CombatMath.RegenAmount(2000, 0.10f));
        Assert.Equal(1, CombatMath.RegenAmount(5, 0.02f));
    }

    [Fact]
    public void Dearer_shield_generators_take_a_larger_share_of_each_hit()
    {
        var cheap = Shared.Economy.ItemCatalog.Get(Shared.Economy.ItemType.Shield1).Absorb;
        var dear = Shared.Economy.ItemCatalog.Get(Shared.Economy.ItemType.Shield3).Absorb;
        Assert.True(cheap < dear);
        Assert.Equal(60, CombatMath.Apply(hull: 1000, shield: 500, damage: 100, absorb: cheap).ShieldDamage);

        // Two generators: their shares weighted by their points.
        var hangar = Shared.Economy.HangarState.CreateStarter(credits: 1_000_000);
        foreach (var item in hangar.Items.Where(i => Shared.Economy.ItemCatalog.Get(i.Type).Category == Shared.Economy.ItemCategory.Shield).ToList())
            Shared.Economy.HangarRules.Unequip(hangar, item.Id, 1);
        Shared.Economy.HangarRules.BuyItem(hangar, Shared.Economy.ItemType.Shield1);
        Shared.Economy.HangarRules.Equip(hangar, hangar.Items.Last().Id, 1);
        Shared.Economy.HangarRules.BuyItem(hangar, Shared.Economy.ItemType.Shield3);
        Shared.Economy.HangarRules.Equip(hangar, hangar.Items.Last().Id, 1);
        var stats = Shared.Economy.LoadoutMath.Compute(hangar);
        Assert.Equal((2000 * cheap + 4000 * dear) / 6000f, stats.ShieldAbsorb, 3);
    }
}
