using System.Collections.Generic;
using Godot;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.Space;

/// <summary>
/// The colours of the star systems: their star's light, on the Yıldız Sistemi chart as well as in space, and the two
/// colours of the nebula behind their maps.
/// </summary>
public sealed record StarLook(Color Light, Color Nebula, Color NebulaAccent)
{
    private static readonly Dictionary<StarSystemDefinition, StarLook> Looks = new()
    {
        [StarSystemCatalog.All[0]] = new(new Color("ffd98a"), new Color("3a4f78"), new Color("7a6a58")), // Aurelia
        [StarSystemCatalog.All[1]] = new(new Color("ff9d5c"), new Color("5a2f2a"), new Color("8a6a2c")), // Halkyon
        [StarSystemCatalog.All[2]] = new(new Color("d9c2ff"), new Color("3a2a6a"), new Color("2a5a7a")), // Noktis
        [StarSystemCatalog.All[3]] = new(new Color("b58cff"), new Color("46246e"), new Color("7a2a5a")), // Umbra
        [StarSystemCatalog.All[4]] = new(new Color("e8fff4"), new Color("1f5a56"), new Color("3a4a6a")), // Ferrum
        [StarSystemCatalog.All[5]] = new(new Color("8fd4ff"), new Color("1f4478"), new Color("1f6a62")), // Kobalt
        [StarSystemCatalog.Crossing] = new(new Color("fff3d6"), new Color("3c4256"), new Color("5a4a34")),
        [StarSystemCatalog.Pirates] = new(new Color("ff5a45"), new Color("6a1f22"), new Color("6a3a1f")),
    };

    public static StarLook Of(StarSystemDefinition system) => Looks[system];
}
