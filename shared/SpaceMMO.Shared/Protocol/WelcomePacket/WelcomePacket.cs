using LiteNetLib.Utils;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client, sent when the pilot is put on a map: on joining, and again after a jump to another map of the
/// same server (the client then clears the old map). <see cref="ServerTimeMs"/> gives the client a first clock
/// estimate before time sync round trips refine it; the pilot fields fill the HUD.
/// </summary>
public readonly record struct WelcomePacket(
    int PlayerEntityId,
    int MapId,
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
        writer.Put(MapId);
        writer.Put(TickRate);
        writer.Put(ServerTimeMs);
        writer.Put(PilotName);
        writer.Put((byte)Faction);
        writer.Put(Xp);
        writer.Put(Credits);
    }

    public static WelcomePacket Read(NetDataReader reader) =>
        new(reader.GetInt(), reader.GetInt(), reader.GetInt(), reader.GetLong(), reader.GetString(), (Faction)reader.GetByte(),
            reader.GetLong(), reader.GetLong());
}
