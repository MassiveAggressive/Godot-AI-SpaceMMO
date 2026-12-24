using System.Collections.Generic;
using Godot;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.Space;

/// <summary>
/// How a map's planet or moon looks in space (docs/GEZEGEN-GORUNUMU.md). Only the first faction's planets and
/// a few moons, one of each kind, have a look so far: the others follow once these are approved and show plain space.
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
        [MapCatalog.IdOf(1, 2)] = new(PlanetKind.Desert, 1.9f, new Color("8a4526"), new Color("cf8f5c"), new Color(0.95f, 0.66f, 0.46f, 0.45f), 11f)
            { Accent = new Color("4a2c22") },
        [MapCatalog.IdOf(1, 3)] = new(PlanetKind.GasGiant, 2.2555f, new Color("99602f"), new Color("e6d4b6"), new Color(0.95f, 0.85f, 0.7f, 0.14f), 16f)
            { Accent = new Color("994518") },
        [MapCatalog.IdOf(1, 4)] = new(PlanetKind.Volcanic, 5.3f, new Color("2a2523"), new Color("5e5048"), new Color(0.9f, 0.5f, 0.32f, 0.3f), 11f)
            { Accent = new Color("7a4a2a"), Amount = 0.35f },
        [MapCatalog.IdOf(1, 5)] = new(PlanetKind.GasGiant, 4.4f, new Color("3f8fb8"), new Color("a5dce6"), new Color(0.55f, 0.85f, 1f, 0.3f), 15f)
            { Accent = new Color("2a6a9c"), Amount = 0.3f },
        [MapCatalog.IdOf(1, 6)] = new(PlanetKind.Ice, 2.6f, new Color("6f8ba0"), new Color("aebfca"), new Color(0.6f, 0.8f, 1f, 0.2f), 11f)
            { Accent = new Color("7a5a48") },
        [MapCatalog.IdOf(1, 7)] = new(PlanetKind.GasGiant, 6.8f, new Color("b0925c"), new Color("ead9a8"), new Color(0.95f, 0.88f, 0.7f, 0.14f), 10f)
            { Accent = new Color("8f6a3c"), Amount = 0.45f, Ring = new Color("dccaa4") },
        [MapCatalog.IdOf(1, 8)] = new(PlanetKind.GasGiant, 9.1f, new Color("1f3a8c"), new Color("8fa8e0"), new Color(0.5f, 0.65f, 1f, 0.35f), 16f)
            { Accent = new Color("142458"), Amount = 1.35f },
        [MapCatalog.IdOf(1, 9)] = new(PlanetKind.Volcanic, 7.7f, new Color("1c1716"), new Color("453832"), new Color(1f, 0.42f, 0.2f, 0.55f), 11f)
            { Accent = new Color("5a2c1a"), Amount = 0.78f },
        [MapCatalog.IdOf(1, 10)] = new(PlanetKind.City, 4.1f, new Color("181d26"), new Color("59616c"), new Color(0.45f, 0.62f, 0.9f, 0.7f), 12f)
            { Accent = new Color("1c2a18") },
        [Moon(1, 1, 1)] = new(PlanetKind.Cratered, 1.3f, new Color("4a4a4c"), new Color("a3a19c"), Colors.Transparent, 14f),
        [Moon(1, 1, 2)] = new(PlanetKind.Cratered, 6.1f, new Color("51483d"), new Color("a89a86"), Colors.Transparent, 14f),
        [Moon(1, 4, 1)] = new(PlanetKind.Rifted, 3.2f, new Color("5a3c2c"), new Color("a67c5c"), Colors.Transparent, 14f)
            { Accent = new Color("2c1c16") },
        [Moon(5, 2, 1)] = new(PlanetKind.Crystal, 8.3f, new Color("3c3a42"), new Color("8a8690"), Colors.Transparent, 14f)
            { Accent = new Color("8a4fd8") },
    };

    /// <summary>A third colour: a giant's great storm and darkest belts, a desert's bare sand, the cracks in ice, a
    /// crystal.</summary>
    public Color Accent { get; init; } = Colors.Black;
    /// <summary>How wild it is: a giant's winds (1 as on Jupiter), or how much of a volcanic world is molten.</summary>
    public float Amount { get; init; } = 1f;
    /// <summary>The colour of its ring, if it has one.</summary>
    public Color? Ring { get; init; }

    private static int Moon(int region, int planet, int moon) => MapCatalog.MoonIdOf(MapCatalog.IdOf(region, planet), moon);

    /// <summary>The look of a map's planet or moon, or null if it has none yet.</summary>
    public static PlanetLook? Of(int mapId) => Looks.GetValueOrDefault(mapId);
}
