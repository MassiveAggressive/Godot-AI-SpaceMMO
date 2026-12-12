using LiteNetLib.Utils;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Social;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client: a chat message to show. <see cref="To"/> is set on private messages (so the sender sees whom
/// it wrote to); <see cref="FromFaction"/> colors the sender's name (0 for system messages).
/// </summary>
public readonly record struct ChatMessagePacket(ChatChannel Channel, string From, Faction FromFaction, string To,
    string Text) : IPacket
{
    public PacketType Type => PacketType.ChatMessage;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put((byte)Channel);
        writer.Put(From);
        writer.Put((byte)FromFaction);
        writer.Put(To);
        writer.Put(Text);
    }

    public static ChatMessagePacket Read(NetDataReader reader) =>
        new((ChatChannel)reader.GetByte(), reader.GetString(64), (Faction)reader.GetByte(), reader.GetString(64),
            reader.GetString(SocialRules.MaxChatLength * 2));
}
