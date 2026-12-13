namespace SpaceMMO.Shared.Economy;

/// <summary>
/// The drones around a ship, packed into one number for the spawn and change packets (others only see them): the
/// count in the low 4 bits, then one bit per drone that is set for a <see cref="DroneType.Sentinel"/>.
/// </summary>
public static class DroneLook
{
    public static int Pack(IEnumerable<OwnedDrone> drones)
    {
        var count = 0;
        var heavy = 0;
        foreach (var drone in drones)
        {
            if (count >= 15) break;
            if (drone.Type == DroneType.Sentinel) heavy |= 1 << count;
            count++;
        }
        return count | heavy << 4;
    }

    public static List<DroneType> Unpack(int look)
    {
        var count = look & 0xF;
        var drones = new List<DroneType>(count);
        for (var i = 0; i < count; i++)
            drones.Add((look >> (4 + i) & 1) != 0 ? DroneType.Sentinel : DroneType.Spark);
        return drones;
    }
}
