using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.ZoneServer;

/// <summary>A ship on a map. Its position is not stored: it follows from <see cref="Move"/> and the time.</summary>
public sealed class ShipEntity(int id, EntityKind kind, string name, float speed, MoveState move)
{
    public int Id { get; } = id;
    public EntityKind Kind { get; } = kind;
    public string Name { get; } = name;
    public float Speed { get; set; } = speed;
    public MoveState Move { get; set; } = move;

    public EntitySpawnPacket ToSpawnPacket() => new(Id, Kind, Name, Move);
}
