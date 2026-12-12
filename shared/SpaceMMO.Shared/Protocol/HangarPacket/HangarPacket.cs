using LiteNetLib.Utils;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client (owner only): the whole hangar, after joining and after every hangar action.
/// <see cref="Error"/> is the outcome of the action that caused it (<see cref="HangarError.None"/> otherwise).
/// </summary>
public readonly record struct HangarPacket(HangarError Error, HangarState State) : IPacket
{
    public PacketType Type => PacketType.Hangar;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put((byte)Error);
        State.Serialize(writer);
    }

    public static HangarPacket Read(NetDataReader reader) => new((HangarError)reader.GetByte(), HangarState.Read(reader));
}
