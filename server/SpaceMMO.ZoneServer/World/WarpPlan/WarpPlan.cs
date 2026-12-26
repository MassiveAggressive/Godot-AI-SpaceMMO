using SpaceMMO.Shared.World;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// The warp a player's ship gets ready for (<see cref="Map.BeginWarp"/>). In a safe zone it takes
/// <see cref="WarpRules.ShelteredPrepareMs"/>, out in the open <see cref="WarpRules.OpenPrepareMs"/> from the start and
/// longer with every hit by an enemy player. Not carried to another map: the warp has ended by then.
/// </summary>
internal sealed class WarpPlan(TowerDefinition target, bool sheltered, long nowMs)
{
    private long _openEndsMs = nowMs + WarpRules.OpenPrepareMs;
    private long _shelteredSinceMs = nowMs;
    private bool _sheltered = sheltered;

    public TowerDefinition Target { get; private set; } = target;
    public long StartMs { get; } = nowMs;

    /// <summary>When the ship sets off, unless something changes.</summary>
    public long EndsMs => _sheltered ? Math.Min(_openEndsMs, _shelteredSinceMs + WarpRules.ShelteredPrepareMs) : _openEndsMs;

    /// <summary>Goes to another tower instead; the wait stays as it is.</summary>
    public WarpPlan To(TowerDefinition other)
    {
        Target = other;
        return this;
    }

    /// <summary>The ship went into a safe zone or left it; returns whether that is new.</summary>
    public bool SetSheltered(bool sheltered, long nowMs)
    {
        if (sheltered == _sheltered) return false;
        _sheltered = sheltered;
        _shelteredSinceMs = nowMs;
        return true;
    }

    /// <summary>An enemy player hit the ship; returns whether that made it wait longer.</summary>
    public bool Hit()
    {
        var before = _openEndsMs;
        _openEndsMs = Math.Min(_openEndsMs + WarpRules.HitDelayMs, StartMs + WarpRules.MaxOpenPrepareMs);
        return _openEndsMs != before && !_sheltered;
    }
}
