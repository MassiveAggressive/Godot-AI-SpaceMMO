using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Data;

/// <summary>A clan: a lasting team of pilots of one faction. Its name and tag are unique.</summary>
public sealed class Clan
{
    public long Id { get; set; }
    public required string Name { get; set; }

    /// <summary>Lower-case form, unique.</summary>
    public required string NameNormalized { get; set; }

    /// <summary>2-4 upper-case letters or digits, unique; shown before member names (<c>[TAG] Name</c>).</summary>
    public required string Tag { get; set; }
    public Faction Faction { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
