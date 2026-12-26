using SpaceMMO.Shared.World;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// The warp or passage through a portal a player's ship gets ready for (<see cref="Map.BeginWarp"/>). A warp takes
/// <see cref="WarpRules.ShelteredPrepareMs"/> in a safe zone and <see cref="WarpRules.OpenPrepareMs"/> from the start out in
/// the open, a portal always <see cref="WarpRules.PortalPrepareMs"/>. Not carried to another map: it has ended by then.
/// </summary>
internal sealed class WarpPlan(WarpTarget target, bool sheltered, long nowMs)
{
    private long _shelteredSinceMs = nowMs;
    private bool _sheltered = sheltered;

    public WarpTarget Target => target;
    public long StartMs { get; } = nowMs;

    /// <summary>When the ship goes, unless something changes.</summary>
    public long EndsMs
    {
        get
        {
            if (target.ThroughPortal) return StartMs + WarpRules.PortalPrepareMs;
            var open = StartMs + WarpRules.OpenPrepareMs;
            return _sheltered ? Math.Min(open, _shelteredSinceMs + WarpRules.ShelteredPrepareMs) : open;
        }
    }

    /// <summary>The ship went into a safe zone or left it; returns whether that is new.</summary>
    public bool SetSheltered(bool sheltered, long nowMs)
    {
        if (sheltered == _sheltered) return false;
        _sheltered = sheltered;
        _shelteredSinceMs = nowMs;
        return true;
    }
}
