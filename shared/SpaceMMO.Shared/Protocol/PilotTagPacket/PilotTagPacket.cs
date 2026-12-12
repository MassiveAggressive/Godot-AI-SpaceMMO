using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>Server -> client: a pilot in view joined or left a clan; its ship now shows <see cref="ClanTag"/> (empty: none).</summary>
public readonly record struct PilotTagPacket(int EntityId, string ClanTag) : IPacket
{
    public PacketType Type => PacketType.PilotTag;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(EntityId);
        writer.Put(ClanTag);
    }

    public static PilotTagPacket Read(NetDataReader reader) => new(reader.GetInt(), reader.GetString(16));
}
