namespace SpaceMMO.ZoneServer;

/// <summary>
/// Hands out entity ids. The maps of one zone server share one source, so an id names a single ship in the whole
/// process (the server finds a player's session by its ship's id).
/// </summary>
public sealed class EntityIdSource
{
    private int _next = 1;

    public int Next() => _next++;
}
