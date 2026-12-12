using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Data;

/// <summary>
/// The account's character. While the pilot is online its zone server is the only writer of the progress fields
/// (XP, credits, map, position, hangar), saved every half minute, on logout and right after every purchase or map
/// change.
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

    /// <summary>
    /// Map the pilot is on (<c>MapCatalog</c>), set to the faction's home map on creation and saved by the zone
    /// server on every map change. The account API sends the pilot to the zone server hosting it.
    /// </summary>
    public int MapId { get; set; } = 1;

    /// <summary>Last saved position; null for a new pilot (spawns at the map's spawn point).</summary>
    public float? PositionX { get; set; }
    public float? PositionY { get; set; }

    /// <summary>
    /// Ships, items and ammunition as JSON (<c>jsonb</c>), written by the zone server from its <c>HangarState</c>;
    /// null until the pilot first joins (it then gets the starter kit). Credits are in <see cref="Credits"/>.
    /// </summary>
    public string? Hangar { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
