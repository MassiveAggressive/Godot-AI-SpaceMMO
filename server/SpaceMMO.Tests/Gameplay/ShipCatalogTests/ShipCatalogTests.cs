using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Tests;

public class ShipCatalogTests
{
    [Fact]
    public void Every_kind_has_a_boss_and_an_uber_that_are_stronger_and_pay_more()
    {
        foreach (var kind in ShipCatalog.NpcKinds)
        {
            var normal = ShipCatalog.Get(kind);
            var boss = ShipCatalog.Of(kind, ShipRank.Boss);
            var uber = ShipCatalog.Of(kind, ShipRank.Uber);
            Assert.True(ShipCatalog.IsKnown(boss) && ShipCatalog.IsKnown(uber));
            Assert.Equal(ShipRank.Boss, ShipCatalog.RankOf(boss));
            Assert.Equal(ShipRank.Uber, ShipCatalog.RankOf(uber));
            Assert.Equal(ShipRank.Normal, ShipCatalog.RankOf(kind));
            Assert.Equal(kind, ShipCatalog.KindOf(boss));
            Assert.Equal(kind, ShipCatalog.KindOf(uber));

            var b = ShipCatalog.Get(boss);
            var u = ShipCatalog.Get(uber);
            Assert.Equal($"Boss {normal.Name}", b.Name);
            Assert.Equal($"Uber {normal.Name}", u.Name);
            Assert.True(normal.MaxHull < b.MaxHull && b.MaxHull < u.MaxHull);
            if (normal.LaserDamageMax == 0) Assert.True(b.LaserDamageMax == 0 && u.LaserDamageMax == 0); // Korybant never fires
            else Assert.True(normal.LaserDamageMax < b.LaserDamageMax && b.LaserDamageMax < u.LaserDamageMax);
            Assert.True(normal.CreditReward < b.CreditReward && b.CreditReward < u.CreditReward);
            Assert.True(MaterialCatalog.DropAmount(kind) < MaterialCatalog.DropAmount(boss));
            Assert.True(MaterialCatalog.DropAmount(boss) < MaterialCatalog.DropAmount(uber));
            Assert.True(u.Aggressive);
        }
        Assert.False(ShipCatalog.IsKnown((ShipType)116));
        Assert.False(ShipCatalog.IsKnown((ShipType)136));
    }

    [Fact]
    public void Pirates_are_the_three_new_kinds_with_their_bosses_and_ubers()
    {
        Assert.True(ShipCatalog.IsPirate(ShipType.Korsar));
        Assert.True(ShipCatalog.IsPirate(ShipType.BossTurgut));
        Assert.True(ShipCatalog.IsPirate(ShipType.UberBarbaros));
        Assert.False(ShipCatalog.IsPirate(ShipType.Maya));
        Assert.False(ShipCatalog.IsPirate(ShipType.BossYmir));
        Assert.False(ShipCatalog.IsPirate(ShipType.Starter));
        // Stronger than anything before them, the weakest pirate included.
        var korsar = ShipCatalog.Get(ShipType.Korsar);
        Assert.True(korsar.LaserDamageMax > ShipCatalog.Get(ShipType.Fenrir).LaserDamageMax);
    }
}
