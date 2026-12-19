using System.Numerics;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.World;

/// <summary>
/// One map of the world, as both the client and the servers see it. All maps are
/// <see cref="WorldConfig.MapWidth"/> x <see cref="WorldConfig.MapHeight"/> for now.
/// </summary>
/// <param name="Id">Stored with the pilot and sent in <c>WelcomePacket</c>: never renumber one. It reads like the
/// code: map "2-5" is 25.</param>
/// <param name="Name">The map's code ("1-1" .. "3-8", "4-1" .. "4-3", "5-1" .. "5-3"), shown to players.</param>
/// <param name="HomeOf">The faction whose home map (first base, where its new pilots start) this is.</param>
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
    /// <summary>The faction whose territory this is (null for the shared maps, 4-x and 5-x).</summary>
    public Faction? Owner { get; init; }

    /// <summary>
    /// How far out the map is, 1..8 (the second number of its code; 4-1 counts as 4, 4-2 and 4-3 as 7, the pirate maps as 8): sets how
    /// strong its NPCs are and where its pilots come back after death.
    /// From 5 on, kills also pay <c>Economy.Currency.Eter</c>.
    /// </summary>
    public int Tier { get; init; } = 1;

    /// <summary>
    /// The station is an outpost (5-2): a safe zone with the shop and a trade post that takes pirate materials for energy, but no
    /// hangar: nothing is fitted or taken off there, and nobody comes back there after death.
    /// </summary>
    public bool Outpost { get; init; }

    /// <summary>A pirate map (5-1 .. 5-3): reached only through 4-3 and one way, never by teleporter.</summary>
    public bool Pirate { get; init; }

    public bool IsAtStation(Vector2 point) =>
        HasStation && Vector2.Distance(point, WorldConfig.StationPosition) <= WorldConfig.StationRadius;

    /// <summary>At a station whose hangar takes changes (fitting, taking off, changing ships): not an outpost.</summary>
    public bool IsAtHangar(Vector2 point) => !Outpost && IsAtStation(point);

    /// <summary>At an outpost's station.</summary>
    public bool IsAtOutpost(Vector2 point) => Outpost && IsAtStation(point);

    /// <summary>At the station's trade post, where materials are sold (pirate ones only at the outpost's).</summary>
    public bool IsAtTradePost(Vector2 point) =>
        HasStation && Vector2.Distance(point, WorldConfig.TradePostPosition) <= WorldConfig.TradePostRange;

    public GateDefinition? FindGate(int gateId)
    {
        foreach (var gate in Gates)
            if (gate.Id == gateId) return gate;
        return null;
    }

    /// <summary>
    /// The nearest gate within <see cref="WorldConfig.GateRange"/> of <paramref name="point"/> that can be jumped
    /// through (not <see cref="GateDefinition.ExitOnly"/>), if any.
    /// </summary>
    public GateDefinition? GateInRange(Vector2 point)
    {
        GateDefinition? best = null;
        var bestDistance = WorldConfig.GateRange;
        foreach (var gate in Gates)
        {
            if (gate.ExitOnly) continue;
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
