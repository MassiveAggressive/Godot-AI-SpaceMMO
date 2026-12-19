using LiteNetLib.Utils;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Client -> server: one hangar action on several items at once (items picked together in the inventory):
/// <see cref="HangarActionType.Equip"/>, <see cref="HangarActionType.Unequip"/> or
/// <see cref="HangarActionType.EquipDrone"/> (<see cref="Target"/> is the drone tried first; when full the items go to other drones with room),
/// <see cref="HangarActionType.EquipPet"/> or <see cref="HangarActionType.UnequipPet"/>, in configuration
/// <see cref="Config"/> of <see cref="Ship"/> (null: the active ship), or <see cref="HangarActionType.SellItem"/>.
/// Items that cannot go are skipped; the server answers with one <see cref="HangarPacket"/>.
/// </summary>
public readonly record struct HangarBulkPacket(HangarActionType Action, int Config, int Target, IReadOnlyList<int> ItemIds,
    ShipType? Ship = null) : IPacket
{
    /// <summary>Most items in one packet.</summary>
    public const int MaxItems = 200;

    public PacketType Type => PacketType.HangarBulk;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put((byte)Action);
        writer.Put(Config);
        writer.Put(Target);
        writer.Put((ushort)Math.Min(ItemIds.Count, MaxItems));
        for (var i = 0; i < ItemIds.Count && i < MaxItems; i++) writer.Put(ItemIds[i]);
        writer.Put(Ship is { } ship ? (byte)ship : HangarActionPacket.NoShip);
    }

    public static HangarBulkPacket Read(NetDataReader reader)
    {
        var action = (HangarActionType)reader.GetByte();
        var config = reader.GetInt();
        var target = reader.GetInt();
        int count = Math.Min(reader.GetUShort(), (ushort)MaxItems);
        var ids = new int[count];
        for (var i = 0; i < count; i++) ids[i] = reader.GetInt();
        return new HangarBulkPacket(action, config, target, ids, HangarActionPacket.ReadShip(reader));
    }

    public bool Equals(HangarBulkPacket other) =>
        Action == other.Action && Config == other.Config && Target == other.Target && Ship == other.Ship
        && ItemIds.SequenceEqual(other.ItemIds);

    public override int GetHashCode() => HashCode.Combine(Action, Config, Target, Ship, ItemIds.Count);
}
