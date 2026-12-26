using System.Numerics;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// Simple NPC behaviour, thought through twice a second:
/// <list type="bullet">
/// <item>No target: an aggressive NPC picks the nearest player within its aggro radius (not in a
/// safe zone, not within <see cref="ShelterEdge"/> of a tower or portal); otherwise it roams its spawn area, pausing
/// between trips.</item>
/// <item>Attacked: it fights back against the attacker (if it has no target yet), and remembers who provoked it.
/// NPCs never fight pets: a pet's attack turns it on the pet's pilot. Only a pilot's own fire provokes it: a pet's
/// attack does not let it follow the pilot to a tower or portal.</item>
/// <item>Target: first it flies straight at the target until it is well within laser range; then it moves to a
/// random place of its own on a ring around the target (at about 70% of its laser range, not across the target,
/// drifting slowly round), so a pack spreads around its prey instead of piling up, and keeps that place as the
/// target moves. If the target gets away it closes in straight again. It does not fire the moment it is in range: it opens fire only after a moment's reaction
/// (<see cref="AggroReactionMs"/> when it picked the target, <see cref="DefendReactionMs"/> when it was attacked).
/// As in DarkOrbit it follows its target anywhere on the map for as long as it sees it (<see cref="SightDistance"/>),
/// however far from home and whether or not either of them can fire; only once it is out of sight does it fly back.
/// It also leaves a target in a safe zone (whoever fired first), and one that never fired at it and is within
/// <see cref="ShelterEdge"/> of a tower or portal, or that keeps just outside that for <see cref="ShelterWaitMs"/> without
/// either firing (that one is not picked again for <see cref="ForgetMs"/> unless it
/// attacks). Only a pilot that fired at it (or the pet of one) may draw it to a tower or portal: chasing anyone else it stays
/// <see cref="ShelterKeepOut"/> away from them (and leaves that ring if it is in it), so it cannot reach a pilot
/// close to a tower or portal with its lasers either.</item>
/// </list>
/// </summary>
public sealed class NpcBrain(NpcSpawner home)
{
    private const int ThinkIntervalMs = 500;
    /// <summary>
    /// While attacking it looks where its target went only this often (ms): a target that flies off is followed a
    /// moment later, not at once.
    /// </summary>
    public const int ChaseCheckMs = 1000;
    private const float PreferredRangeShare = 0.7f;
    /// <summary>The NPC only re-positions when farther than this share of its range.</summary>
    private const float ApproachRangeShare = 0.9f;
    /// <summary>
    /// How far it sees the target it is after: about as far as the farthest corner of a player's screen fully zoomed
    /// out, so it does not turn back while on screen. It follows a target within it anywhere on the map and leaves one
    /// beyond it. Must stay well above every aggro radius, or it would pick the target it just left again.
    /// </summary>
    public const float SightDistance = 150f;
    /// <summary>It re-positions once this share of its range away from its place on the ring.</summary>
    private const float PlaceToleranceShare = 0.25f;
    /// <summary>Once in range it takes a place on the ring up to this far round (radians) from where it came in.</summary>
    private const float SettleAngle = 1.75f;
    /// <summary>It counts as in range within this share of its range, and closes in straight again beyond the next.</summary>
    private const float InRangeShare = 0.8f;
    private const float LostRangeShare = 1.3f;
    /// <summary>Its place on the ring drifts by up to this much (radians) every few seconds.</summary>
    private const float DriftAngle = 0.7f;
    private const int MinDriftMs = 4000;
    private const int MaxDriftMs = 8000;
    /// <summary>How long after picking a target it opens fire, at random within the range...</summary>
    public static readonly (int Min, int Max) AggroReactionMs = (1200, 2500);
    /// <summary>...and after being attacked (it answers sooner).</summary>
    public static readonly (int Min, int Max) DefendReactionMs = (500, 1100);
    private const int MinRoamPauseMs = 1500;
    private const int MaxRoamPauseMs = 5000;

    /// <summary>
    /// It cannot follow a target that never fired at it into the surroundings of a tower or portal (<see cref="ShelterKeepOut"/>): it
    /// waits outside only this long (ms) after either last fired at the other (misses and the pet's count).
    /// </summary>
    public const int ShelterWaitMs = 10_000;

    /// <summary>A target it stopped waiting for is not picked again on its own for this long.</summary>
    private const int ForgetMs = 10_000;

    /// <summary>How close to a tower or portal an NPC goes chasing a target that did not fire at it...</summary>
    public const float ShelterKeepOut = WorldConfig.ShelterRadius + 60f;
    /// <summary>
    /// ...and a pilot (or pet) this close to a tower or portal is left alone by NPCs it did not fire at: from outside
    /// <see cref="ShelterKeepOut"/> no NPC's lasers reach it.
    /// </summary>
    public const float ShelterEdge = WorldConfig.ShelterRadius + 30f;

    private long _nextThinkMs;
    private long _roamPauseUntilMs;
    /// <summary>The ships that fired at this NPC since it last gave up a target; pets do not count.</summary>
    private readonly HashSet<int> _provokedBy = [];
    /// <summary>When it picked its target, or that one (or its pet) last fired at it.</summary>
    private long _lastFightMs;
    private int _ignoredId;
    private long _ignoredUntilMs;
    /// <summary>Its side of the ring around the target (radians), and when it drifts next.</summary>
    private float _ringAngle;
    private long _nextDriftMs;
    /// <summary>When it may open fire at its target.</summary>
    private long _fireAtMs;
    /// <summary>Whether it has closed in on its target and holds a place on the ring (otherwise it flies straight at it).</summary>
    private bool _settled;
    /// <summary>When it next looks where its target went (<see cref="ChaseCheckMs"/>).</summary>
    private long _nextChaseMs;

    public NpcSpawner Home { get; } = home;

    /// <summary><paramref name="attacker"/> fired at this NPC, hit or not.</summary>
    public void OnFiredAt(ShipEntity npc, ShipEntity attacker, long nowMs)
    {
        if ((attacker.IsPet ? attacker.OwnerId : attacker.Id) == npc.TargetId) _lastFightMs = nowMs;
    }

    public void OnDamaged(Map map, ShipEntity npc, ShipEntity attacker, long nowMs)
    {
        OnFiredAt(npc, attacker, nowMs); // a rocket lands later than it was fired
        if (!attacker.IsPet) _provokedBy.Add(attacker.Id);
        if (attacker.Id == _ignoredId || attacker.OwnerId == _ignoredId) _ignoredUntilMs = 0;
        // NPCs never fight pets: a pet's attack turns it on the pet's pilot.
        var foe = attacker.IsPet ? map.Find(attacker.OwnerId) : attacker;
        if (npc.TargetId != 0 || foe is null || foe.IsDead) return;
        Engage(map, npc, foe, nowMs, DefendReactionMs);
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
                Engage(map, npc, prey, nowMs, AggroReactionMs);
            else
                Roam(map, npc, nowMs);
            return;
        }

        var targetPosition = target.PositionAt(nowMs);
        var distance = Vector2.Distance(position, targetPosition);
        var lost = distance > SightDistance;
        var sheltered = target.IsPlayerSide
                        && (map.IsInSafeZone(target, nowMs) || (NearShelter(map, targetPosition, ShelterEdge) is not null && !Provoked(target)));
        var waitedOut = !Provoked(target) && NearShelter(map, targetPosition, ShelterKeepOut) is not null
                        && nowMs - Math.Max(_lastFightMs, npc.LastAttackMs) >= ShelterWaitMs;
        if (lost || waitedOut || sheltered)
        {
            if (waitedOut)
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
        var trespassing = !provoked && NearShelter(map, position, ShelterKeepOut) is not null;
        var side = position - targetPosition;
        var sideAngle = side.LengthSquared() > 0.01f ? MathF.Atan2(side.Y, side.X) : _ringAngle;
        if (_settled && distance > range * LostRangeShare) _settled = false; // it got away: close in again
        if (!_settled)
        {
            if (distance <= range * InRangeShare)
            {
                // Close enough to fire: now a random place on the ring, not across the target.
                _settled = true;
                _ringAngle = FreeAngle(map, npc, target, targetPosition, sideAngle, SettleAngle, nowMs);
                _nextChaseMs = nowMs; // take the place at once
                _nextDriftMs = nowMs + map.Random.Next(MinDriftMs, MaxDriftMs);
            }
            else _ringAngle = sideAngle; // straight at it, from the side it is on
        }
        else if (nowMs >= _nextDriftMs)
        {
            _ringAngle = FreeAngle(map, npc, target, targetPosition, _ringAngle, DriftAngle, nowMs);
            _nextDriftMs = nowMs + map.Random.Next(MinDriftMs, MaxDriftMs);
        }
        var place = targetPosition + new Vector2(MathF.Cos(_ringAngle), MathF.Sin(_ringAngle)) * range * PreferredRangeShare;
        var to = provoked ? map.Definition.Clamp(place) : OutsideShelters(map, map.Definition.Clamp(place));
        var offPlace = Vector2.Distance(position, to) > Math.Max(3f, range * PlaceToleranceShare);
        var headingThere = npc.Move.IsMovingAt(nowMs) && Vector2.Distance(npc.Move.To, to) <= Math.Max(3f, range * PlaceToleranceShare);
        if ((offPlace || distance > range * ApproachRangeShare || trespassing) && !headingThere && nowMs >= _nextChaseMs)
        {
            map.MoveTo(npc, to, nowMs);
            _nextChaseMs = nowMs + ChaseCheckMs;
        }
        if (!npc.Attacking && nowMs >= _fireAtMs) map.SetAttacking(npc, true, nowMs);
    }

    /// <summary>
    /// A random angle within <paramref name="spread"/> of <paramref name="around"/> on the ring round the target: the
    /// best of a few tries, as far as can be from the others attacking the same target, so a pack does not bunch up.
    /// </summary>
    private static float FreeAngle(Map map, ShipEntity npc, ShipEntity target, Vector2 targetPosition, float around,
        float spread, long nowMs)
    {
        var others = new List<float>();
        foreach (var other in map.Ships)
        {
            if (other == npc || other.TargetId != target.Id || other.Kind != EntityKind.Npc || other.IsDead) continue;
            var offset = other.PositionAt(nowMs) - targetPosition;
            if (offset.LengthSquared() > 0.01f) others.Add(MathF.Atan2(offset.Y, offset.X));
        }
        var best = around;
        var bestGap = -1f;
        for (var i = 0; i < (others.Count == 0 ? 1 : 6); i++)
        {
            var angle = around + ((float)map.Random.NextDouble() * 2f - 1f) * spread;
            var gap = MathF.PI;
            foreach (var taken in others)
                gap = MathF.Min(gap, MathF.Abs(MathF.IEEERemainder(angle - taken, MathF.Tau)));
            if (gap <= bestGap) continue;
            best = angle;
            bestGap = gap;
        }
        return best;
    }

    /// <summary>The tower or portal within <paramref name="distance"/> of <paramref name="point"/>, if any.</summary>
    private static Vector2? NearShelter(Map map, Vector2 point, float distance)
    {
        foreach (var shelter in map.Definition.Shelters)
            if (Vector2.Distance(point, shelter) < distance) return shelter;
        return null;
    }

    /// <summary><paramref name="point"/>, or the nearest place on the edge of its keep-out ring.</summary>
    private static Vector2 OutsideShelters(Map map, Vector2 point)
    {
        if (NearShelter(map, point, ShelterKeepOut) is not { } shelter) return point;
        var away = point - shelter;
        var direction = away.LengthSquared() > 0.01f ? Vector2.Normalize(away) : Vector2.UnitX;
        return map.Definition.Clamp(shelter + direction * (ShelterKeepOut + 1f));
    }

    /// <summary>Whether <paramref name="target"/> (or, for a pet, its pilot) fired at this NPC; a pet's own fire does not count.</summary>
    private bool Provoked(ShipEntity target) => _provokedBy.Contains(target.IsPet ? target.OwnerId : target.Id);

    /// <summary>
    /// Locks onto <paramref name="target"/> and closes in on it from the side it is on; it opens fire after
    /// <paramref name="reactionMs"/> (at random within it).
    /// </summary>
    private void Engage(Map map, ShipEntity npc, ShipEntity target, long nowMs, (int Min, int Max) reactionMs)
    {
        map.SelectTarget(npc, target.Id, nowMs);
        _lastFightMs = nowMs;
        _settled = false;
        var side = npc.PositionAt(nowMs) - target.PositionAt(nowMs);
        _ringAngle = side.LengthSquared() > 0.01f ? MathF.Atan2(side.Y, side.X) : (float)(map.Random.NextDouble() * Math.Tau);
        _nextDriftMs = nowMs + map.Random.Next(MinDriftMs, MaxDriftMs);
        _fireAtMs = nowMs + map.Random.Next(reactionMs.Min, reactionMs.Max + 1);
        _nextThinkMs = nowMs; // move into place right away
        _nextChaseMs = nowMs;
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
            if (!ship.IsPlayer || ship.IsDead || map.IsInSafeZone(ship, nowMs)) continue;
            var at = ship.PositionAt(nowMs);
            if (NearShelter(map, at, ShelterEdge) is not null) continue;
            if (ship.Id == _ignoredId && nowMs < _ignoredUntilMs) continue;
            var distance = Vector2.Distance(position, ship.PositionAt(nowMs));
            if (distance > best) continue;
            best = distance;
            nearest = ship;
        }
        return nearest;
    }
}
