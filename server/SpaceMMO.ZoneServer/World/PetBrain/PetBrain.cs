using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.World;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// A pet's behaviour: a helper that keeps with its pilot's ship and does what its module (<see cref="OwnedPet.ActiveModule"/>)
/// says. Every move sets off from the speed it has, speeds up and slows down to stop on its spot
/// (<see cref="Acceleration"/>, <see cref="MoveState.Accel"/>: client and server work out the same smooth path), and
/// a sharp turn costs it some speed (<see cref="TurnKeep"/>). It thinks four times a second, at once when its pilot
/// sets off or stops.
/// <list type="bullet">
/// <item>Following (when nothing else is to be done): when the pilot sets off the pet waits
/// <see cref="ReactionMs"/>, then flies after it, at its own speed until it reached it, then at the pilot's; it
/// corrects its course at most every <see cref="FollowEveryMs"/> (not at every small change of the pilot's).
/// It always flies straight toward the ship (where it is now, not where it goes or turns to), keeping
/// <see cref="FollowBehind"/> from it. When the pilot stops it goes to a rest spot by the
/// pilot, chosen at random each time: within <see cref="RestMaxDistance"/> of the pilot but not on its ship
/// (<see cref="RestMinDistance"/>), any side; there it stays until the pilot moves again.</item>
/// <item>Defense: fires at what the pilot attacks (with lasers, or rockets in the last
/// <see cref="RocketAttackWindowMs"/>); if the pilot attacks nothing, at whoever attacked the pilot in the last
/// <see cref="DefendWindowMs"/>; never at a target more than <see cref="LeashDistance"/> from the pilot. It takes a
/// random spot round the target within its laser range and moves on to another every few seconds
/// (<see cref="FightEveryMs"/>).</item>
/// <item>Collect: flies onto the pilot's loot boxes and the crystals within <see cref="CollectRadius"/> of the
/// pilot (of the groups the player chose), stays on each as long as taking it lasts and puts it into its own hold;
/// with a full hold, or nothing to take, it follows.</item>
/// <item>Kamikaze: speeds up hard (<see cref="RamAcceleration"/>) into the target the pilot attacks, aiming through it
/// so it never slows down, and blows up on it (<see cref="Map.Explode"/>); once set off it keeps going even if the
/// pilot stops attacking, until the target is gone.</item>
/// </list>
/// </summary>
public sealed class PetBrain
{
    private const int ThinkIntervalMs = 250;
    public const int DefendWindowMs = 8000;
    public const float LeashDistance = 120f;
    public const float CollectRadius = 150f;
    /// <summary>A pilot that fired rockets at a target this long ago (ms) still attacks it, for the pet.</summary>
    public const int RocketAttackWindowMs = 6000;

    /// <summary>Where a pet starts in its pilot's frame (X forward, Y to the left): 10 m away, 30° off straight behind.</summary>
    public static readonly Vector2 Slot = new Vector2(MathF.Cos(MathF.PI * 5f / 6f), MathF.Sin(MathF.PI * 5f / 6f)) * 10f;
    /// <summary>Its rest spot by the pilot is this far from the pilot's centre (m, at random in between; not on its ship).</summary>
    public const float RestMinDistance = 9f;
    public const float RestMaxDistance = 18f;
    /// <summary>Following a flying pilot, the pet keeps this far (m) from it.</summary>
    public const float FollowBehind = 10f;
    /// <summary>The pilot set off: the pet follows this much later (ms), as a correction.</summary>
    public const int ReactionMs = 1000;
    /// <summary>Following a flying pilot, it corrects its course at most this often (ms)...</summary>
    public const int FollowEveryMs = 250;
    /// <summary>...and only when the ship is more than this (radians, 3°) off its course (or its pace changes).</summary>
    private const float FollowDeadband = 3f * MathF.PI / 180f;
    /// <summary>Following a flying pilot its course runs this much of the pilot's flight on from where the pilot is now (s; see <see cref="Follow"/>).</summary>
    private const float LookAheadSeconds = 3f;
    /// <summary>The pet speeds up and slows down this fast (m/s²)...</summary>
    public const float Acceleration = 25f;
    /// <summary>...the kamikaze this fast.</summary>
    public const float RamAcceleration = 50f;
    /// <summary>A turn up to this (radians, 30°) costs no speed; sharper ones cost more, down to <see cref="SharpestKeep"/>.</summary>
    private const float FreeTurn = MathF.PI / 6f;
    private const float SharpestKeep = 0.3f;
    /// <summary>Fighting, it moves to another spot round the target every this long (ms, at random in between)...</summary>
    public static readonly (int Min, int Max) FightEveryMs = (2500, 4500);
    /// <summary>...this share of its laser range from the target...</summary>
    private static readonly (float Min, float Max) FightRange = (0.45f, 0.8f);
    /// <summary>...at this share of its speed (all of it while out of range).</summary>
    private const float FightPace = 0.6f;
    /// <summary>Farther than this (m) beyond <see cref="FollowBehind"/> from the ship, the pet flies at its own speed to catch up...</summary>
    public const float CatchUpFrom = 5f;
    /// <summary>...until it is within <see cref="FollowBehind"/>; standing, it counts as at its rest spot within this (m).</summary>
    public const float CaughtUpWithin = 1.5f;
    /// <summary>Got more than <see cref="CatchUpFrom"/> nearer than <see cref="FollowBehind"/>, it flies at this share of the pilot's speed.</summary>
    private const float DropBackShare = 0.8f;
    /// <summary>A course is set again only when where it heads moved this far (m)...</summary>
    private const float RepathDistance = 1.5f;
    /// <summary>...or its speed is this far (m/s) off.</summary>
    private const float RepaceSpeed = 0.3f;
    private const float KamikazeHitDistance = 5f;
    /// <summary>The kamikaze aims this far beyond its target, so it never slows down on the way.</summary>
    private const float RamOvershoot = 40f;

    private readonly Random _random;
    private long _nextThinkMs;
    /// <summary>Its rest spot by the pilot (from the pilot, not turned with it).</summary>
    private Vector2 _rest = Slot;
    /// <summary>Its rest spot by the pilot now (from the pilot's centre).</summary>
    public Vector2 Rest => _rest;
    /// <summary>When the pilot set off (0: it stands) and when the following pet corrects its course at the latest.</summary>
    private long _ownerSetOffMs;
    private long _nextFollowMs;
    /// <summary>The target it fights, its spot round it (from the target) and when it moves to another.</summary>
    private int _fightTargetId;
    private Vector2 _fightPlace;
    private long _nextFightPlaceMs;
    /// <summary>Where the pilot last flew.</summary>
    private Vector2 _heading = new(0, 1);
    /// <summary>Whether it is catching up with its pilot (at its own speed).</summary>
    private bool _catchingUp;
    /// <summary>The pilot's course when it last thought.</summary>
    private MoveState _ownerMove;
    /// <summary>The kamikaze's target once it set off: it does not turn back.</summary>
    private int _ramTargetId;
    /// <summary>Where the ramming pet was relative to its target on the last tick (its hit is checked every tick).</summary>
    private Vector2? _ramLastRelative;
    /// <summary>What it is taking (loot box or crystal id) and since when.</summary>
    private (int LootId, int OreId) _gathering;
    private long _gatherSinceMs;

    public PetBrain(int seed) => _random = new Random(seed);

    /// <summary>Where a pet starts relative to its pilot: its place (<see cref="Slot"/>), by where the pilot flies.</summary>
    public static Vector2 FollowOffset(ShipEntity owner, long nowMs) =>
        Turn(Slot, owner.Move.Direction == Vector2.Zero ? new Vector2(0, 1) : owner.Move.Direction);

    public void Update(Map map, ShipEntity pet, long nowMs)
    {
        if (_ramTargetId != 0 && RamHit(map, pet, nowMs)) return;
        if (map.Find(pet.OwnerId) is not { IsDead: false, Hangar.Pet: { } owned } owner)
            return; // the map takes the pet away with its pilot
        // It thinks at once when the pilot sets off, stops or turns (so it goes with it, not a moment later), and every
        // tick while catching up (it must take the pilot's speed the moment it reaches its place).
        if (nowMs < _nextThinkMs && !_catchingUp && !Turned(_ownerMove, owner.Move, nowMs)
            && !(_ownerSetOffMs != 0 && nowMs - _ownerSetOffMs >= ReactionMs && _nextFollowMs == 0)) return;
        _nextThinkMs = nowMs + ThinkIntervalMs;
        _ownerMove = owner.Move;
        if (Math.Abs(pet.Stats.Speed - owner.Stats.Speed * PetCatalog.SpeedFactor) > 0.01f) map.RefreshPet(owner);
        if (owner.Move.IsMovingAt(nowMs) && owner.Move.Direction != Vector2.Zero) _heading = owner.Move.Direction;

        if (owned.ActiveModule != PetModule.Kamikaze) _ramTargetId = 0;
        if (owned.ActiveModule != PetModule.Collect) _gathering = default;
        switch (owned.ActiveModule)
        {
            case PetModule.Kamikaze when RamTarget(map, owner, nowMs) is { } target:
                Ram(map, pet, target, nowMs);
                return;
            case PetModule.Defense when DefenseTarget(map, owner, nowMs) is { } target
                                        && Vector2.Distance(owner.PositionAt(nowMs), target.PositionAt(nowMs)) <= LeashDistance:
                Fight(map, pet, target, nowMs);
                return;
            case PetModule.Collect when owner.Hangar is { PetCargoRoom: > 0 }
                                        && NearestPickup(map, pet, owner, owned.CollectGroups, nowMs) is var (at, lootId, oreId, gatherMs):
                Collect(map, pet, owner, at, lootId, oreId, gatherMs, nowMs);
                return;
        }
        _gathering = default;
        _ramLastRelative = null;
        StopFiring(map, pet, nowMs);
        Follow(map, pet, owner, nowMs);
    }

    /// <summary>Whether the pilot set off, stopped or turned more than <see cref="FreeTurn"/> since then.</summary>
    private static bool Turned(MoveState before, MoveState now, long nowMs)
    {
        if (before == now) return false;
        if (before.IsMovingAt(nowMs) != now.IsMovingAt(nowMs)) return true;
        return before.Direction != Vector2.Zero && now.Direction != Vector2.Zero
               && Vector2.Dot(before.Direction, now.Direction) < MathF.Cos(FreeTurn);
    }

    /// <summary>A rest spot by the pilot at random: any side, not on its ship.</summary>
    private Vector2 RandomRest()
    {
        var distance = RestMinDistance + (float)_random.NextDouble() * (RestMaxDistance - RestMinDistance);
        var angle = (float)_random.NextDouble() * MathF.Tau;
        return new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance;
    }

    /// <summary>
    /// Keeps with the pilot: a moment after it sets off, after it (at its own speed until it reached it, then at the
    /// pilot's), correcting the course now and then; to its rest spot by the pilot when the pilot stands.
    /// </summary>
    private void Follow(Map map, ShipEntity pet, ShipEntity owner, long nowMs)
    {
        var position = pet.PositionAt(nowMs);
        var pilot = owner.PositionAt(nowMs);
        if (!owner.Move.IsMovingAt(nowMs))
        {
            // The pilot stands: to a rest spot by it (a new one each time it stops), and there it stays until the pilot
            // moves.
            if (_ownerSetOffMs != 0) _rest = RandomRest();
            _ownerSetOffMs = 0;
            _nextFollowMs = 0;
            _catchingUp = false;
            var spot = pilot + _rest;
            var away = Vector2.Distance(position, spot);
            if (pet.Move.IsMovingAt(nowMs) || away > CaughtUpWithin)
                Head(map, pet, spot, nowMs, away > CatchUpFrom ? pet.MoveSpeed : Math.Min(owner.MoveSpeed, pet.MoveSpeed));
            return;
        }
        if (_ownerSetOffMs == 0) _ownerSetOffMs = nowMs; // it just set off: a moment before the pet goes after it
        if (nowMs - _ownerSetOffMs < ReactionMs) return;

        // How far it is from the ship, beyond the FollowBehind it keeps (negative: nearer than that).
        var wasCatchingUp = _catchingUp;
        var toShip = pilot - position;
        var beyond = toShip.Length() - FollowBehind;
        if (beyond > CatchUpFrom) _catchingUp = true;
        else if (beyond <= 0f) _catchingUp = false;
        // Always straight toward the ship itself, where it is now: not where it is going, nor the way it turned to.
        // The course runs on past the ship, LookAheadSeconds of its flight, so the pet does not brake on the way (when
        // the ship stops it thinks again at once and goes to its rest spot).
        var toward = toShip.LengthSquared() > 1e-6f ? Vector2.Normalize(toShip) : _heading;
        var pace = Math.Min(_catchingUp ? pet.MoveSpeed : beyond < -CatchUpFrom ? owner.Move.Speed * DropBackShare
            : owner.Move.Speed, pet.MoveSpeed);
        // It corrects only when the ship is more than FollowDeadband off its course, its pace changes or its course
        // nears its end, and at most
        // every FollowEveryMs: following straight it keeps one course, in a turn it bends toward the ship now and
        // then instead of at every small change of the pilot's course (ten a second while the button is held).
        var onCourse = pet.Move.IsMovingAt(nowMs) && pet.Move.Direction != Vector2.Zero
                       && Vector2.Dot(pet.Move.Direction, toward) >= MathF.Cos(FollowDeadband)
                       && Math.Abs(pet.Move.Speed - pace) <= RepaceSpeed
                       // and its course still runs on well beyond where it would start braking
                       && Vector2.Distance(position, pet.Move.To) > BrakingDistance(pet.Move.SpeedAt(nowMs)) + pet.MoveSpeed * FollowEveryMs / 1000f + 5f;
        if (_nextFollowMs != 0 && (onCourse || nowMs < _nextFollowMs) && _catchingUp == wasCatchingUp) return;
        _nextFollowMs = nowMs + FollowEveryMs;
        var end = pilot + toward * (owner.Move.Speed * LookAheadSeconds - FollowBehind);
        Head(map, pet, end, nowMs, pace);
    }

    /// <summary>
    /// Sets a course to <paramref name="to"/> at <paramref name="speed"/> unless it already flies about so: on from the
    /// speed it has (less in a sharp turn), speeding up and slowing down to stop there.
    /// </summary>
    private static void Head(Map map, ShipEntity pet, Vector2 to, long nowMs, float speed, float accel = Acceleration)
    {
        var position = pet.PositionAt(nowMs);
        var moving = pet.Move.IsMovingAt(nowMs);
        if (moving && Vector2.Distance(pet.Move.To, to) <= RepathDistance && Math.Abs(pet.Move.Speed - speed) <= RepaceSpeed)
            return;
        if (!moving && Vector2.Distance(position, to) <= RepathDistance) return;
        var now = moving ? pet.Move.SpeedAt(nowMs) * TurnKeep(pet.Move.Direction, to - position) : 0f;
        map.MoveTo(pet, to, nowMs, speed, accel, now);
    }

    /// <summary>How far (m) the pet needs to stop from <paramref name="speed"/>.</summary>
    private static float BrakingDistance(float speed) => speed * speed / (2f * Acceleration);

    /// <summary>
    /// The share of its speed the pet keeps turning from <paramref name="from"/> to <paramref name="to"/>: all of it up
    /// to <see cref="FreeTurn"/>, <see cref="SharpestKeep"/> turning right round.
    /// </summary>
    public static float TurnKeep(Vector2 from, Vector2 to)
    {
        if (from == Vector2.Zero || to.LengthSquared() < 1e-6f) return 1f;
        var angle = MathF.Acos(Math.Clamp(Vector2.Dot(Vector2.Normalize(from), Vector2.Normalize(to)), -1f, 1f));
        if (angle <= FreeTurn) return 1f;
        return 1f - (angle - FreeTurn) / (MathF.PI - FreeTurn) * (1f - SharpestKeep);
    }

    private static void StopFiring(Map map, ShipEntity pet, long nowMs)
    {
        if (pet.TargetId != 0) map.SelectTarget(pet, 0, nowMs);
    }

    /// <summary><paramref name="local"/> (X forward, Y left) turned to face <paramref name="forward"/>.</summary>
    private static Vector2 Turn(Vector2 local, Vector2 forward) =>
        forward * local.X + new Vector2(-forward.Y, forward.X) * local.Y;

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
    /// Fires at the target from a random spot round it within its laser range, moving on to another every few seconds
    /// (out of range at full speed, between spots slower).
    /// </summary>
    private void Fight(Map map, ShipEntity pet, ShipEntity target, long nowMs)
    {
        if (pet.TargetId != target.Id) map.SelectTarget(pet, target.Id, nowMs);
        if (!pet.Attacking) map.SetAttacking(pet, true, nowMs);
        var range = pet.Stats.LaserRange;
        if (_fightTargetId != target.Id || nowMs >= _nextFightPlaceMs)
        {
            _fightTargetId = target.Id;
            _nextFightPlaceMs = nowMs + _random.Next(FightEveryMs.Min, FightEveryMs.Max + 1);
            var angle = (float)_random.NextDouble() * MathF.Tau;
            var share = FightRange.Min + (float)_random.NextDouble() * (FightRange.Max - FightRange.Min);
            _fightPlace = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * range * share;
        }
        var aim = target.PositionAt(nowMs);
        var far = Vector2.Distance(pet.PositionAt(nowMs), aim) > range * 0.9f;
        Head(map, pet, aim + _fightPlace, nowMs, far ? pet.MoveSpeed : pet.MoveSpeed * FightPace);
    }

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
    /// Speeds up hard into the target, aiming where the target will be when it gets there and beyond it, so it
    /// never slows down; <see cref="RamHit"/> blows it up on the way.
    /// </summary>
    private static void Ram(Map map, ShipEntity pet, ShipEntity target, long nowMs)
    {
        StopFiring(map, pet, nowMs);
        var position = pet.PositionAt(nowMs);
        var now = target.PositionAt(nowMs);
        var aim = target.PositionAt(nowMs + (long)(Vector2.Distance(position, now) / Math.Max(1f, pet.MoveSpeed) * 1000f));
        var toward = aim - position;
        var through = toward.LengthSquared() > 0.01f ? aim + Vector2.Normalize(toward) * RamOvershoot : aim;
        Head(map, pet, through, nowMs, pet.MoveSpeed, RamAcceleration);
    }

    private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        var length = ab.LengthSquared();
        if (length < 1e-6f) return Vector2.Distance(point, a);
        var t = Math.Clamp(Vector2.Dot(point - a, ab) / length, 0f, 1f);
        return Vector2.Distance(point, a + ab * t);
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

    /// <summary>Flies onto the pickup (slowing down onto it), stays on it for <paramref name="gatherMs"/>, then takes it.</summary>
    private void Collect(Map map, ShipEntity pet, ShipEntity owner, Vector2 at, int lootId, int oreId, int gatherMs,
        long nowMs)
    {
        StopFiring(map, pet, nowMs);
        var position = pet.PositionAt(nowMs);
        if (Vector2.Distance(position, at) > Map.LootPickupRange)
        {
            _gathering = default;
            Head(map, pet, at, nowMs, pet.MoveSpeed);
            return;
        }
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
    }
}
