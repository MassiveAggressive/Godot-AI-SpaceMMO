using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Tests;

public class PlayerShipTests
{
    [Fact]
    public void New_ships_are_stronger_with_more_slots()
    {
        ShipType[] mining = [ShipType.Mole, ShipType.Mule, ShipType.Mammoth];
        Assert.Equal(6, ShipCatalog.PlayerShips.Except(mining).Count());
        AssertGrows(ShipCatalog.PlayerShips.Except(mining));
        AssertGrows([ShipType.Starter, .. mining]); // a line of its own from the starter ship
        Assert.All(ShipCatalog.PlayerShips, ship => Assert.True(ShipCatalog.IsPlayerShip(ship)));
    }

    private static void AssertGrows(IEnumerable<ShipType> line)
    {
        var ships = line.Select(ShipCatalog.Get).ToList();
        for (var i = 1; i < ships.Count; i++)
        {
            Assert.True(ships[i].MaxHull > ships[i - 1].MaxHull);
            Assert.True(ships[i].Price > ships[i - 1].Price);
            Assert.True(ships[i].WeaponSlots >= ships[i - 1].WeaponSlots);
            Assert.True(ships[i].MaxShield > ships[i - 1].MaxShield);
        }
    }
}
