using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Bots;

/// <summary>A ship a bot can see: just what it needs to pick targets and chase them.</summary>
public sealed class BotContact(int id, EntityKind kind, ShipType type, MoveState move)
{
    public int Id { get; } = id;
    public EntityKind Kind { get; } = kind;
    public ShipType Type { get; } = type;
    public MoveState Move { get; set; } = move;
}
