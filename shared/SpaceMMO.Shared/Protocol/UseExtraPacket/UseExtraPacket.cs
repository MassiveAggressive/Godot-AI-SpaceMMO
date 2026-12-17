using LiteNetLib.Utils;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Client -> server: use the extra of <see cref="Item"/> fitted to the ship (the teleporter: off to the nearer base
/// after <see cref="HangarRules.TeleportDelayMs"/>). The server checks it is fitted and ready.
/// </summary>
public readonly record struct UseExtraPacket(ItemType Item) : IPacket
{
    public PacketType Type => PacketType.UseExtra;

    public void Serialize(NetDataWriter writer) => writer.Put((byte)Item);

    public static UseExtraPacket Read(NetDataReader reader) => new((ItemType)reader.GetByte());
}
