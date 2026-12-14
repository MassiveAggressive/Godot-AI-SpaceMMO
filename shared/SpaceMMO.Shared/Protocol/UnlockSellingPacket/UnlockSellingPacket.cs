using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Client -> server: unlocks selling for this session with <see cref="Token"/>, which the account API gave for the
/// pilot's password (short-lived, signed). The server answers with a <see cref="SellLockPacket"/>.
/// </summary>
public readonly record struct UnlockSellingPacket(string Token) : IPacket
{
    public const int MaxTokenLength = 2048;

    public PacketType Type => PacketType.UnlockSelling;

    public void Serialize(NetDataWriter writer) => writer.Put(Token);

    public static UnlockSellingPacket Read(NetDataReader reader) => new(reader.GetString(MaxTokenLength));
}
