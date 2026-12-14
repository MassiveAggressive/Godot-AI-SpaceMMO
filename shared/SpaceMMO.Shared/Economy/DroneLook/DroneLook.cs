namespace SpaceMMO.Shared.Economy;

/// <summary>
/// The drones around a ship, packed into one number for the spawn and change packets (others only see them): the
/// count in the low 4 bits, then one bit per drone that is set for a <see cref="DroneType.Sentinel"/> (bits 4 to 18),
/// and the <see cref="FormationType"/> they fly in from bit <see cref="FormationShift"/>.
/// </summary>
public static class DroneLook
{
    private const int FormationShift = 20;

    public static int Pack(IEnumerable<OwnedDrone> drones, FormationType formation = FormationType.Default)
    {
        var count = 0;
        var heavy = 0;
        foreach (var drone in drones)
        {
            if (count >= 15) break;
            if (drone.Type == DroneType.Sentinel) heavy |= 1 << count;
            count++;
        }
        return count | heavy << 4 | (byte)formation << FormationShift;
    }

    public static List<DroneType> Unpack(int look)
    {
        var count = look & 0xF;
        var drones = new List<DroneType>(count);
        for (var i = 0; i < count; i++)
            drones.Add((look >> (4 + i) & 1) != 0 ? DroneType.Sentinel : DroneType.Spark);
        return drones;
    }

    /// <summary>The formation packed by <see cref="Pack"/>.</summary>
    public static FormationType Formation(int look) => (FormationType)(look >> FormationShift & 0xFF);
}
