using LiteNetLib.Utils;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client (owner only): the pilot's skills and quests, sent when they move on in play (a kill, materials
/// collected). Changes made by commands come in the whole hangar instead.
/// </summary>
public readonly record struct ProgressPacket(SkillState Skills, QuestState Quests) : IPacket
{
    public PacketType Type => PacketType.Progress;

    public void Serialize(NetDataWriter writer)
    {
        Skills.Serialize(writer);
        Quests.Serialize(writer);
    }

    public static ProgressPacket Read(NetDataReader reader) => new(SkillState.Read(reader), QuestState.Read(reader));
}
