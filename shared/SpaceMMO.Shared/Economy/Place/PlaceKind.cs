namespace SpaceMMO.Shared.Economy;

/// <summary>The kinds of <see cref="Place"/>. Values are saved and part of the protocol.</summary>
public enum PlaceKind : byte
{
    None = 0,
    /// <summary>The pilot's own inventory at a station (no limit).</summary>
    Station = 1,
    /// <summary>A ship's hold.</summary>
    Ship = 2,
    /// <summary>A pet's hold: raw materials only.</summary>
    Pet = 3,
}
