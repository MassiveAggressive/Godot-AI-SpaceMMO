using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.Space;

/// <summary>
/// How a map's planet or moon looks in space (docs/GEZEGEN-GORUNUMU.md). The map decides the kind; everything else
/// is rolled from the map's id, so it is the same for every player and on every visit, and no two worlds of a kind
/// are alike.
/// </summary>
/// <param name="Kind">The surface.</param>
/// <param name="Seed">Moves the pattern, so two of a kind differ.</param>
/// <param name="Low">The surface's low ground (an earthlike planet's oceans, a gas giant's dark belts).</param>
/// <param name="High">Its high ground (a gas giant's bright zones, an earthlike planet's plants).</param>
/// <param name="Air">The colour of its atmosphere; its alpha how dense it is (0 none).</param>
/// <param name="AngularRadius">How large it appears on its own map, in degrees from its centre to its edge.</param>
public sealed record PlanetLook(PlanetKind Kind, float Seed, Color Low, Color High, Color Air, float AngularRadius)
{
    /// <summary>A family of colours a kind of world comes in.</summary>
    private sealed record Palette(string Low, string High, string Accent, string Air = "ffffff");

    private static readonly Dictionary<PlanetKind, Palette[]> Palettes = new()
    {
        [PlanetKind.Earthlike] =
        [
            new("0c3052", "5c7040", "000000", "528fff"), new("0b3f4a", "7a5a34", "000000", "6fb4e8"), new("1a2a58", "3f7468", "000000", "7a8cff"),
        ],
        [PlanetKind.Cratered] =
        [
            new("4a4a4c", "a3a19c", "8a8378"), new("51483d", "a89a86", "6e5a48"), new("3a4048", "8d97a3", "b0aca4"), new("2e2c2c", "6b6764", "8c7f70"),
            new("5c5248", "c2b8a4", "7c8288"),
        ],
        [PlanetKind.GasGiant] =
        [
            new("99602f", "e6d4b6", "994518", "f2d9b3"), new("7c4a3c", "e0b89c", "5c2a2c", "f0c0a8"), new("6e6a3c", "dcd8a8", "a87830", "e8e4b8"),
        ],
        [PlanetKind.Desert] =
        [
            new("8a4526", "cf8f5c", "4a2c22", "f2a875"), new("7a5a34", "d8b880", "5a3c28", "f0cc98"), new("6a2c20", "b85c3c", "2c1c1c", "e88868"),
            new("6c5c4c", "c0a88c", "8a4a30", "e0c4a4"),
        ],
        [PlanetKind.Volcanic] =
        [
            new("2a2523", "5e5048", "7a4a2a", "e68052"), new("1c1a1e", "44424a", "6a5a30", "d87860"), new("33201c", "6c4438", "8c7a3c", "f08c58"),
        ],
        [PlanetKind.Ice] =
        [
            new("6f8ba0", "aebfca", "7a5a48", "99ccff"), new("5c94a8", "a8c8cc", "3c6470", "a0e4f0"), new("7c7886", "b0a8aa", "8a4c3c", "d8ccf0"),
            new("7c8c80", "bcc4b0", "6a6a3c", "c4e0cc"),
        ],
        [PlanetKind.City] =
        [
            new("181d26", "59616c", "1c2a18", "739eE6"), new("241e1a", "6c6054", "2c2c18", "d0a478"), new("141c22", "4c6468", "102c2c", "6cc4d0"),
        ],
        [PlanetKind.Rifted] =
        [
            new("5a3c2c", "a67c5c", "2c1c16"), new("6a3428", "b06a4c", "2c1412"), new("54483c", "a08c70", "241c18"), new("4c3034", "94686a", "20141a"),
        ],
        [PlanetKind.Crystal] =
        [
            new("3c3a42", "8a8690", "8a4fd8"), new("342c38", "7c6c78", "d048a8"), new("2c3440", "74808c", "4c74e0"),
        ],
    };

    // The giants come in more families, by where they are.
    private static readonly Palette[] IceGiants =
        [new("3f8fb8", "a5dce6", "2a6a9c", "8cd9ff"), new("3c9c94", "b0e8d8", "20706c", "98f0e0"), new("5874b8", "b8cced", "384c98", "a8c0ff")];
    private static readonly Palette[] RingedGiants =
        [new("b0925c", "ead9a8", "8f6a3c", "f2e0b3"), new("a07468", "ecccb8", "784840", "f4d0c0"), new("7c8c94", "d4dcd8", "586c7c", "d0e0ec")];
    private static readonly Palette[] StormyGiants =
        [new("1f3a8c", "8fa8e0", "142458", "80a6ff"), new("24605c", "94ccb4", "103c44", "88e0cc"), new("4c2c78", "b498d8", "2c1850", "b090ff")];

    private static readonly Dictionary<int, PlanetLook> Looks = MapCatalog.All.ToDictionary(map => map.Id, Roll);

    /// <summary>A third colour: a giant's great storm and darkest belts, a desert's bare sand, the cracks in ice, a
    /// crystal.</summary>
    public Color Accent { get; init; } = Colors.Black;
    /// <summary>How wild it is: a giant's winds (1 as on Jupiter), or how much of a volcanic world is molten.</summary>
    public float Amount { get; init; } = 1f;
    /// <summary>What sets it apart from others of its kind, 0 to 1 each: how much sea or lava, how many craters or bands,
    /// how large the caps or storms. <c>PlanetMap.gdshaderinc</c> says what each means for a kind.</summary>
    public Vector4 Chance { get; init; }
    public Vector4 ChanceB { get; init; }
    /// <summary>How its axis leans, sideways and towards the camera.</summary>
    public Vector2 Tilt { get; init; }
    /// <summary>The colour of its ring, if it has one; its alpha how dense it is.</summary>
    public Color? Ring { get; init; }
    /// <summary>The ring's inner and outer edge, in the planet's radii.</summary>
    public Vector2 RingEdges { get; init; }

    /// <summary>The look of a map's planet or moon, or null if there is no such map.</summary>
    public static PlanetLook? Of(int mapId) => Looks.GetValueOrDefault(mapId);

    private static PlanetLook Roll(MapDefinition map)
    {
        // Seeded, .NET's generator gives the same numbers on every machine.
        var random = new Random((int)(Scramble((uint)map.Id) >> 1));
        float Next(float from = 0f, float to = 1f) => from + (to - from) * random.NextSingle();

        var (kind, colors, size) = KindOf(map, random);
        // The factions' planets of a kind take its families in turn; the others any.
        var palette = map is { Owner: not null, Planet: null } ? colors[(map.Id / 100 - 1) % colors.Length] : colors[random.Next(colors.Length)];
        var (hue, strength, light) = (Next(-0.025f, 0.025f), Next(0.8f, 1.25f), Next(0.85f, 1.15f));
        Color Shift(string code, float alpha = 1f)
        {
            var color = new Color(code);
            return Color.FromHsv(Mathf.PosMod(color.H + hue, 1f), Mathf.Min(color.S * strength, 1f), Mathf.Min(color.V * light, 1f), alpha);
        }

        var number = MapCatalog.NumberOf(map.Id);
        var giant = kind == PlanetKind.GasGiant;
        var air = map.IsMoon ? 0f : kind switch
        {
            PlanetKind.Earthlike => Next(0.8f, 1.1f),
            PlanetKind.City => Next(0.5f, 0.8f),
            PlanetKind.Desert => Next(0.25f, 0.6f),
            PlanetKind.Volcanic => Next(0.25f, 0.55f),
            PlanetKind.GasGiant => Next(0.14f, 0.32f),
            PlanetKind.Ice => Next(0.1f, 0.3f),
            _ => 0f,
        };
        var amount = kind switch
        {
            PlanetKind.GasGiant => map.Owner is null ? Next(0.8f, 1.5f) : number switch
                { 5 => Next(0.2f, 0.5f), 7 => Next(0.35f, 0.7f), 8 => Next(1.1f, 1.5f), _ => Next(0.75f, 1.2f) },
            PlanetKind.Volcanic => map.IsMoon || map.Owner is null ? Next(0.12f, 0.5f) : number == 9 ? Next(0.62f, 0.85f) : Next(0.25f, 0.45f),
            _ => 1f,
        };
        var ringed = number == 7 || map.Id is MapCatalog.MiningMap or MapCatalog.RichMiningMap;
        var ring = ringed ? Next(0.75f, 0.95f) : giant && random.NextSingle() < 0.35f ? Next(0.12f, 0.35f) : 0f;
        var inner = Next(1.25f, 1.6f);
        return new PlanetLook(kind, Next(0f, 40f), Shift(palette.Low), Shift(palette.High), Shift(palette.Air, air), size * Next(0.93f, 1.07f))
        {
            Accent = Shift(palette.Accent), Amount = amount,
            Chance = new Vector4(Next(), Next(), Next(), Next()), ChanceB = new Vector4(Next(), Next(), Next(), Next()),
            Tilt = giant || ring > 0f ? new Vector2(Next(-0.5f, 0.5f), ring > 0f ? Next(0.25f, 0.55f) : Next(-0.3f, 0.3f)) : new Vector2(Next(-0.6f, 0.6f), Next(-0.4f, 0.4f)),
            Ring = ring > 0f ? Shift(palette.High, ring) : null,
            RingEdges = new Vector2(inner, Mathf.Min(inner + (ringed ? Next(0.55f, 1f) : Next(0.15f, 0.5f)), 2.3f)),
        };
    }

    /// <summary>Neighbouring ids must not give neighbouring seeds: their first rolls would be alike.</summary>
    private static uint Scramble(uint id)
    {
        id = (id ^ id >> 16) * 0x45d9f3bu;
        id = (id ^ id >> 16) * 0x45d9f3bu;
        return id ^ id >> 16;
    }

    /// <summary>What a map's body is made of, the colours it may have and about how large it appears.</summary>
    private static (PlanetKind, Palette[], float) KindOf(MapDefinition map, Random random)
    {
        (PlanetKind, Palette[], float) Plain(PlanetKind kind, float size) => (kind, Palettes[kind], size);
        if (map.IsMoon)
        {
            // Mostly rock, but moons may be frozen, dusty or alive with volcanoes as well.
            var roll = random.NextSingle();
            var moon = map.MoonJob == MoonJob.Mining
                ? map.Pirate ? PlanetKind.Crystal : roll < 0.7f ? PlanetKind.Cratered : PlanetKind.Ice
                : roll < 0.5f ? PlanetKind.Rifted : roll < 0.75f ? PlanetKind.Desert : PlanetKind.Volcanic;
            return Plain(moon, 14f);
        }
        if (map.Owner is not null)
            return MapCatalog.NumberOf(map.Id) switch
            {
                1 => Plain(PlanetKind.Earthlike, 12f),
                2 => Plain(PlanetKind.Desert, 11f),
                3 => Plain(PlanetKind.GasGiant, 16f),
                4 => Plain(PlanetKind.Volcanic, 11f),
                5 => (PlanetKind.GasGiant, IceGiants, 15f),
                6 => Plain(PlanetKind.Ice, 11f),
                7 => (PlanetKind.GasGiant, RingedGiants, 10f),
                8 => (PlanetKind.GasGiant, StormyGiants, 16f),
                9 => Plain(PlanetKind.Volcanic, 11f),
                _ => Plain(PlanetKind.City, 12f),
            };
        return map.Id switch
        {
            MapCatalog.Crossing => (PlanetKind.Desert, [new("5c5038", "b0a078", "3c3828", "d8c898")], 12f),
            MapCatalog.MiningMap => (PlanetKind.Rifted, [new("5c4c3c", "a08c70", "2c2018")], 9f),
            MapCatalog.RichMiningMap => (PlanetKind.Desert, [new("8c6424", "dcb458", "5c3c18", "f0d080")], 9f),
            MapCatalog.OuterCrossing => (PlanetKind.GasGiant, [new("3c4470", "98a0cc", "242850", "a0a8f0")], 16f),
            MapCatalog.UberMap => (PlanetKind.GasGiant, [new("80307c", "e09cd4", "4c1854", "f098f0")], 16f),
            MapCatalog.DeepMap => (PlanetKind.Volcanic, [new("121216", "2c2c38", "20202c", "6870a0")], 12f),
            MapCatalog.PirateFields => (PlanetKind.Crystal, [new("382c40", "80708c", "9a50e0")], 12f),
            MapCatalog.PirateOutpost => (PlanetKind.City, [new("20242c", "68707c", "2c2420", "a08c90")], 11f),
            _ => random.Next(3) switch
            {
                0 => (PlanetKind.Desert, [new("5c1c14", "8c3c26", "241010", "e06848")], 11f),
                1 => (PlanetKind.Rifted, [new("5c2018", "a04c34", "200c0c")], 11f),
                _ => (PlanetKind.Volcanic, [new("2c1412", "64342c", "7c3c20", "e85838")], 11f),
            },
        };
    }
}
