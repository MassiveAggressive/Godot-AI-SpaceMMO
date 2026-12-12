using LiteNetLib.Utils;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client, sent once the pilot is on the map. <see cref="ServerTimeMs"/> gives the client a first clock
/// estimate before time sync round trips refine it; the pilot fields fill the HUD.
/// </summary>
public readonly record struct WelcomePacket(
    int PlayerEntityId,
    int TickRate,
    long ServerTimeMs,
    string PilotName,
    Faction Faction,
    long Xp,
    long Credits) : IPacket
{
    public PacketType Type => PacketType.Welcome;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(PlayerEntityId);
        writer.Put(TickRate);
        writer.Put(ServerTimeMs);
        writer.Put(PilotName);
        writer.Put((byte)Faction);
        writer.Put(Xp);
        writer.Put(Credits);
    }

    public static WelcomePacket Read(NetDataReader reader) =>
        new(reader.GetInt(), reader.GetInt(), reader.GetLong(), reader.GetString(), (Faction)reader.GetByte(),
            reader.GetLong(), reader.GetLong());
}
