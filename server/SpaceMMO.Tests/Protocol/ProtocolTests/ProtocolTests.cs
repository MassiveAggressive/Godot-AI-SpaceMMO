using LiteNetLib.Utils;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Tests;

public class ProtocolTests
{
    private static NetDataReader RoundTrip<T>(T packet, PacketType expectedType) where T : IPacket
    {
        var writer = PacketIO.Write(new NetDataWriter(), packet);
        var reader = new NetDataReader(writer.CopyData());
        Assert.True(PacketIO.TryReadType(reader, out var type));
        Assert.Equal(expectedType, type);
        return reader;
    }

    [Fact]
    public void Hello_round_trips()
    {
        var sent = new HelloPacket(7, "Pilot_42");
        Assert.Equal(sent, HelloPacket.Read(RoundTrip(sent, PacketType.Hello)));
    }

    [Fact]
    public void Welcome_round_trips()
    {
        var sent = new WelcomePacket(3, 20, "Hoş geldin!");
        Assert.Equal(sent, WelcomePacket.Read(RoundTrip(sent, PacketType.Welcome)));
    }

    [Fact]
    public void Error_round_trips()
    {
        var sent = new ErrorPacket(ErrorCode.InvalidName, "bad name");
        Assert.Equal(sent, ErrorPacket.Read(RoundTrip(sent, PacketType.Error)));
    }

    [Fact]
    public void Writer_is_reset_between_packets()
    {
        var writer = new NetDataWriter();
        PacketIO.Write(writer, new HelloPacket(1, "First_Long_Name"));
        PacketIO.Write(writer, new HelloPacket(1, "Abc"));
        var reader = new NetDataReader(writer.CopyData());
        Assert.True(PacketIO.TryReadType(reader, out _));
        Assert.Equal("Abc", HelloPacket.Read(reader).PlayerName);
        Assert.True(reader.EndOfData);
    }

    [Theory]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { 0 })]
    [InlineData(new byte[] { 250 })]
    public void Unknown_or_missing_type_is_rejected(byte[] data)
    {
        Assert.False(PacketIO.TryReadType(new NetDataReader(data), out _));
    }

    [Fact]
    public void Overlong_name_reads_as_empty()
    {
        var reader = RoundTrip(new HelloPacket(1, new string('x', 100)), PacketType.Hello);
        Assert.Equal("", HelloPacket.Read(reader).PlayerName);
    }
}
