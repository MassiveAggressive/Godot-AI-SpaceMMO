using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Tests;

public class PlayerShipTests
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
}
