using System.Numerics;

namespace SpaceMMO.Shared.World;

/// <summary>
/// A jump gate: a ship within <see cref="WorldConfig.GateRange"/> of <see cref="Position"/> may jump to map
/// <see cref="TargetMapId"/>, arriving next to that map's gate <see cref="TargetGateId"/> (the way back).
/// Gate ids are unique across all maps and part of the protocol (<c>JumpPacket</c>).
/// <para>
/// A one-way link has a gate on each side, but only one of them jumps: the other (<see cref="ExitOnly"/>) is where
/// ships come out, and its <see cref="TargetMapId"/>/<see cref="TargetGateId"/> name the gate that leads to it.
/// </para>
/// </summary>
public sealed record GateDefinition(int Id, Vector2 Position, int TargetMapId, int TargetGateId)
{
    /// <summary>Ships come out of it but cannot jump through it (the way back is closed).</summary>
    public bool ExitOnly { get; init; }
}
