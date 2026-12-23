using LiteNetLib.Utils;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Client -> server: a shop, hangar or ammunition command. The server answers with a <see cref="HangarPacket"/>.
/// The meaning of <see cref="Arg"/>, <see cref="Count"/> and <see cref="Target"/> depends on <see cref="Action"/>.
/// <see cref="Ship"/> is the ship whose layout a fitting command changes (null: the active ship): a ship can be
/// edited without flying it.
/// </summary>
public readonly record struct HangarActionPacket(HangarActionType Action, int Arg, int Count = 0, int Target = 0,
    ShipId? Ship = null) : IPacket
{
    /// <summary>On the wire for "the active ship".</summary>
    internal const int NoShip = 0;

    public PacketType Type => PacketType.HangarAction;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put((byte)Action);
        writer.Put(Arg);
        writer.Put(Count);
        writer.Put(Target);
        writer.Put(Ship is { } ship ? ship.Value : NoShip);
    }

    public static HangarActionPacket Read(NetDataReader reader) =>
        new((HangarActionType)reader.GetByte(), reader.GetInt(), reader.GetInt(), reader.GetInt(), ReadShip(reader));

    internal static ShipId? ReadShip(NetDataReader reader) =>
        reader.GetInt() is var ship && ship != NoShip ? new ShipId(ship) : null;
}
