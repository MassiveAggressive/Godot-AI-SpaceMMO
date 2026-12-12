namespace SpaceMMO.ZoneServer;

/// <summary>How a zone server is started (from the command line, see <c>Program.cs</c>).</summary>
/// <param name="MapIds">The maps this process hosts (<c>MapCatalog</c> ids).</param>
/// <param name="PublicHost">The address clients reach this server at, written to the map directory.</param>
/// <param name="Name">Shown in its log lines, to tell several servers apart.</param>
/// <param name="DevMode">Development server: accepts the hangar's test credits.</param>
public sealed record ZoneServerOptions(
    int Port,
    int MaxPlayers,
    IReadOnlyList<int> MapIds,
    string PublicHost,
    string Name,
    bool DevMode);
