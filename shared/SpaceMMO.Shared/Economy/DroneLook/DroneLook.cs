namespace SpaceMMO.Shared.Economy;

/// <summary>
/// The drones around a ship, packed into one number for the spawn and change packets (others only see them): the
/// count in the low 4 bits, then two bits per drone for its <see cref="DroneType"/> (0: the first; bits 4 to 23),
/// and the <see cref="FormationType"/> they fly in from bit <see cref="FormationShift"/>.
/// </summary>
public static class DroneLook
{
    private const int FormationShift = 24;
    /// <summary>As many as fit (<see cref="HangarRules.MaxDronesPerShip"/> fly at most).</summary>
    private const int Most = 10;

    public static int Pack(IEnumerable<OwnedDrone> drones, FormationType formation = FormationType.Default)
    {
        var count = 0;
        var types = 0;
        foreach (var drone in drones)
        {
            if (count >= Most) break;
            types |= ((byte)drone.Type - 1 & 3) << 2 * count;
            count++;
        }
        return count | types << 4 | (byte)formation << FormationShift;
    }

    public static List<DroneType> Unpack(int look)
    {
        var count = Math.Min(look & 0xF, Most);
        var drones = new List<DroneType>(count);
        for (var i = 0; i < count; i++)
            drones.Add((DroneType)((look >> 4 + 2 * i & 3) + 1));
        return drones;
    }

    /// <summary>The formation packed by <see cref="Pack"/>.</summary>
    public static FormationType Formation(int look) => (FormationType)(look >> FormationShift & 0xFF);
}
