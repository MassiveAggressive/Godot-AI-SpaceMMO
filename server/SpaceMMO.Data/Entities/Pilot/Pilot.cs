using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Data;

/// <summary>
/// The account's character. While the pilot is online its zone server is the only writer of the progress fields
/// (XP, credits, position), saved every half minute and on logout.
/// </summary>
public sealed class Pilot
{
    public long Id { get; set; }
    public long AccountId { get; set; }
    public Account? Account { get; set; }

    public required string Name { get; set; }

    /// <summary>Lower-case form, unique.</summary>
    public required string NameNormalized { get; set; }

    public Faction Faction { get; set; }
    public long Xp { get; set; }
    public long Credits { get; set; }

    /// <summary>Map the pilot was on (only map 1 exists until Phase 6).</summary>
    public int MapId { get; set; } = 1;

    /// <summary>Last saved position; null for a new pilot (spawns at the map's spawn point).</summary>
    public float? PositionX { get; set; }
    public float? PositionY { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
