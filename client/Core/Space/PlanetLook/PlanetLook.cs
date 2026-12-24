using System.Collections.Generic;
using Godot;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.Space;

/// <summary>
/// How a map's planet or moon looks in space (docs/GEZEGEN-GORUNUMU.md). Only 1-1, its moons and 1-3 have a look so
/// far: they are the trial maps, the others follow once these are approved and show plain space until then.
/// </summary>
/// <param name="Kind">The surface.</param>
/// <param name="Seed">Moves the pattern, so two of a kind differ.</param>
/// <param name="Low">The surface's low ground (an earthlike planet's oceans, a gas giant's dark belts).</param>
/// <param name="High">Its high ground (a gas giant's bright zones).</param>
/// <param name="Air">The colour of its atmosphere; its alpha how dense it is (0 none).</param>
/// <param name="AngularRadius">How large it appears on its own map, in degrees from its centre to its edge.</param>
public sealed record PlanetLook(PlanetKind Kind, float Seed, Color Low, Color High, Color Air, float AngularRadius)
{
    private static readonly Dictionary<int, PlanetLook> Looks = new()
    {
        [MapCatalog.IdOf(1, 1)] = new(PlanetKind.Earthlike, 3.7f, new Color("0c3052"), new Color("5c7040"), new Color(0.32f, 0.56f, 1f, 1f), 12f),
        [MapCatalog.IdOf(1, 3)] = new(PlanetKind.GasGiant, 2.2555f, new Color("99602f"), new Color("e6d4b6"), new Color(0.95f, 0.85f, 0.7f, 0.14f), 16f),
        [MapCatalog.MoonIdOf(MapCatalog.IdOf(1, 1), 1)] = new(PlanetKind.Cratered, 1.3f, new Color("4a4a4c"), new Color("a3a19c"), Colors.Transparent, 14f),
        [MapCatalog.MoonIdOf(MapCatalog.IdOf(1, 1), 2)] = new(PlanetKind.Cratered, 6.1f, new Color("51483d"), new Color("a89a86"), Colors.Transparent, 14f),
    };

    /// <summary>The look of a map's planet or moon, or null if it has none yet.</summary>
    public static PlanetLook? Of(int mapId) => Looks.GetValueOrDefault(mapId);
}
