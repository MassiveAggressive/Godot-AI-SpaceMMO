using System.Numerics;
using SpaceMMO.Shared.World;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// Simple NPC behaviour, thought through twice a second:
/// <list type="bullet">
/// <item>No target: an aggressive NPC picks the nearest player within its aggro radius (not in the station's
/// safe zone, not at a jump gate); otherwise it roams its spawn area, pausing between trips.</item>
/// <item>Attacked: it fights back against the attacker (if it has no target yet), and remembers who provoked it
/// (a pet's attack provokes it against its pilot too).</item>
/// <item>Target: it keeps at about 70% of its laser range and fires. It gives up when the target is far away, it
/// strays too far from home, or the target is at a jump gate and never fired at it, and flies back. A target it
/// left because of the distance is not picked again for <see cref="ForgetMs"/> unless it attacks. Only a target that
/// fired at it may draw it to a jump gate: chasing anyone else it stays <see cref="GateKeepOut"/> away from the gates
/// (and leaves that ring if it is in it).</item>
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

    /// <summary>A target given up for distance is not picked again on its own for this long.</summary>
    private const int ForgetMs = 10_000;

    /// <summary>How close to a gate an NPC goes chasing a target that did not fire at it.</summary>
    public const float GateKeepOut = WorldConfig.GateRange + 30f;

    private long _nextThinkMs;
    private long _roamPauseUntilMs;
    /// <summary>The ships that fired at this NPC (and the pilots of pets that did) since it last gave up a target.</summary>
    private readonly HashSet<int> _provokedBy = [];
    private int _ignoredId;
    private long _ignoredUntilMs;

    public NpcSpawner Home { get; } = home;

    public void OnDamaged(Map map, ShipEntity npc, ShipEntity attacker, long nowMs)
    {
        _provokedBy.Add(attacker.Id);
        if (attacker.IsPet) _provokedBy.Add(attacker.OwnerId);
        if (attacker.Id == _ignoredId || attacker.OwnerId == _ignoredId) _ignoredUntilMs = 0;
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
            _provokedBy.Clear();
            if (npc.Stats.Aggressive && FindNearestPlayer(map, position, npc.Stats.AggroRadius, nowMs) is { } prey)
                Engage(map, npc, prey, nowMs);
            else
                Roam(map, npc, nowMs);
            return;
        }

        var targetPosition = target.PositionAt(nowMs);
        var distance = Vector2.Distance(position, targetPosition);
        var awayFromHome = Vector2.Distance(position, Home.Config.Center) - Home.Config.Radius;
        var tooFar = distance > GiveUpDistance || awayFromHome > LeashDistance;
        var sheltered = target.IsPlayerSide
                        && (map.IsInSafeZone(target, nowMs) || (map.IsAtGate(target, nowMs) && !Provoked(target)));
        if (tooFar || sheltered)
        {
            if (tooFar)
            {
                // Without this it would come straight back for a target sitting at the edge of its reach.
                _ignoredId = target.IsPet ? target.OwnerId : target.Id;
                _ignoredUntilMs = nowMs + ForgetMs;
            }
            _provokedBy.Clear();
            map.SelectTarget(npc, 0, nowMs);
            map.MoveTo(npc, Home.RandomPoint(map.Random), nowMs);
            return;
        }

        var range = npc.Stats.LaserRange;
        var provoked = Provoked(target);
        var trespassing = !provoked && NearGate(map, position) is not null;
        if (distance > range * ApproachRangeShare || trespassing)
        {
            var away = distance > 0.01f ? (position - targetPosition) / distance : Vector2.UnitX;
            var to = targetPosition + away * range * PreferredRangeShare;
            map.MoveTo(npc, provoked ? to : OutsideGates(map, to), nowMs);
        }
        if (!npc.Attacking) map.SetAttacking(npc, true, nowMs);
    }

    /// <summary>The gate whose keep-out ring <paramref name="point"/> is in, if any.</summary>
    private static Vector2? NearGate(Map map, Vector2 point)
    {
        foreach (var gate in map.Definition.Gates)
            if (Vector2.Distance(point, gate.Position) < GateKeepOut) return gate.Position;
        return null;
    }

    /// <summary><paramref name="point"/>, or the nearest place on the edge of the gate's keep-out ring.</summary>
    private static Vector2 OutsideGates(Map map, Vector2 point)
    {
        if (NearGate(map, point) is not { } gate) return point;
        var away = point - gate;
        var direction = away.LengthSquared() > 0.01f ? Vector2.Normalize(away) : Vector2.UnitX;
        return WorldConfig.ClampToMap(gate + direction * (GateKeepOut + 1f));
    }

    /// <summary>Whether <paramref name="target"/> (or, for a pet, its pilot) fired at this NPC.</summary>
    private bool Provoked(ShipEntity target) =>
        _provokedBy.Contains(target.Id) || (target.IsPet && _provokedBy.Contains(target.OwnerId));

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

    private ShipEntity? FindNearestPlayer(Map map, Vector2 position, float radius, long nowMs)
    {
        ShipEntity? nearest = null;
        var best = radius;
        foreach (var ship in map.Ships)
        {
            if (!ship.IsPlayer || ship.IsDead || map.IsInSafeZone(ship, nowMs) || map.IsAtGate(ship, nowMs)) continue;
            if (ship.Id == _ignoredId && nowMs < _ignoredUntilMs) continue;
            var distance = Vector2.Distance(position, ship.PositionAt(nowMs));
            if (distance > best) continue;
            best = distance;
            nearest = ship;
        }
        return nearest;
    }
}
