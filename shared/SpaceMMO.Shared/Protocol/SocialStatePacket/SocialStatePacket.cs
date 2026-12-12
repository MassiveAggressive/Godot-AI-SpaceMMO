using LiteNetLib.Utils;
using SpaceMMO.Shared.Social;

namespace SpaceMMO.Shared.Protocol;

/// <summary>Server -> client (owner only): the player's group, clan and friends, after joining and every change.</summary>
public readonly record struct SocialStatePacket(SocialState State) : IPacket
{
    public PacketType Type => PacketType.SocialState;

    public void Serialize(NetDataWriter writer) => State.Serialize(writer);

    public static SocialStatePacket Read(NetDataReader reader) => new(SocialState.Read(reader));
}
