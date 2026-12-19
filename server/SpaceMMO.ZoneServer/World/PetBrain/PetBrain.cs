using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.World;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// A pet's behaviour, thought through four times a second, by its pilot's chosen module
/// (<see cref="OwnedPet.ActiveModule"/>):
/// <list type="bullet">
/// <item>Defense: fires at the pilot's target while the pilot attacks it (with lasers, or rockets in the last
/// <see cref="RocketAttackWindowMs"/>); otherwise at whoever attacked the pilot in the last
/// <see cref="DefendWindowMs"/>. It takes a random place within its laser range round the target and moves to another
/// every few seconds (<see cref="ReplaceEveryMs"/>), but never strays more than <see cref="LeashDistance"/> from the
/// pilot.</item>
/// <item>Collect: flies onto the pilot's loot boxes and the crystals within <see cref="CollectRadius"/> of the pilot
/// (if their group is chosen), speeding up from one and slowing down onto the next (<see cref="ArrivePace"/>), stays
/// on each as long as taking it lasts (<see cref="MaterialCatalog.LootGatherMs"/>, <see cref="MaterialCatalog.GatherMs"/>)
/// and puts it into its own hold (<see cref="PetCatalog.Cargo"/>), while it has room; a full hold sends it back to
/// following its pilot.</item>
/// <item>Kamikaze: once the pilot attacks a target, flies into it at full speed from the start, aiming through it so it
/// never slows down, and blows up on it (<see cref="Map.Explode"/>); it keeps going even if the pilot stops attacking,
/// until the target is gone or may no longer be attacked.</item>
/// </list>
/// With nothing to do it follows (<see cref="Wander"/>): while the pilot is within <see cref="StayDistance"/> it stays
/// where it is (a short hop does not move it). Once the pilot flies off, it closes in at full speed onto a place of its
/// own behind the pilot (chosen when the pilot sets off) and keeps it, flying towards where the pilot is going: at the
/// pilot's own speed once it has caught up, faster only while it lags behind (<see cref="CatchUpFrom"/>), slower
/// whenever it got ahead of the pilot, so it never leads. Once the
/// pilot stops it slows down into a spot near it and rests. Whatever it does but ramming, it sets off slowly and
/// gathers speed (<see cref="Acceleration"/>).
/// </summary>
public sealed class PetBrain
{
    private const int ThinkIntervalMs = 250;
    private const float RepathDistance = 2.5f;
    public const int DefendWindowMs = 8000;
    public const float LeashDistance = 120f;
    public const float CollectRadius = 150f;
    private const float KamikazeHitDistance = 5f;
    /// <summary>The collecting pet speeds up this fast (m/s²) between pickups...</summary>
    public const float CollectAcceleration = 60f;
    /// <summary>...and slows down onto the next one as if braking this hard (m/s²).</summary>
    public const float CollectBraking = 40f;
    /// <summary>The kamikaze aims this far beyond its target, so it never slows down on the way.</summary>
    private const float RamOvershoot = 40f;

    /// <summary>The idle pet does not move while its pilot stands this close (m).</summary>
    public const float StayDistance = 25f;
    /// <summary>A pilot that fired rockets at a target this long ago (ms) still attacks it, for the pet.</summary>
    public const int RocketAttackWindowMs = 6000;
    /// <summary>The fighting pet moves to another place round its target every this long (ms, at random in between).</summary>
    public static readonly (int Min, int Max) ReplaceEveryMs = (2500, 4500);
    /// <summary>Its places are this share of its laser range from the target, at random in between.</summary>
    private static readonly (float Min, float Max) PlaceRange = (0.45f, 0.8f);
    /// <summary>...and it moves between them at this share of its own speed.</summary>
    private const float PlacePace = 0.6f;
    /// <summary>A pet setting off starts at this speed (m/s)...</summary>
    public const float StartSpeed = 3f;
    /// <summary>...and gathers this much speed (m/s) every second while it keeps moving.</summary>
    public const float Acceleration = 30f;
    /// <summary>It slows down onto a spot as if braking this hard (m/s²): fast when far, slow when close.</summary>
    public const float Braking = 10f;
    /// <summary>The spot it rests at round the standing pilot is this far from it (m, at random in between).</summary>
    public const float WanderMinDistance = 6f;
    public const float WanderMaxDistance = 14f;
    /// <summary>Its place behind the flying pilot is this far from it (m, at random in between).</summary>
    public const float TrailMinDistance = 20f;
    public const float TrailMaxDistance = 30f;
    /// <summary>
    /// The pet farther than this (m) from its flying pilot heads straight at it, at full speed, before it takes a
    /// place round it...
    /// </summary>
    public const float ApproachUntil = 36f;
    /// <summary>...and starts approaching again once it falls this far (m) away from its pilot.</summary>
    public const float LostAt = 70f;
    /// <summary>
    /// Following its pilot, the pet slows down in a real turn, the more the sharper: turning right round it keeps
    /// only this share of its speed (a quarter turn about 70 %)...
    /// </summary>
    public const float SharpestTurnSpeedShare = 0.3f;
    /// <summary>
    /// ...but a turn smaller than this (radians, 30°) costs nothing: steering the pilot with the button held changes
    /// its course a little every tenth of a second, and slowing for each of those kept the pet crawling.
    /// </summary>
    public const float FreeTurn = MathF.PI / 6f;
    /// <summary>...and then gathers speed again this fast (m/s²), slower than it sets off, so the slowing shows.</summary>
    public const float TurnRecovery = 14f;
    /// <summary>
    /// Once its pilot stops, the following pet brakes this gently (m/s², the same all the way, so it neither drops
    /// its speed at once nor crawls at the end)...
    /// </summary>
    public const float ArriveBraking = 22f;
    /// <summary>
    /// ...to where that braking stops it, kept within this distance (m) of the pilot (it may glide past it); closer
    /// than that it brakes harder.
    /// </summary>
    public const float ArriveReach = 24f;
    /// <summary>The following pet speeds up beyond the pilot's speed only once it is this far (m) behind its place...</summary>
    public const float CatchUpFrom = 6f;
    /// <summary>...and is back at the pilot's speed once within this (m).</summary>
    public const float CaughtUpWithin = 2f;
    /// <summary>A following pet that got ahead of its place flies at this share of the pilot's speed until it is back.</summary>
    private const float DropBackShare = 0.85f;
    /// <summary>A following pet that got ahead of its pilot flies at this share of the pilot's speed until it is behind.</summary>
    private const float AheadShare = 0.6f;
    /// <summary>The pace is changed on the way when it is this share off what it should be.</summary>
    private const float PaceTolerance = 0.2f;
    /// <summary>...or this far off (m/s) while it follows its pilot.</summary>
    private const float ExactPace = 0.3f;

    private readonly Random _random;
    private long _nextThinkMs;
    /// <summary>The spot the idle pet heads for while its pilot stands; null while it rests (or was busy).</summary>
    private Vector2? _spot;
    /// <summary>Its place behind the flying pilot (behind, to the side: in the pilot's frame); null while it stands.</summary>
    private Vector2? _trail;
    /// <summary>Whether it is closing in on its flying pilot, before it takes a place round it.</summary>
    private bool _approaching;
    /// <summary>Whether it is lagging behind its place and catching up.</summary>
    private bool _catchingUp;
    /// <summary>The target it fights, its place round it (from the target) and when it moves to another.</summary>
    private int _fightTargetId;
    private Vector2 _place;
    private long _nextPlaceMs;
    /// <summary>The kamikaze's target once it set off: it does not turn back.</summary>
    private int _ramTargetId;
    /// <summary>Where the ramming pet was relative to its target on the last tick (its hit is checked every tick).</summary>
    private Vector2? _ramLastRelative;
    /// <summary>What it is taking (loot box or crystal id) and since when.</summary>
    private (int LootId, int OreId) _gathering;
    private long _gatherSinceMs;
    /// <summary>The fastest it may fly now: grows while it moves, back to <see cref="StartSpeed"/> when it stops.</summary>
    private float _speedLimit = StartSpeed;
    /// <summary>Whether it is gathering speed again after slowing down in a turn (<see cref="TurnRecovery"/>).</summary>
    private bool _recoveringFromTurn;
    /// <summary>How hard it brakes onto its spot once its pilot stopped (at least <see cref="ArriveBraking"/>).</summary>
    private float _arriveBraking = ArriveBraking;
    private long _lastThinkMs;

    public PetBrain(int seed) => _random = new Random(seed);

    /// <summary>Where a pet starts relative to its pilot: behind it (by where it flies) and to its left.</summary>
    public static Vector2 FollowOffset(ShipEntity owner, long nowMs)
    {
        var direction = owner.Move.Direction == Vector2.Zero ? new Vector2(0, 1) : owner.Move.Direction;
        var side = new Vector2(-direction.Y, direction.X);
        return -direction * 7f + side * 5f;
    }

    public void Update(Map map, ShipEntity pet, long nowMs)
    {
        if (_ramTargetId != 0 && RamHit(map, pet, nowMs)) return;
        if (nowMs < _nextThinkMs) return;
        _nextThinkMs = nowMs + ThinkIntervalMs;
        if (map.Find(pet.OwnerId) is not { IsDead: false, Hangar.Pet: { } owned } owner)
            return; // the map takes the pet away with its pilot
        if (Math.Abs(pet.Stats.Speed - owner.Stats.Speed * PetCatalog.SpeedFactor) > 0.01f) map.RefreshPet(owner);
        Gather(pet, nowMs, owned.ActiveModule == PetModule.Collect ? CollectAcceleration : Acceleration);

        var wasSpot = _spot;
        _spot = null; // busy: afterwards it rests unless the pilot is far
        if (owned.ActiveModule != PetModule.Kamikaze) _ramTargetId = 0;
        if (owned.ActiveModule != PetModule.Collect) _gathering = default;
        switch (owned.ActiveModule)
        {
            case PetModule.Kamikaze when RamTarget(map, owner, nowMs) is { } target:
                Ram(map, pet, target, nowMs);
                return;
            case PetModule.Defense when DefenseTarget(map, owner, nowMs) is { } target:
                Fight(map, pet, owner, target, nowMs);
                return;
            case PetModule.Collect when owner.Hangar is { PetCargoRoom: > 0 }
                                        && NearestPickup(map, pet, owner, owned.CollectGroups, nowMs) is var (at, lootId, oreId, gatherMs):
                Collect(map, pet, owner, at, lootId, oreId, gatherMs, nowMs);
                return;
        }
        _gathering = default;
        _ramLastRelative = null;
        if (pet.TargetId != 0) map.SelectTarget(pet, 0, nowMs);
        _fightTargetId = 0;
        _spot = wasSpot;
        Wander(map, pet, owner, nowMs);
    }

    /// <summary>
    /// The idle pet. While the pilot flies, the pet first heads straight at it at full speed (like an NPC closing in);
    /// once within <see cref="ApproachUntil"/> it takes a random place round the pilot (in the pilot's frame) and heads
    /// where the pilot is going, at the pilot's speed, faster only while it lags (<see cref="CatchUpFrom"/>). While the
    /// pilot stands it rests within <see cref="StayDistance"/>, or slows down into a spot near it.
    /// </summary>
    private void Wander(Map map, ShipEntity pet, ShipEntity owner, long nowMs)
    {
        var center = owner.PositionAt(nowMs);
        var position = pet.PositionAt(nowMs);
        // Following once it set off, or once the pilot heads (or got) out of reach; a short hop it sits out.
        if (owner.Move.IsMovingAt(nowMs) && owner.Move.Direction != Vector2.Zero
            && (_trail is not null || _approaching || Vector2.Distance(position, center) > StayDistance
                || Vector2.Distance(position, owner.Move.To) > StayDistance))
        {
            _spot = null;
            var forward = owner.Move.Direction;
            var away = Vector2.Distance(position, center);
            // Aimed past the pilot's destination by its braking distance: it must not get to the end of its own line
            // as the pilot does (it would stop dead), but still be under way and brake once the pilot stops.
            var glide = forward * (owner.Move.Speed * owner.Move.Speed / (2f * ArriveBraking));
            if (_trail is null ? away > ApproachUntil : away > LostAt)
            {
                // Close in first, as fast as it can: onto the line behind the pilot, where it will keep its place.
                _trail ??= RandomTrail();
                _catchingUp = true;
                _approaching = true;
                Follow(map, pet, WorldConfig.ClampToMap(owner.Move.To + Turn(_trail.Value, forward) + glide), nowMs,
                    pet.MoveSpeed, exact: true);
                if (Vector2.Distance(position, center + Turn(_trail.Value, forward)) > ApproachUntil) return;
                _approaching = false;
                return;
            }
            _approaching = false;
            _trail ??= RandomTrail();
            var place = center + Turn(_trail.Value, forward);
            // How far it is behind its place along the way (negative: ahead of it).
            var lag = Vector2.Dot(place - position, forward);
            if (lag > CatchUpFrom) _catchingUp = true;
            else if (lag <= CaughtUpWithin) _catchingUp = false;
            // Where the pilot is going, kept to its place: one straight line while the pilot holds its course.
            var aim = WorldConfig.ClampToMap(owner.Move.To + Turn(_trail.Value, forward) + glide);
            // Never ahead of the pilot: there it falls back hard; ahead of its place only, gently.
            var ahead = Vector2.Dot(position - center, forward) > 0f;
            var pace = ahead ? owner.Move.Speed * AheadShare
                : _catchingUp ? pet.MoveSpeed
                : lag < -CatchUpFrom ? owner.Move.Speed * DropBackShare
                : Math.Min(owner.Move.Speed, pet.MoveSpeed);
            Follow(map, pet, aim, nowMs, pace, exact: true, slowInTurns: true);
            return;
        }
        // The pilot stopped: a pet that was following comes up next to it, slowing down on the way.
        var wasFollowing = _trail is not null;
        _trail = null;
        _catchingUp = false;
        _approaching = false;
        if (wasFollowing && _spot is null) _spot = ArriveSpot(pet, position, center, nowMs);
        if (_spot is null)
        {
            if (Vector2.Distance(position, center) <= StayDistance)
            {
                if (pet.Move.IsMovingAt(nowMs) && pet.TargetId == 0 && Vector2.Distance(pet.Move.To, center) > StayDistance)
                    map.MoveTo(pet, position, nowMs); // back from a fight next to the pilot: stop there
                return;
            }
            _spot = WorldConfig.ClampToMap(center + RandomOffset());
        }
        if (Vector2.Distance(position, _spot.Value) <= RepathDistance)
        {
            _spot = null; // there, and the pilot stays: rest
            return;
        }
        // Braking all the way: the pace is set again every think, a little slower each time.
        Follow(map, pet, _spot.Value, nowMs, Math.Min(pet.Move.IsMovingAt(nowMs) ? pet.Move.Speed : pet.MoveSpeed,
            ArrivePace(pet, _spot.Value, nowMs, _arriveBraking)), exact: true);
    }

    /// <summary>
    /// Where the pet that followed its pilot comes to rest once the pilot stopped: straight on, where braking by
    /// <see cref="ArriveBraking"/> stops it, but between <see cref="WanderMinDistance"/> and <see cref="ArriveReach"/>
    /// from the pilot. Sets how hard it brakes to stop there (harder only when that spot is closer).
    /// </summary>
    private Vector2 ArriveSpot(ShipEntity pet, Vector2 position, Vector2 center, long nowMs)
    {
        var moving = pet.Move.IsMovingAt(nowMs);
        var speed = moving ? pet.Move.Speed : 0f;
        var heading = moving ? pet.Move.Direction : Vector2.Zero;
        var natural = position + heading * (speed * speed / (2f * ArriveBraking));
        var fromPilot = natural - center;
        var length = fromPilot.Length();
        var spot = length < 0.5f
            ? center + RandomOffset()
            : center + fromPilot / length * Math.Clamp(length, WanderMinDistance, ArriveReach);
        spot = WorldConfig.ClampToMap(spot);
        var distance = Math.Max(1f, Vector2.Distance(position, spot));
        _arriveBraking = Math.Max(ArriveBraking, speed * speed / (2f * distance));
        return spot;
    }

    /// <summary>
    /// The speed it may fly at grows by <see cref="Acceleration"/> while it moves (up to its own), and drops back to
    /// <see cref="StartSpeed"/> whenever it stands.
    /// </summary>
    private void Gather(ShipEntity pet, long nowMs, float acceleration)
    {
        var seconds = Math.Clamp((nowMs - _lastThinkMs) / 1000f, 0f, 1f);
        _lastThinkMs = nowMs;
        if (_recoveringFromTurn) acceleration = Math.Min(acceleration, TurnRecovery);
        _speedLimit = pet.Move.IsMovingAt(nowMs)
            ? Math.Min(pet.MoveSpeed, Math.Max(_speedLimit, pet.Move.Speed) + acceleration * seconds)
            : StartSpeed;
        if (_speedLimit >= pet.MoveSpeed - 0.01f || !pet.Move.IsMovingAt(nowMs)) _recoveringFromTurn = false;
    }

    /// <summary>
    /// How fast it heads for a spot it stops on: as fast as it can while far, slower and slower as it gets close, as
    /// if braking by <see cref="Braking"/>.
    /// </summary>
    public static float ArrivePace(ShipEntity pet, Vector2 spot, long nowMs, float braking = Braking)
    {
        var distance = Vector2.Distance(pet.PositionAt(nowMs), spot);
        return Math.Clamp(MathF.Sqrt(2f * braking * distance), StartSpeed, pet.MoveSpeed);
    }

    /// <summary>A random place behind the pilot (at most <see cref="BehindSpread"/> off straight behind), in its frame (X forward, Y to the left).</summary>
    private Vector2 RandomTrail()
    {
        var distance = TrailMinDistance + (float)_random.NextDouble() * (TrailMaxDistance - TrailMinDistance);
        var angle = MathF.PI + ((float)_random.NextDouble() * 2f - 1f) * BehindSpread;
        return new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance;
    }

    /// <summary>The following pet's place is at most this far (radians) off straight behind its pilot.</summary>
    private const float BehindSpread = 0.6f;

    /// <summary><paramref name="local"/> (X forward, Y left) turned to face <paramref name="forward"/>.</summary>
    private static Vector2 Turn(Vector2 local, Vector2 forward) =>
        forward * local.X + new Vector2(-forward.Y, forward.X) * local.Y;

    private Vector2 RandomOffset()
    {
        var distance = WanderMinDistance + (float)_random.NextDouble() * (WanderMaxDistance - WanderMinDistance);
        var angle = (float)_random.NextDouble() * MathF.Tau;
        return new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance;
    }

    /// <summary>
    /// The ship the pilot is firing at (with lasers, or rockets in the last <see cref="RocketAttackWindowMs"/>), if
    /// the pet may go for it.
    /// </summary>
    private static ShipEntity? PilotTarget(Map map, ShipEntity owner, long nowMs)
    {
        var id = owner.Attacking ? owner.TargetId
            : nowMs - owner.LastRocketMs <= RocketAttackWindowMs ? owner.LastRocketTargetId
            : 0;
        return id != 0 && map.Find(id) is { IsDead: false } target && Allowed(map, owner, target, nowMs) ? target : null;
    }

    /// <summary>The kamikaze keeps to the target it set off for while it is there; otherwise the pilot's.</summary>
    private ShipEntity? RamTarget(Map map, ShipEntity owner, long nowMs)
    {
        if (_ramTargetId != 0 && map.Find(_ramTargetId) is { IsDead: false } kept && Allowed(map, owner, kept, nowMs))
            return kept;
        var target = PilotTarget(map, owner, nowMs);
        _ramTargetId = target?.Id ?? 0;
        return target;
    }

    /// <summary>The pilot's target first; otherwise whoever attacked the pilot a moment ago.</summary>
    private static ShipEntity? DefenseTarget(Map map, ShipEntity owner, long nowMs)
    {
        if (PilotTarget(map, owner, nowMs) is { } target) return target;
        if (nowMs - owner.LastAttackedMs > DefendWindowMs) return null;
        return map.Find(owner.LastAttackerId) is { IsDead: false } attacker && attacker.Id != owner.PetId
               && Allowed(map, owner, attacker, nowMs)
            ? attacker
            : null;
    }

    private static bool Allowed(Map map, ShipEntity owner, ShipEntity target, long nowMs) =>
        target.Id != owner.PetId && map.MayAttack(owner, target) && !map.IsInSafeZone(owner, nowMs)
        && !(target.IsPlayerSide && map.IsInSafeZone(target, nowMs));

    /// <summary>
    /// Checked every tick while ramming: it blows up once it passed within <see cref="KamikazeHitDistance"/> of its
    /// target since the last tick (both moving), so it cannot fly past it and turn back.
    /// </summary>
    private bool RamHit(Map map, ShipEntity pet, long nowMs)
    {
        if (map.Find(_ramTargetId) is not { IsDead: false } target
            || map.Find(pet.OwnerId) is not { Hangar.Pet.ActiveModule: PetModule.Kamikaze })
        {
            _ramLastRelative = null;
            return false;
        }
        var relative = pet.PositionAt(nowMs) - target.PositionAt(nowMs);
        var before = _ramLastRelative ?? relative;
        _ramLastRelative = relative;
        if (DistanceToSegment(Vector2.Zero, before, relative) > KamikazeHitDistance) return false;
        _ramTargetId = 0;
        _ramLastRelative = null;
        map.Explode(pet, target, nowMs);
        return true;
    }

    /// <summary>
    /// Flies into the target at full speed from the start, aiming where the target will be when it gets there and
    /// beyond it, so it never slows down; <see cref="RamHit"/> blows it up on the way.
    /// </summary>
    private void Ram(Map map, ShipEntity pet, ShipEntity target, long nowMs)
    {
        var position = pet.PositionAt(nowMs);
        var now = target.PositionAt(nowMs);
        var aim = target.PositionAt(nowMs + (long)(Vector2.Distance(position, now) / Math.Max(1f, pet.MoveSpeed) * 1000f));
        var toward = aim - position;
        var through = toward.LengthSquared() > 0.01f ? aim + Vector2.Normalize(toward) * RamOvershoot : aim;
        _speedLimit = pet.MoveSpeed;
        // Re-aimed every thought, at full speed: it does not ease in.
        if (!pet.Move.IsMovingAt(nowMs) || Vector2.Distance(pet.Move.To, through) > 1f || !OnPace(pet, pet.MoveSpeed))
            map.MoveTo(pet, WorldConfig.ClampToMap(through), nowMs, pet.MoveSpeed);
    }

    private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        var length = ab.LengthSquared();
        if (length < 1e-6f) return Vector2.Distance(point, a);
        var t = Math.Clamp(Vector2.Dot(point - a, ab) / length, 0f, 1f);
        return Vector2.Distance(point, a + ab * t);
    }

    private void Fight(Map map, ShipEntity pet, ShipEntity owner, ShipEntity target, long nowMs)
    {
        var position = pet.PositionAt(nowMs);
        var aim = target.PositionAt(nowMs);
        if (Vector2.Distance(owner.PositionAt(nowMs), aim) > LeashDistance)
        {
            if (pet.TargetId != 0) map.SelectTarget(pet, 0, nowMs);
            Follow(map, pet, owner.PositionAt(nowMs) + FollowOffset(owner, nowMs), nowMs);
            return;
        }
        if (pet.TargetId != target.Id) map.SelectTarget(pet, target.Id, nowMs);
        if (!pet.Attacking) map.SetAttacking(pet, true, nowMs);
        // A random place within laser range round the target (kept relative to it), another every few seconds.
        if (_fightTargetId != target.Id || nowMs >= _nextPlaceMs)
        {
            _fightTargetId = target.Id;
            _nextPlaceMs = nowMs + _random.Next(ReplaceEveryMs.Min, ReplaceEveryMs.Max + 1);
            var angle = (float)_random.NextDouble() * MathF.Tau;
            var share = PlaceRange.Min + (float)_random.NextDouble() * (PlaceRange.Max - PlaceRange.Min);
            _place = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * pet.Stats.LaserRange * share;
        }
        var far = Vector2.Distance(position, aim) > pet.Stats.LaserRange * 0.9f;
        Follow(map, pet, WorldConfig.ClampToMap(aim + _place), nowMs, far ? null : pet.MoveSpeed * PlacePace);
    }

    /// <summary>
    /// The nearest thing within <see cref="CollectRadius"/> of the pilot of the chosen groups: one of the pilot's loot
    /// boxes (its id) or a crystal (its id), and how long taking it lasts.
    /// </summary>
    private static (Vector2 At, int LootId, int OreId, int GatherMs)? NearestPickup(Map map, ShipEntity pet,
        ShipEntity owner, PetCollectGroup groups, long nowMs)
    {
        var center = owner.PositionAt(nowMs);
        var from = pet.PositionAt(nowMs);
        (Vector2, int, int, int)? best = null;
        var bestDistance = float.MaxValue;
        void Consider(Vector2 at, int lootId, int oreId, int gatherMs)
        {
            if (Vector2.Distance(center, at) > CollectRadius) return;
            var distance = Vector2.Distance(from, at);
            if (distance >= bestDistance) return;
            best = (at, lootId, oreId, gatherMs);
            bestDistance = distance;
        }
        if ((groups & PetCollectGroup.CreatureMaterials) != 0)
            foreach (var loot in map.LootOf(owner)) Consider(loot.Position, loot.Id, 0, MaterialCatalog.LootGatherMs);
        if ((groups & PetCollectGroup.Crystals) != 0)
            foreach (var ore in map.Ores) Consider(ore.Position, 0, ore.Id, MaterialCatalog.GatherMs(ore.Amount));
        return best;
    }

    /// <summary>
    /// Flies onto the pickup, speeding up and slowing down onto it (<see cref="ArrivePace"/>), stays on it for
    /// <paramref name="gatherMs"/> and then takes it for its pilot.
    /// </summary>
    private void Collect(Map map, ShipEntity pet, ShipEntity owner, Vector2 at, int lootId, int oreId, int gatherMs,
        long nowMs)
    {
        if (pet.TargetId != 0) map.SelectTarget(pet, 0, nowMs);
        var position = pet.PositionAt(nowMs);
        if (Vector2.Distance(position, at) <= Map.LootPickupRange)
        {
            if (pet.Move.IsMovingAt(nowMs)) map.MoveTo(pet, position, nowMs); // stop on it
            if (_gathering != (lootId, oreId))
            {
                _gathering = (lootId, oreId);
                _gatherSinceMs = nowMs;
            }
            if (nowMs - _gatherSinceMs < gatherMs) return;
            _gathering = default;
            if (lootId != 0) map.CollectForOwner(owner, lootId);
            else map.CollectOreForOwner(owner, pet, oreId);
            return;
        }
        _gathering = default;
        var pace = Math.Min(ArrivePace(pet, at, nowMs, CollectBraking), _speedLimit);
        if (pet.Move.To != at || !OnPace(pet, pace)) map.MoveTo(pet, at, nowMs, pace); // right onto it
    }

    /// <summary>
    /// Heads for <paramref name="spot"/> (at <paramref name="pace"/>, or full speed, but no faster than it has gathered
    /// so far) unless already going (close enough) there at about that pace.
    /// </summary>
    private void Follow(Map map, ShipEntity pet, Vector2 spot, long nowMs, float? pace = null, bool exact = false,
        bool slowInTurns = false)
    {
        var position = pet.PositionAt(nowMs);
        if (Vector2.Distance(position, spot) <= Map.LootPickupRange / 2) return;
        var moving = pet.Move.IsMovingAt(nowMs);
        var speed = Math.Min(pace ?? pet.MoveSpeed, _speedLimit);
        if (moving && Vector2.Distance(pet.Move.To, spot) <= RepathDistance && OnPace(pet, speed, exact)) return;
        if (!moving && Vector2.Distance(position, spot) <= RepathDistance) return;
        if (slowInTurns && moving && TurnSpeedShare(pet.Move.Direction, spot - position) is var share and < 1f)
        {
            // A sharp turn costs speed, which it then gathers again slowly.
            var slowed = Math.Max(StartSpeed, pet.Move.Speed * share);
            if (slowed < _speedLimit)
            {
                _speedLimit = slowed;
                _recoveringFromTurn = true;
            }
            speed = Math.Min(speed, _speedLimit);
        }
        map.MoveTo(pet, spot, nowMs, speed);
    }

    /// <summary>
    /// The share of its speed a pet keeps turning from <paramref name="from"/> to <paramref name="to"/>: all of it
    /// flying straight on or turning less than <see cref="FreeTurn"/>, <see cref="SharpestTurnSpeedShare"/> turning
    /// right round.
    /// </summary>
    public static float TurnSpeedShare(Vector2 from, Vector2 to)
    {
        if (from == Vector2.Zero || to.LengthSquared() < 1e-6f) return 1f;
        var cos = Math.Clamp(Vector2.Dot(Vector2.Normalize(from), Vector2.Normalize(to)), -1f, 1f);
        var angle = MathF.Acos(cos);
        if (angle <= FreeTurn) return 1f;
        var turn = (angle - FreeTurn) / (MathF.PI - FreeTurn); // 0 at the free turn, 1 right round
        return 1f - turn * (1f - SharpestTurnSpeedShare);
    }

    /// <summary>
    /// Whether it flies at about <paramref name="speed"/>: within <see cref="PaceTolerance"/>, or, <paramref name="exact"/>
    /// (following its pilot, whose speed it keeps), within <see cref="ExactPace"/>.
    /// </summary>
    private static bool OnPace(ShipEntity pet, float speed, bool exact = false) =>
        Math.Abs(pet.Move.Speed - speed) <= (exact ? ExactPace : speed * PaceTolerance);
}
