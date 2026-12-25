using LiteNetLib.Utils;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Client -> server: one hangar action on several things at once (picked together in the inventory or the equipment):
/// <see cref="HangarActionType.PutOn"/> or <see cref="HangarActionType.TakeOff"/> on <see cref="Ship"/> (null: the active ship),
/// <see cref="ItemIds"/> being the keys of <see cref="LoadoutRules"/> and <see cref="Target"/> the place tried first
/// (<see cref="LoadoutRules.Anywhere"/>, <see cref="LoadoutRules.ShipItself"/>, <see cref="LoadoutRules.Drones"/>, a drone's or the pet's id), or
/// <see cref="HangarActionType.SellItem"/> (items and drones).
/// What cannot go is skipped; the server answers with one <see cref="HangarPacket"/>.
/// </summary>
public readonly record struct HangarBulkPacket(HangarActionType Action, int Target, IReadOnlyList<int> ItemIds,
    ShipId? Ship = null) : IPacket
{
    /// <summary>Most items in one packet.</summary>
    public const int MaxItems = 200;

    public PacketType Type => PacketType.HangarBulk;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put((byte)Action);
        writer.Put(Target);
        writer.Put((ushort)Math.Min(ItemIds.Count, MaxItems));
        for (var i = 0; i < ItemIds.Count && i < MaxItems; i++) writer.Put(ItemIds[i]);
        writer.Put(Ship is { } ship ? ship.Value : HangarActionPacket.NoShip);
    }

    public static HangarBulkPacket Read(NetDataReader reader)
    {
        var action = (HangarActionType)reader.GetByte();
        var target = reader.GetInt();
        int count = Math.Min(reader.GetUShort(), (ushort)MaxItems);
        var ids = new int[count];
        for (var i = 0; i < count; i++) ids[i] = reader.GetInt();
        return new HangarBulkPacket(action, target, ids, HangarActionPacket.ReadShip(reader));
    }

    public bool Equals(HangarBulkPacket other) =>
        Action == other.Action && Target == other.Target && Ship == other.Ship
        && ItemIds.SequenceEqual(other.ItemIds);

    public override int GetHashCode() => HashCode.Combine(Action, Target, Ship, ItemIds.Count);
}
