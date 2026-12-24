namespace SpaceMMO.ZoneServer;

/// <summary>How much was already counted from one source, and when (server ms) its hour is over.</summary>
public readonly record struct XpLimit(double Used, long EndsMs);
