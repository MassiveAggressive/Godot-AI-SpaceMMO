using System.Collections.Generic;
using Godot;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.Space;

/// <summary>
/// How a map's planet or moon looks in space (docs/GEZEGEN-GORUNUMU.md). Only 1-1 and its moons have a look so far:
/// it is the trial map, the others follow once its look is approved and show plain space until then.
/// </summary>
/// <param name="Kind">The surface.</param>
/// <param name="Seed">Moves the pattern, so two of a kind differ.</param>
/// <param name="Low">The surface's low ground (an earthlike planet's oceans).</param>
/// <param name="High">Its high ground.</param>
/// <param name="Air">The colour of its atmosphere; its alpha how dense it is (0 none).</param>
/// <param name="AngularRadius">How large it appears on its own map, in degrees from its centre to its edge.</param>
public sealed record PlanetLook(PlanetKind Kind, float Seed, Color Low, Color High, Color Air, float AngularRadius)
{
    private static readonly Dictionary<int, PlanetLook> Looks = new()
    {
        [MapCatalog.IdOf(1, 1)] = new(PlanetKind.Earthlike, 3.7f, new Color("14406e"), new Color("5c7040"), new Color(0.35f, 0.6f, 1f, 0.8f), 12f),
        [MapCatalog.MoonIdOf(MapCatalog.IdOf(1, 1), 1)] = new(PlanetKind.Cratered, 1.3f, new Color("4c4e56"), new Color("92969f"), Colors.Transparent, 14f),
        [MapCatalog.MoonIdOf(MapCatalog.IdOf(1, 1), 2)] = new(PlanetKind.Cratered, 6.1f, new Color("4a443c"), new Color("8c8476"), Colors.Transparent, 14f),
    };

    /// <summary>The look of a map's planet or moon, or null if it has none yet.</summary>
    public static PlanetLook? Of(int mapId) => Looks.GetValueOrDefault(mapId);
}
