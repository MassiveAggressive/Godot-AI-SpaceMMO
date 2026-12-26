using LiteNetLib.Utils;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client: the wreck of <see cref="PilotName"/>'s ship lies at (<see cref="X"/>, <see cref="Y"/>). Everyone on the map gets it
/// (on arrival too), and anyone may take what is in it with a <see cref="CollectLootPacket"/>; a <see cref="LootGonePacket"/> says it is gone.
/// </summary>
public readonly record struct WreckPacket(int WreckId, string PilotName, ShipType Ship, float X, float Y) : IPacket
{
    public PacketType Type => PacketType.Wreck;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(WreckId);
        writer.Put(PilotName);
        writer.Put((byte)Ship);
        writer.Put(X);
        writer.Put(Y);
    }

    public static WreckPacket Read(NetDataReader reader) =>
        new(reader.GetInt(), reader.GetString(64), (ShipType)reader.GetByte(), reader.GetFloat(), reader.GetFloat());
}
