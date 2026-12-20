using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.World;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// A pet's behaviour: a helper that keeps with its pilot's ship and does what its module (<see cref="OwnedPet.ActiveModule"/>)
/// says. It moves the way ships do, in straight lines at a steady speed (no speeding up, braking or slowing in turns),
/// thought through four times a second.
/// <list type="bullet">
/// <item>Following (always, when nothing else is to be done): it has one place of its own next to the pilot
/// (<see cref="Slot"/>: behind it and a little to its left, turned with where the pilot flies). While the pilot flies
/// it flies alongside it, at the pilot's speed, to where its place will be when the pilot stops, so the two arrive
/// together; only when it is more than <see cref="CatchUpFrom"/> behind its place does it fly at its own (faster)
/// speed to catch up (and a little slower than the pilot when as far ahead). While the pilot stands it goes to its place and stays there.</item>
/// <item>Defense: fires at what the pilot attacks (with lasers, or rockets in the last
/// <see cref="RocketAttackWindowMs"/>); if the pilot attacks nothing, at whoever attacked the pilot in the last
/// <see cref="DefendWindowMs"/>. It keeps following while its place is within its laser range of the target, and
/// otherwise moves just within range of it; never for a target more than <see cref="LeashDistance"/> from the
/// pilot.</item>
/// <item>Collect: flies straight onto the pilot's loot boxes and the crystals within <see cref="CollectRadius"/> of the
/// pilot (of the groups the player chose), stays on each as long as taking it lasts and puts it into its own hold;
/// with a full hold, or nothing to take, it follows.</item>
/// <item>Kamikaze: flies at full speed into the target the pilot attacks, aiming through it, and blows up on it
/// (<see cref="Map.Explode"/>); once set off it keeps going even if the pilot stops attacking, until the target is
/// gone.</item>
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

    /// <summary>The pet's place in its pilot's frame (X forward, Y to the left): 10 m away, 30° off straight behind.</summary>
    public static readonly Vector2 Slot = new Vector2(MathF.Cos(MathF.PI * 5f / 6f), MathF.Sin(MathF.PI * 5f / 6f)) * 10f;
    /// <summary>Farther than this (m) from its place, the pet flies at its own speed to catch up...</summary>
    public const float CatchUpFrom = 5f;
    /// <summary>
    /// Once it is no longer behind its place it keeps the pilot's speed; standing, it counts as at its place within
    /// this (m).
    /// </summary>
    public const float CaughtUpWithin = 1.5f;
    /// <summary>Got more than <see cref="CatchUpFrom"/> ahead of its place, it flies at this share of the pilot's speed.</summary>
    private const float DropBackShare = 0.8f;
    /// <summary>A course is set again only when where it heads moved this far (m)...</summary>
    private const float RepathDistance = 1.5f;
    /// <summary>...or its speed is this far (m/s) off.</summary>
    private const float RepaceSpeed = 0.3f;
    /// <summary>A fighting pet keeps to its place while that is within this share of its laser range of the target...</summary>
    private const float InRangeShare = 0.85f;
    /// <summary>...otherwise it goes to this share of its range from the target.</summary>
    private const float ApproachShare = 0.7f;
    private const float KamikazeHitDistance = 5f;
    /// <summary>The kamikaze aims this far beyond its target, so it never slows down on the way.</summary>
    private const float RamOvershoot = 40f;

    private long _nextThinkMs;
    /// <summary>Where the pilot last flew: its place is kept turned that way while the pilot stands.</summary>
    private Vector2 _heading = new(0, 1);
    /// <summary>Whether it is catching up with its place (at its own speed).</summary>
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

    // The seed is kept for the map's call; the pet's moves need no chance any more.
    public PetBrain(int seed) { }

    /// <summary>Where a pet starts relative to its pilot: its place (<see cref="Slot"/>), by where the pilot flies.</summary>
    public static Vector2 FollowOffset(ShipEntity owner, long nowMs) =>
        Turn(Slot, owner.Move.Direction == Vector2.Zero ? new Vector2(0, 1) : owner.Move.Direction);

    public void Update(Map map, ShipEntity pet, long nowMs)
    {
        if (_ramTargetId != 0 && RamHit(map, pet, nowMs)) return;
        if (map.Find(pet.OwnerId) is not { IsDead: false, Hangar.Pet: { } owned } owner)
            return; // the map takes the pet away with its pilot
        // It thinks at once when the pilot takes a new course (so it sets off with it, not a moment later), and every
        // tick while catching up (it must take the pilot's speed the moment it reaches its place).
        if (nowMs < _nextThinkMs && !_catchingUp && owner.Move == _ownerMove) return;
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
                Fight(map, pet, owner, target, nowMs);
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

    /// <summary>Its place next to the pilot at <paramref name="atMs"/>, turned with where the pilot flies.</summary>
    private Vector2 SlotAt(ShipEntity owner, long atMs) => owner.PositionAt(atMs) + Turn(Slot, _heading);

    /// <summary>
    /// Keeps its place by the pilot: alongside it at its speed while it flies (catching up at its own speed when far
    /// behind), onto its place when it stands.
    /// </summary>
    private void Follow(Map map, ShipEntity pet, ShipEntity owner, long nowMs)
    {
        var position = pet.PositionAt(nowMs);
        var slot = SlotAt(owner, nowMs);
        if (!owner.Move.IsMovingAt(nowMs))
        {
            // The pilot stands: onto its place (at once if it is far, else as fast as the pilot flies), and stay.
            _catchingUp = false;
            var away = Vector2.Distance(position, slot);
            if (away <= CaughtUpWithin && !pet.Move.IsMovingAt(nowMs)) return;
            Head(map, pet, WorldConfig.ClampToMap(slot), nowMs,
                away > CatchUpFrom ? pet.MoveSpeed : Math.Min(owner.MoveSpeed, pet.MoveSpeed));
            return;
        }
        // The pilot flies. How far the pet is behind its place along the way (negative: ahead of it).
        var lag = Vector2.Dot(slot - position, _heading);
        if (lag > CatchUpFrom) _catchingUp = true;
        else if (lag <= 0f) _catchingUp = false;
        // One straight line to where its place will be once the pilot stops: at the pilot's speed alongside it (the
        // same distance to go, so they arrive together), at its own speed while catching up, a little slower than
        // the pilot when it got well ahead.
        var end = WorldConfig.ClampToMap(owner.Move.To + Turn(Slot, _heading));
        var pace = _catchingUp ? pet.MoveSpeed
            : lag < -CatchUpFrom ? owner.Move.Speed * DropBackShare
            : owner.Move.Speed;
        Head(map, pet, end, nowMs, Math.Min(pace, pet.MoveSpeed));
    }

    /// <summary>Sets a course to <paramref name="to"/> at <paramref name="speed"/> unless it already flies about so.</summary>
    private static void Head(Map map, ShipEntity pet, Vector2 to, long nowMs, float speed)
    {
        var position = pet.PositionAt(nowMs);
        var moving = pet.Move.IsMovingAt(nowMs);
        if (moving && Vector2.Distance(pet.Move.To, to) <= RepathDistance && Math.Abs(pet.Move.Speed - speed) <= RepaceSpeed)
            return;
        if (!moving && Vector2.Distance(position, to) <= RepathDistance) return;
        map.MoveTo(pet, to, nowMs, speed);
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
    /// Fires at the target; keeps following its pilot while its place is within reach of the target, otherwise moves
    /// just within range of it (on the side it comes from).
    /// </summary>
    private void Fight(Map map, ShipEntity pet, ShipEntity owner, ShipEntity target, long nowMs)
    {
        if (pet.TargetId != target.Id) map.SelectTarget(pet, target.Id, nowMs);
        if (!pet.Attacking) map.SetAttacking(pet, true, nowMs);
        var range = pet.Stats.LaserRange;
        var aim = target.PositionAt(nowMs);
        if (Vector2.Distance(SlotAt(owner, nowMs), aim) <= range * InRangeShare)
        {
            Follow(map, pet, owner, nowMs);
            return;
        }
        var position = pet.PositionAt(nowMs);
        if (Vector2.Distance(position, aim) <= range * InRangeShare && !pet.Move.IsMovingAt(nowMs)) return; // in range: stay
        var from = position - aim;
        var side = from.LengthSquared() > 0.01f ? Vector2.Normalize(from) : -_heading;
        Head(map, pet, WorldConfig.ClampToMap(aim + side * range * ApproachShare), nowMs, pet.MoveSpeed);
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
    /// Flies into the target at full speed, aiming where the target will be when it gets there and beyond it, so it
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
        Head(map, pet, WorldConfig.ClampToMap(through), nowMs, pet.MoveSpeed);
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

    /// <summary>Flies straight onto the pickup at full speed, stays on it for <paramref name="gatherMs"/>, then takes it.</summary>
    private void Collect(Map map, ShipEntity pet, ShipEntity owner, Vector2 at, int lootId, int oreId, int gatherMs,
        long nowMs)
    {
        StopFiring(map, pet, nowMs);
        var position = pet.PositionAt(nowMs);
        if (Vector2.Distance(position, at) > Map.LootPickupRange)
        {
            _gathering = default;
            if (!pet.Move.IsMovingAt(nowMs) || pet.Move.To != at) map.MoveTo(pet, at, nowMs, pet.MoveSpeed);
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
