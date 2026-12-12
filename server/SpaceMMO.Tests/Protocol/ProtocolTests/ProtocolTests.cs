using System.Numerics;
using LiteNetLib.Utils;
using SpaceMMO.Shared.Movement;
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
        var sent = new WelcomePacket(3, 20, 123_456_789_012L, "Hoş geldin!");
        Assert.Equal(sent, WelcomePacket.Read(RoundTrip(sent, PacketType.Welcome)));
    }

    [Fact]
    public void Error_round_trips()
    {
        var sent = new ErrorPacket(ErrorCode.InvalidName, "bad name");
        Assert.Equal(sent, ErrorPacket.Read(RoundTrip(sent, PacketType.Error)));
    }

    [Fact]
    public void MoveTo_round_trips()
    {
        var sent = new MoveToPacket(12.5f, -3.25f);
        Assert.Equal(sent, MoveToPacket.Read(RoundTrip(sent, PacketType.MoveTo)));
    }

    [Fact]
    public void TimeSync_round_trips()
    {
        var request = new TimeSyncRequestPacket(98765.4321);
        Assert.Equal(request, TimeSyncRequestPacket.Read(RoundTrip(request, PacketType.TimeSyncRequest)));

        var response = new TimeSyncResponsePacket(98765.4321, 5_000_000_000L);
        Assert.Equal(response, TimeSyncResponsePacket.Read(RoundTrip(response, PacketType.TimeSyncResponse)));
    }

    [Fact]
    public void Entity_packets_round_trip()
    {
        var move = new MoveState(new Vector2(1, 2), new Vector2(300, 400), 30f, 4_000_000_000L);

        var spawn = new EntitySpawnPacket(7, EntityKind.PlayerShip, "Pilot_7", move);
        Assert.Equal(spawn, EntitySpawnPacket.Read(RoundTrip(spawn, PacketType.EntitySpawn)));

        var moved = new EntityMovePacket(7, move);
        Assert.Equal(moved, EntityMovePacket.Read(RoundTrip(moved, PacketType.EntityMove)));

        var despawn = new EntityDespawnPacket(7);
        Assert.Equal(despawn, EntityDespawnPacket.Read(RoundTrip(despawn, PacketType.EntityDespawn)));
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
