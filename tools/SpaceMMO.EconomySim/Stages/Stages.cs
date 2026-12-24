using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.EconomySim;

/// <summary>
/// A fighter and a miner for every skill level, about as well equipped as each other, and the maps they may choose from.
/// Miners have the same drones: they fight back with them while all their slots hold tools.
/// </summary>
internal static class Stages
{
    private const int None = 0;

    public static readonly IReadOnlyList<Stage> All =
    [
        new(0, false, ShipType.Starter, ItemType.Laser1, DroneType.Spark, None, ItemType.Laser1, AmmoType.Standard, [101, 102]),
        new(1, false, ShipType.Lancer, ItemType.Laser2, DroneType.Spark, 2, ItemType.Laser2, AmmoType.Standard, [101, 102, 103]),
        new(2, false, ShipType.Bastion, ItemType.Laser3, DroneType.Spark, 4, ItemType.Laser3, AmmoType.Dense, [103, 104, 105, 401]),
        new(3, false, ShipType.Falcon, ItemType.Laser5, DroneType.Sentinel, 4, ItemType.Laser5, AmmoType.Dense, [105, 106, 401, 402]),
        new(4, false, ShipType.Titan, ItemType.Laser6, DroneType.Sentinel, 8, ItemType.Laser6, AmmoType.Plasma, [106, 107, 108, 109, 402, 403, 404]),
        new(5, false, ShipType.Admiral, ItemType.Laser4, DroneType.Guardian, 10, ItemType.Laser4, AmmoType.Plasma, [108, 109, 403, 404, 406, 501, 502]),

        new(0, true, ShipType.Starter, ItemType.MiningLaser1, DroneType.Spark, None, ItemType.Laser1, AmmoType.Standard, [101, 102, 104]),
        new(1, true, ShipType.Mole, ItemType.MiningLaser2, DroneType.Spark, 2, ItemType.Laser2, AmmoType.Standard, [101, 103, 104, 401]),
        new(2, true, ShipType.Mule, ItemType.MiningLaser2, DroneType.Spark, 4, ItemType.Laser3, AmmoType.Dense, [104, 110, 401, 402]),
        new(3, true, ShipType.Mule, ItemType.MiningLaser3, DroneType.Sentinel, 4, ItemType.Laser5, AmmoType.Dense, [104, 110, 401, 402, 403]),
        new(4, true, ShipType.Mammoth, ItemType.MiningLaser3, DroneType.Sentinel, 8, ItemType.Laser6, AmmoType.Plasma, [110, 401, 402, 403, 404]),
        new(5, true, ShipType.Mammoth, ItemType.MiningLaser4, DroneType.Guardian, 10, ItemType.Laser4, AmmoType.Plasma, [110, 402, 403, 404, 406]),
    ];
}
