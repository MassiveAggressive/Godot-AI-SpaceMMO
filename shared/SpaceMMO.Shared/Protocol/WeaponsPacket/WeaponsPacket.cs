using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Client -> server: turns some of the ship's weapons on or off, by item id (<see cref="Drones"/>: the drones' lasers),
/// leaving the others as they are. Lasers and launchers go at the locked target, mining tools at the ore
/// <see cref="OreId"/> (0: the target is meant); weapons of the other sort are ignored. The server answers with a
/// <see cref="CombatStatePacket"/>, which lists all that are on.
/// </summary>
public readonly record struct WeaponsPacket(bool On, int OreId, IReadOnlyList<int> Weapons) : IPacket
{
    /// <summary>Stands for the lasers of all the drones, which fire together.</summary>
    public const int Drones = -1;
    /// <summary>Most weapons in one packet (more than any ship has slots).</summary>
    public const int MaxWeapons = 64;

    public PacketType Type => PacketType.Weapons;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(On);
        writer.Put(OreId);
        PutIds(writer, Weapons);
    }

    public static WeaponsPacket Read(NetDataReader reader) => new(reader.GetBool(), reader.GetInt(), GetIds(reader));

    internal static void PutIds(NetDataWriter writer, IReadOnlyList<int>? ids)
    {
        var count = Math.Min(ids?.Count ?? 0, MaxWeapons);
        writer.Put((byte)count);
        for (var i = 0; i < count; i++) writer.Put(ids![i]);
    }

    internal static int[] GetIds(NetDataReader reader)
    {
        var ids = new int[Math.Min(reader.GetByte(), (byte)MaxWeapons)];
        for (var i = 0; i < ids.Length; i++) ids[i] = reader.GetInt();
        return ids;
    }

    public bool Equals(WeaponsPacket other) => On == other.On && OreId == other.OreId && Weapons.SequenceEqual(other.Weapons);

    public override int GetHashCode() => HashCode.Combine(On, OreId, Weapons.Count);
}
