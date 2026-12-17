using LiteNetLib.Utils;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Client -> server: use the extra of <see cref="Item"/> fitted to the ship. The teleporter takes the ship to
/// <see cref="MapId"/> (picked on the star system chart) after <see cref="HangarRules.TeleportDelayMs"/>. The server
/// checks it is fitted and ready and that the map exists.
/// </summary>
public readonly record struct UseExtraPacket(ItemType Item, int MapId) : IPacket
{
    public PacketType Type => PacketType.UseExtra;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put((byte)Item);
        writer.Put(MapId);
    }

    public static UseExtraPacket Read(NetDataReader reader) => new((ItemType)reader.GetByte(), reader.GetInt());
}
