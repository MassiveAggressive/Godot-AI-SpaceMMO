using System.Numerics;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// Simple NPC behaviour, thought through twice a second:
/// <list type="bullet">
/// <item>No target: an aggressive NPC picks the nearest player within its aggro radius (not in the station's
/// safe zone); otherwise it roams its spawn area, pausing between trips.</item>
/// <item>Attacked: it fights back against the attacker (if it has no target yet).</item>
/// <item>Target: it keeps at about 70% of its laser range and fires. It gives up when the target is far away or it
/// strays too far from home, and flies back.</item>
/// </list>
/// </summary>
public sealed class NpcBrain(NpcSpawner home)
{
    private const int ThinkIntervalMs = 500;
    private const float PreferredRangeShare = 0.7f;
    /// <summary>The NPC only re-positions when farther than this share of its range.</summary>
    private const float ApproachRangeShare = 0.9f;
    /// <summary>Gives up the chase beyond this distance from the target...</summary>
    private const float GiveUpDistance = 300f;
    /// <summary>...or this far outside its spawn area.</summary>
    private const float LeashDistance = 250f;
    private const int MinRoamPauseMs = 1500;
    private const int MaxRoamPauseMs = 5000;

    private long _nextThinkMs;
    private long _roamPauseUntilMs;

    public NpcSpawner Home { get; } = home;

    public void OnDamaged(Map map, ShipEntity npc, ShipEntity attacker, long nowMs)
    {
        if (npc.TargetId != 0 || attacker.IsDead) return;
        Engage(map, npc, attacker, nowMs);
    }

    public void Update(Map map, ShipEntity npc, long nowMs)
    {
        if (nowMs < _nextThinkMs) return;
        _nextThinkMs = nowMs + ThinkIntervalMs;

        var position = npc.PositionAt(nowMs);
        var target = map.Find(npc.TargetId);
        if (target is null || target.IsDead)
        {
            if (npc.TargetId != 0) map.SelectTarget(npc, 0, nowMs);
            if (npc.Stats.Aggressive && FindNearestPlayer(map, position, npc.Stats.AggroRadius, nowMs) is { } prey)
                Engage(map, npc, prey, nowMs);
            else
                Roam(map, npc, nowMs);
            return;
        }

        var targetPosition = target.PositionAt(nowMs);
        var distance = Vector2.Distance(position, targetPosition);
        var awayFromHome = Vector2.Distance(position, Home.Config.Center) - Home.Config.Radius;
        if (distance > GiveUpDistance || awayFromHome > LeashDistance || (target.IsPlayerSide && map.IsInSafeZone(target, nowMs)))
        {
            map.SelectTarget(npc, 0, nowMs);
            map.MoveTo(npc, Home.RandomPoint(map.Random), nowMs);
            return;
        }

        var range = npc.Stats.LaserRange;
        if (distance > range * ApproachRangeShare)
        {
            var away = distance > 0.01f ? (position - targetPosition) / distance : Vector2.UnitX;
            map.MoveTo(npc, targetPosition + away * range * PreferredRangeShare, nowMs);
        }
        if (!npc.Attacking) map.SetAttacking(npc, true, nowMs);
    }

    private void Engage(Map map, ShipEntity npc, ShipEntity target, long nowMs)
    {
        map.SelectTarget(npc, target.Id, nowMs);
        map.SetAttacking(npc, true, nowMs);
        _nextThinkMs = nowMs; // move into range right away
    }

    private void Roam(Map map, ShipEntity npc, long nowMs)
    {
        if (npc.Move.IsMovingAt(nowMs)) return;
        if (_roamPauseUntilMs == 0)
        {
            _roamPauseUntilMs = nowMs + map.Random.Next(MinRoamPauseMs, MaxRoamPauseMs);
            return;
        }
        if (nowMs < _roamPauseUntilMs) return;
        _roamPauseUntilMs = 0;
        map.MoveTo(npc, Home.RandomPoint(map.Random), nowMs);
    }

    private static ShipEntity? FindNearestPlayer(Map map, Vector2 position, float radius, long nowMs)
    {
        ShipEntity? nearest = null;
        var best = radius;
        foreach (var ship in map.Ships)
        {
            if (!ship.IsPlayer || ship.IsDead || map.IsInSafeZone(ship, nowMs)) continue;
            var distance = Vector2.Distance(position, ship.PositionAt(nowMs));
            if (distance > best) continue;
            best = distance;
            nearest = ship;
        }
        return nearest;
    }
}
