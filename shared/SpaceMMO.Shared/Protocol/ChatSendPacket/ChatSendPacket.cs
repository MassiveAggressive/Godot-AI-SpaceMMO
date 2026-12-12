using LiteNetLib.Utils;
using SpaceMMO.Shared.Social;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Client -> server: a chat message on <see cref="Channel"/>. <see cref="Target"/> is the recipient's pilot name for
/// <see cref="ChatChannel.Private"/>, empty otherwise.
/// </summary>
public readonly record struct ChatSendPacket(ChatChannel Channel, string Target, string Text) : IPacket
{
    public PacketType Type => PacketType.ChatSend;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put((byte)Channel);
        writer.Put(Target);
        writer.Put(Text);
    }

    public static ChatSendPacket Read(NetDataReader reader) =>
        new((ChatChannel)reader.GetByte(), reader.GetString(64), reader.GetString(SocialRules.MaxChatLength * 2));
}
