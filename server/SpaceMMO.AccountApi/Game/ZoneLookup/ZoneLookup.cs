using Microsoft.EntityFrameworkCore;
using SpaceMMO.Data;
using SpaceMMO.Shared.World;

namespace SpaceMMO.AccountApi;

/// <summary>Finds the zone server for a pilot in the map directory (<see cref="MapServer"/> rows).</summary>
public static class ZoneLookup
{
    /// <summary>
    /// Address of the live zone server hosting the pilot's map (its faction's home map if the saved one no longer
    /// exists), or null if none runs it right now.
    /// </summary>
    public static async Task<(string Host, int Port)?> ForPilot(SpaceMmoDbContext db, Pilot pilot)
    {
        var mapId = MapCatalog.Resolve(pilot.MapId, pilot.Faction);
        var servers = await LiveServers(db);
        return servers.TryGetValue(mapId, out var zone) ? zone : null;
    }

    /// <summary>Every map that a live zone server hosts, with its address.</summary>
    public static async Task<Dictionary<int, (string Host, int Port)>> LiveServers(SpaceMmoDbContext db)
    {
        var oldest = DateTimeOffset.UtcNow - MapServer.LiveWindow;
        return await db.MapServers.AsNoTracking()
            .Where(s => s.HeartbeatAt > oldest)
            .ToDictionaryAsync(s => s.MapId, s => (s.Host, s.Port));
    }
}
