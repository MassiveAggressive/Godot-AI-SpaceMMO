using System.Numerics;

namespace SpaceMMO.Shared.World;

/// <summary>
/// A jump gate: a ship within <see cref="WorldConfig.GateRange"/> of <see cref="Position"/> may jump to map
/// <see cref="TargetMapId"/>, arriving next to that map's gate <see cref="TargetGateId"/> (the way back).
/// Gate ids are unique across all maps and part of the protocol (<c>JumpPacket</c>).
/// </summary>
public sealed record GateDefinition(int Id, Vector2 Position, int TargetMapId, int TargetGateId);
