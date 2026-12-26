using System.Numerics;

namespace SpaceMMO.Shared.World;

/// <summary>
/// One of a map's two warp towers: every warp arrives at one, and within <see cref="WorldConfig.ShelterRadius"/> of it
/// ships are safe and warp away quickly (<see cref="WarpRules"/>).
/// </summary>
public sealed record TowerDefinition(int MapId, TowerSide Side, Vector2 Position)
{
    /// <summary>What players call it.</summary>
    public string Name => NameOf(Side);

    public static string NameOf(TowerSide side) => side == TowerSide.Left ? "Sol kule" : "Sağ kule";
}
