namespace SpaceMMO.ZoneServer;

/// <summary>
/// When a pilot's launchers, mine layer and teleporter are ready again (server times of this process), carried by
/// the <see cref="Session"/> from the ship on one map to the ship on the next, so a map change does not reload them.
/// The rockets loaded in the multi rocket launcher go with the hangar instead (<see cref="ShipEntity.RocketsLoaded"/>).
/// </summary>
internal readonly record struct LauncherTimers(long NextRocketMs, long NextLoadMs, long NextMineMs, long NextTeleportMs)
{
    public static LauncherTimers Of(ShipEntity ship) =>
        new(ship.NextRocketMs, ship.NextLoadMs, ship.NextMineMs, ship.NextTeleportMs);

    public void ApplyTo(ShipEntity ship)
    {
        ship.NextRocketMs = NextRocketMs;
        ship.NextLoadMs = NextLoadMs;
        ship.NextMineMs = NextMineMs;
        ship.NextTeleportMs = NextTeleportMs;
    }
}
