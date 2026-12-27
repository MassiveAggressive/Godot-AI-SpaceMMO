using LiteNetLib.Utils;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Client -> server: keeps a named fitting, a new one (its id 0) or in place of the one with its id (<see cref="SavedFittingRules.Save"/>). The whole
/// fitting goes along because it may have been tried out with things the pilot does not own. Anywhere; answered with a <see cref="HangarPacket"/>.
/// </summary>
public readonly record struct SaveFittingPacket(SavedFitting Fitting) : IPacket
{
    public PacketType Type => PacketType.SaveFitting;

    public void Serialize(NetDataWriter writer) => Fitting.Serialize(writer);

    public static SaveFittingPacket Read(NetDataReader reader) => new(SavedFitting.Read(reader));
}
