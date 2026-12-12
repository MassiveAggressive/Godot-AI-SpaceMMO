using System.Numerics;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.World;

/// <summary>
/// One map of the world, as both the client and the servers see it. All maps are
/// <see cref="WorldConfig.MapWidth"/> x <see cref="WorldConfig.MapHeight"/> for now.
/// </summary>
/// <param name="Id">Stored with the pilot and sent in <c>WelcomePacket</c>: never renumber one.</param>
/// <param name="HomeOf">The faction whose home map this is; null for shared maps.</param>
/// <param name="HasStation">A base station (shop, hangar, safe zone, respawn point) at <see cref="WorldConfig.StationPosition"/>.</param>
/// <param name="PvpAllowed">Players of different factions may fire at each other (outside safe zones).</param>
public sealed record MapDefinition(
    int Id,
    string Name,
    Faction? HomeOf,
    bool HasStation,
    bool PvpAllowed,
    IReadOnlyList<GateDefinition> Gates)
{
    public bool IsAtStation(Vector2 point) =>
        HasStation && Vector2.Distance(point, WorldConfig.StationPosition) <= WorldConfig.StationRadius;

    public GateDefinition? FindGate(int gateId)
    {
        foreach (var gate in Gates)
            if (gate.Id == gateId) return gate;
        return null;
    }

    /// <summary>The nearest gate within <see cref="WorldConfig.GateRange"/> of <paramref name="point"/>, if any.</summary>
    public GateDefinition? GateInRange(Vector2 point)
    {
        GateDefinition? best = null;
        var bestDistance = WorldConfig.GateRange;
        foreach (var gate in Gates)
        {
            var distance = Vector2.Distance(point, gate.Position);
            if (distance > bestDistance) continue;
            best = gate;
            bestDistance = distance;
        }
        return best;
    }

    public bool IsInGateRange(GateDefinition gate, Vector2 point) =>
        Vector2.Distance(point, gate.Position) <= WorldConfig.GateRange;
}
