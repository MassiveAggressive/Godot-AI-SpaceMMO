using LiteNetLib.Utils;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client (owner only): the whole hangar, after joining and after every hangar action.
/// <see cref="Error"/> is the outcome of the action that caused it (<see cref="HangarError.None"/> otherwise);
/// <see cref="Missing"/> the skill it asks for when it is <see cref="HangarError.SkillTooLow"/>.
/// </summary>
public readonly record struct HangarPacket(HangarError Error, HangarState State, Requirement Missing = default) : IPacket
{
    public PacketType Type => PacketType.Hangar;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put((byte)Error);
        if (Error == HangarError.SkillTooLow)
        {
            writer.Put((byte)Missing.Skill);
            writer.Put((byte)Missing.Level);
        }
        State.Serialize(writer);
    }

    public static HangarPacket Read(NetDataReader reader)
    {
        var error = (HangarError)reader.GetByte();
        var missing = error == HangarError.SkillTooLow
            ? new Requirement((SkillType)reader.GetByte(), reader.GetByte())
            : default;
        return new HangarPacket(error, HangarState.Read(reader), missing);
    }
}
