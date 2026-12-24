using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.World;

/// <summary>
/// The eight star systems the maps of <see cref="MapCatalog"/> belong to. A faction has two: its home system
/// (f-1 .. f-5) and its outer one (f-6 .. f-10), each with the base on the innermost orbit. The shared maps are one
/// system and the pirates' maps another; a region of map numbers is never split except for the factions' two halves.
/// </summary>
public static class StarSystemCatalog
{
    public static readonly StarSystemDefinition Crossing = new("Kesişim", null,
        [MapCatalog.DeepMap, MapCatalog.UberMap, MapCatalog.OuterCrossing, MapCatalog.RichMiningMap, MapCatalog.MiningMap, MapCatalog.Crossing]);

    public static readonly StarSystemDefinition Pirates = new("Kızıl Pus", null,
        [MapCatalog.PirateOutpost, MapCatalog.PirateLair, MapCatalog.PirateFields, MapCatalog.PirateSouth, MapCatalog.PirateNorth, MapCatalog.PirateGate]);

    public static readonly IReadOnlyList<StarSystemDefinition> All =
    [
        Home("Aurelia", Faction.Helion), Outer("Halkyon", Faction.Helion),
        Home("Noktis", Faction.Vanta), Outer("Umbra", Faction.Vanta),
        Home("Ferrum", Faction.Kestrel), Outer("Kobalt", Faction.Kestrel),
        Crossing, Pirates,
    ];

    private static readonly Dictionary<int, StarSystemDefinition> ByMap =
        All.SelectMany(system => system.Planets.Select(id => (id, system))).ToDictionary(p => p.id, p => p.system);

    /// <summary>The system a map belongs to; a moon to its planet's.</summary>
    public static StarSystemDefinition Of(int mapId) =>
        ByMap.GetValueOrDefault(MapCatalog.Find(mapId)?.Planet ?? mapId) ?? throw new ArgumentOutOfRangeException(nameof(mapId), mapId, "In no star system.");

    /// <summary>Whether a gate on <paramref name="mapId"/> leads to another star system.</summary>
    public static bool LeavesSystem(int mapId, GateDefinition gate) => Of(mapId) != Of(gate.TargetMapId);

    private static StarSystemDefinition Home(string name, Faction faction) => new(name, faction, Maps(faction, [1, 2, 3, 4, 5]));

    private static StarSystemDefinition Outer(string name, Faction faction) => new(name, faction, Maps(faction, [10, 9, 8, 7, 6]));

    private static int[] Maps(Faction faction, int[] numbers) =>
        numbers.Select(number => MapCatalog.IdOf(MapCatalog.RegionOf(faction), number)).ToArray();
}
