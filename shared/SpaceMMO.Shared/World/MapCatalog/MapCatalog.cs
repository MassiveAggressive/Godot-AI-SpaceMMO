using System.Numerics;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.World;

/// <summary>
/// The maps of the world. Each faction has a peaceful home map with a station; the shared frontier in the middle
/// has no station and allows fights between factions. Every home map has a gate to the frontier on its east edge,
/// and the frontier has a gate to each home map. Anyone may visit any map.
/// </summary>
public static class MapCatalog
{
    public const int Aurelia = 1;
    public const int Noktis = 2;
    public const int Ferrum = 3;
    public const int Frontier = 4;

    /// <summary>Where the home maps' gate to the frontier is.</summary>
    private static readonly Vector2 HomeGatePosition = new(1880, 600);

    public static readonly IReadOnlyList<MapDefinition> All =
    [
        Home(Aurelia, "Aurelia", Faction.Helion, frontierGate: 41),
        Home(Noktis, "Noktis", Faction.Vanta, frontierGate: 42),
        Home(Ferrum, "Ferrum", Faction.Kestrel, frontierGate: 43),
        new(Frontier, "Kesişim Kuşağı", HomeOf: null, HasStation: false, PvpAllowed: true,
        [
            new GateDefinition(41, new Vector2(150, 250), Aurelia, 11),
            new GateDefinition(42, new Vector2(150, 950), Noktis, 21),
            new GateDefinition(43, new Vector2(1850, 600), Ferrum, 31),
        ]),
    ];

    /// <summary>The map a new pilot starts on, and tests use by default.</summary>
    public static MapDefinition Default => All[0];

    public static bool Exists(int mapId) => Find(mapId) is not null;

    public static MapDefinition? Find(int mapId)
    {
        foreach (var map in All)
            if (map.Id == mapId) return map;
        return null;
    }

    public static MapDefinition Get(int mapId) =>
        Find(mapId) ?? throw new ArgumentOutOfRangeException(nameof(mapId), mapId, "No such map.");

    /// <summary>The faction's home map (where its new pilots start and where it respawns after dying on the frontier).</summary>
    public static int HomeOf(Faction faction)
    {
        foreach (var map in All)
            if (map.HomeOf == faction) return map.Id;
        return Default.Id;
    }

    /// <summary>
    /// The map to put a pilot on: its saved map if that still exists, otherwise its faction's home map.
    /// </summary>
    public static int Resolve(int savedMapId, Faction faction) => Exists(savedMapId) ? savedMapId : HomeOf(faction);

    /// <summary>
    /// Where a ship that jumps through <paramref name="gate"/> comes out: next to the gate on the other side,
    /// <see cref="WorldConfig.GateArrivalDistance"/> further into that map, so it is not sitting on the way back.
    /// </summary>
    public static (int MapId, Vector2 Position) Arrival(GateDefinition gate)
    {
        var exit = Get(gate.TargetMapId).FindGate(gate.TargetGateId)?.Position ?? WorldConfig.SpawnCenter;
        var inward = WorldConfig.SpawnCenter - exit;
        var position = inward.LengthSquared() > 1f
            ? exit + Vector2.Normalize(inward) * WorldConfig.GateArrivalDistance
            : exit;
        return (gate.TargetMapId, WorldConfig.ClampToMap(position));
    }

    private static MapDefinition Home(int id, string name, Faction faction, int frontierGate) =>
        new(id, name, faction, HasStation: true, PvpAllowed: false,
            [new GateDefinition(id * 10 + 1, HomeGatePosition, Frontier, frontierGate)]);
}
