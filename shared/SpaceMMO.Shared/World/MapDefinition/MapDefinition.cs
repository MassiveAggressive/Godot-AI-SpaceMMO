using System.Numerics;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.World;

/// <summary>
/// One map of the world, as both the client and the servers see it. Sizes and places are in game
/// units (meters).
/// </summary>
/// <param name="Id">Stored with the pilot and sent in <c>WelcomePacket</c>: never renumber one. It reads like the
/// code: map "2-5" is 205, "2-10" 210, its moon "2-10-3" 2103.</param>
/// <param name="Name">The map's code ("1-1" .. "3-10", "4-1" .. "4-6", "5-1" .. "5-6"; moons "1-1-1"), shown to players.</param>
/// <param name="HomeOf">The faction whose home map (first base, where its new pilots start) this is.</param>
/// <param name="HasStation">A base station (shop, hangar, safe zone, respawn point) at <see cref="StationPosition"/>.</param>
/// <param name="PvpAllowed">Players of different factions may fire at each other (outside safe zones).</param>
public sealed record MapDefinition(
    int Id,
    string Name,
    Faction? HomeOf,
    bool HasStation,
    bool PvpAllowed)
{
    /// <summary>The two warp towers, the left one first (<see cref="TowerSide"/>).</summary>
    public IReadOnlyList<TowerDefinition> Towers { get; init; } = [];

    /// <summary>The way to the neighbouring star systems, on a system's outermost planet; null elsewhere.</summary>
    public PortalDefinition? Portal { get; init; }

    /// <summary>The faction whose territory this is (null for the shared maps, 4-x and 5-x).</summary>
    public Faction? Owner { get; init; }

    /// <summary>
    /// How far out the map is, 1..10 (the second number of a faction map's code; 4-1 .. 4-6 count as 5 .. 10, the pirate maps as 10): sets how
    /// strong its NPCs are and where its pilots come back after death.
    /// From 5 on, kills also pay <c>Economy.Currency.Eter</c>.
    /// </summary>
    public int Tier { get; init; } = 1;

    /// <summary>
    /// The station is an outpost (5-4): a safe zone with the shop and material sales that turn pirate materials into energy, but no
    /// hangar: nothing is fitted or taken off there, and nobody comes back there after death.
    /// </summary>
    public bool Outpost { get; init; }

    /// <summary>A pirate map (5-1 .. 5-6 and their moons).</summary>
    public bool Pirate { get; init; }

    /// <summary>The map this one is a moon of (null for the planets).</summary>
    public int? Planet { get; init; }

    /// <summary>What a moon is for; <see cref="World.MoonJob.None"/> for the planets.</summary>
    public MoonJob MoonJob { get; init; }

    public bool IsMoon => Planet is not null;

    public float Width { get; init; } = WorldConfig.DefaultMapWidth;
    public float Height { get; init; } = WorldConfig.DefaultMapHeight;

    public Vector2 Center => new(Width / 2f, Height / 2f);

    /// <summary>Where the station is, if the map has one: in the middle.</summary>
    public Vector2 StationPosition => Center;

    /// <summary>The point at these shares (0..1) of the map's width and height.</summary>
    public Vector2 At(Vector2 share) => new(share.X * Width, share.Y * Height);

    /// <summary>The nearest point within the map's edges.</summary>
    public Vector2 Clamp(Vector2 point) => new(Math.Clamp(point.X, 0f, Width), Math.Clamp(point.Y, 0f, Height));

    /// <summary>Whether the point is within the map's edges (outside them is the radiation zone).</summary>
    public bool Contains(Vector2 point) => point.X >= 0f && point.X <= Width && point.Y >= 0f && point.Y <= Height;

    /// <summary>A uniformly random point within <see cref="WorldConfig.SpawnRadius"/> of the middle (the station).</summary>
    public Vector2 RandomSpawnPoint(Random random)
    {
        var angle = random.NextSingle() * MathF.Tau;
        var distance = MathF.Sqrt(random.NextSingle()) * WorldConfig.SpawnRadius;
        return Clamp(Center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance);
    }

    public bool IsAtStation(Vector2 point) =>
        HasStation && Vector2.Distance(point, StationPosition) <= WorldConfig.StationRadius;

    /// <summary>At a station whose hangar takes changes (fitting, taking off, changing ships): not an outpost.</summary>
    public bool IsAtHangar(Vector2 point) => !Outpost && IsAtStation(point);

    /// <summary>At an outpost's station.</summary>
    public bool IsAtOutpost(Vector2 point) => Outpost && IsAtStation(point);

    public TowerDefinition Tower(TowerSide side) => Towers[(int)side];

    /// <summary>The tower <paramref name="point"/> is at (within <see cref="WorldConfig.ShelterRadius"/>), if any.</summary>
    public TowerDefinition? TowerAt(Vector2 point)
    {
        foreach (var tower in Towers)
            if (Vector2.Distance(point, tower.Position) <= WorldConfig.ShelterRadius) return tower;
        return null;
    }

    /// <summary>Close enough to the portal (if the map has one) to pass through it.</summary>
    public bool IsAtPortal(Vector2 point) =>
        Portal is { } portal && Vector2.Distance(point, portal.Position) <= WorldConfig.ShelterRadius;

    /// <summary>
    /// In a safe zone: at the station, a tower or the portal. Nobody fires there or at a player there, and getting ready
    /// to warp takes less (<see cref="WarpRules.ShelteredPrepareMs"/>).
    /// </summary>
    public bool IsSheltered(Vector2 point) => IsAtStation(point) || IsAtPortal(point) || TowerAt(point) is not null;

    /// <summary>Where the towers and the portal are: NPCs keep away from them.</summary>
    public IEnumerable<Vector2> Shelters
    {
        get
        {
            foreach (var tower in Towers) yield return tower.Position;
            if (Portal is { } portal) yield return portal.Position;
        }
    }
}
