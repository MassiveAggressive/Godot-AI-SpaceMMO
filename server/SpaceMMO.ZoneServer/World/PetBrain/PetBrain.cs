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
/// (if their group is chosen) and collects them into the pilot's hold, while it has room.</item>
/// <item>Kamikaze: once the pilot attacks a target, flies into it and blows up (<see cref="Map.Explode"/>); it keeps
/// going even if the pilot stops attacking, until the target is gone or may no longer be attacked.</item>
/// </list>
/// With nothing to do it stays where it is while the pilot is near (<see cref="Wander"/>): only once the pilot is more
/// than <see cref="StayDistance"/> away does it set off, heading for a random spot around the pilot (behind it, by
/// where it flies) and picking a new one every second while the pilot keeps moving; once the pilot has stopped and the
/// pet has reached its spot it rests again. It flies at a pace of its own (<see cref="Pace"/>): about the pilot's
/// speed, faster the farther it is from its spot, slowly when it is close, so it eases into its spot.
/// Whatever it does, it sets off slowly and gathers speed (<see cref="Acceleration"/>), never at full speed at once.
/// </summary>
public sealed class PetBrain
{
    private const int ThinkIntervalMs = 250;
    private const float RepathDistance = 2.5f;
    public const int DefendWindowMs = 8000;
    public const float LeashDistance = 120f;
    public const float CollectRadius = 150f;
    private const float KamikazeHitDistance = 4f;
    private const float PreferredRangeShare = 0.7f;

    /// <summary>The idle pet does not move while its pilot is this close (m).</summary>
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
    public const float Acceleration = 14f;
    /// <summary>How often the pet picks a new spot while the pilot keeps moving.</summary>
    public const int WanderEveryMs = 1000;
    public const float WanderMinDistance = 6f;
    public const float WanderMaxDistance = 14f;
    /// <summary>While the pilot moves, spots are at most this far (radians) off straight behind it.</summary>
    private const float BehindSpread = 1.2f;
    /// <summary>The idle pet flies this much faster (m/s) than its pilot per metre it is from its spot...</summary>
    public const float CatchUpGain = 1f;
    /// <summary>...but never slower than this (m/s), nor faster than it can.</summary>
    public const float MinPace = 6f;
    /// <summary>The pace is changed on the way when it is this share off what it should be.</summary>
    private const float PaceTolerance = 0.2f;

    private readonly Random _random;
    private long _nextThinkMs;
    /// <summary>The spot the idle pet heads for; null while it rests (or was busy).</summary>
    private Vector2? _spot;
    private long _nextSpotMs;
    /// <summary>The target it fights, its place round it (from the target) and when it moves to another.</summary>
    private int _fightTargetId;
    private Vector2 _place;
    private long _nextPlaceMs;
    /// <summary>The kamikaze's target once it set off: it does not turn back.</summary>
    private int _ramTargetId;
    /// <summary>The fastest it may fly now: grows while it moves, back to <see cref="StartSpeed"/> when it stops.</summary>
    private float _speedLimit = StartSpeed;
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
        if (nowMs < _nextThinkMs) return;
        _nextThinkMs = nowMs + ThinkIntervalMs;
        if (map.Find(pet.OwnerId) is not { IsDead: false, Hangar.Pet: { } owned } owner)
            return; // the map takes the pet away with its pilot
        if (Math.Abs(pet.Stats.Speed - owner.Stats.Speed * PetCatalog.SpeedFactor) > 0.01f) map.RefreshPet(owner);
        Gather(pet, nowMs);

        var wasSpot = _spot;
        _spot = null; // busy: afterwards it rests unless the pilot is far
        if (owned.ActiveModule != PetModule.Kamikaze) _ramTargetId = 0;
        switch (owned.ActiveModule)
        {
            case PetModule.Kamikaze when RamTarget(map, owner, nowMs) is { } target:
                Ram(map, pet, target, nowMs);
                return;
            case PetModule.Defense when DefenseTarget(map, owner, nowMs) is { } target:
                Fight(map, pet, owner, target, nowMs);
                return;
            case PetModule.Collect when owner.Hangar is not { CargoRoom: <= 0 }
                                        && NearestPickup(map, pet, owner, owned.CollectGroups, nowMs) is var (at, lootId, oreId):
                Collect(map, pet, owner, at, lootId, oreId, nowMs);
                return;
        }
        if (pet.TargetId != 0) map.SelectTarget(pet, 0, nowMs);
        _fightTargetId = 0;
        _spot = wasSpot;
        Wander(map, pet, owner, nowMs);
    }

    /// <summary>
    /// The idle pet: rests while the pilot is within <see cref="StayDistance"/>. Once the pilot is farther it follows:
    /// it heads for a random spot around the pilot (behind it while it moves) and picks a new one every
    /// <see cref="WanderEveryMs"/> while the pilot keeps moving, until the pilot has stopped and the pet is on its spot.
    /// </summary>
    private void Wander(Map map, ShipEntity pet, ShipEntity owner, long nowMs)
    {
        var center = owner.PositionAt(nowMs);
        var moving = owner.Move.IsMovingAt(nowMs);
        var position = pet.PositionAt(nowMs);
        if (_spot is null)
        {
            if (Vector2.Distance(position, center) <= StayDistance)
            {
                if (pet.Move.IsMovingAt(nowMs) && pet.TargetId == 0 && Vector2.Distance(pet.Move.To, center) > StayDistance)
                    map.MoveTo(pet, position, nowMs); // back from a fight next to the pilot: stop there
                return;
            }
            _spot = PickSpot(owner, center, moving, nowMs);
        }
        else if (moving && nowMs >= _nextSpotMs)
            _spot = PickSpot(owner, center, moving, nowMs);
        else if (!moving && Vector2.Distance(position, _spot.Value) <= RepathDistance)
        {
            _spot = null; // there, and the pilot stays: rest
            return;
        }
        Follow(map, pet, _spot!.Value, nowMs, Pace(pet, owner, _spot.Value, nowMs));
    }

    /// <summary>
    /// The speed it may fly at grows by <see cref="Acceleration"/> while it moves (up to its own), and drops back to
    /// <see cref="StartSpeed"/> whenever it stands.
    /// </summary>
    private void Gather(ShipEntity pet, long nowMs)
    {
        var seconds = Math.Clamp((nowMs - _lastThinkMs) / 1000f, 0f, 1f);
        _lastThinkMs = nowMs;
        _speedLimit = pet.Move.IsMovingAt(nowMs)
            ? Math.Min(pet.MoveSpeed, Math.Max(_speedLimit, pet.Move.Speed) + Acceleration * seconds)
            : StartSpeed;
    }

    private Vector2 PickSpot(ShipEntity owner, Vector2 center, bool moving, long nowMs)
    {
        _nextSpotMs = nowMs + WanderEveryMs;
        return WorldConfig.ClampToMap(center + RandomOffset(owner, moving, nowMs));
    }

    /// <summary>
    /// How fast the idle pet heads for <paramref name="spot"/>: its pilot's speed (0 standing) plus
    /// <see cref="CatchUpGain"/> per metre still to go, at least <see cref="MinPace"/>, at most its own speed.
    /// </summary>
    public static float Pace(ShipEntity pet, ShipEntity owner, Vector2 spot, long nowMs)
    {
        var ownerSpeed = owner.Move.IsMovingAt(nowMs) ? owner.Move.Speed : 0f;
        var distance = Vector2.Distance(pet.PositionAt(nowMs), spot);
        return Math.Clamp(ownerSpeed + distance * CatchUpGain, MinPace, pet.MoveSpeed);
    }

    private Vector2 RandomOffset(ShipEntity owner, bool moving, long nowMs)
    {
        var distance = WanderMinDistance + (float)_random.NextDouble() * (WanderMaxDistance - WanderMinDistance);
        float angle;
        if (moving && owner.Move.Direction != Vector2.Zero)
        {
            var back = -owner.Move.Direction;
            angle = MathF.Atan2(back.Y, back.X) + ((float)_random.NextDouble() * 2f - 1f) * BehindSpread;
        }
        else angle = (float)_random.NextDouble() * MathF.Tau;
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

    private void Ram(Map map, ShipEntity pet, ShipEntity target, long nowMs)
    {
        var aim = target.PositionAt(nowMs);
        if (Vector2.Distance(pet.PositionAt(nowMs), aim) <= KamikazeHitDistance)
        {
            _ramTargetId = 0;
            map.Explode(pet, target, nowMs);
            return;
        }
        Follow(map, pet, aim, nowMs);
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
    /// boxes (its id) or a crystal (its id).
    /// </summary>
    private static (Vector2 At, int LootId, int OreId)? NearestPickup(Map map, ShipEntity pet, ShipEntity owner,
        PetCollectGroup groups, long nowMs)
    {
        var center = owner.PositionAt(nowMs);
        var from = pet.PositionAt(nowMs);
        (Vector2, int, int)? best = null;
        var bestDistance = float.MaxValue;
        void Consider(Vector2 at, int lootId, int oreId)
        {
            if (Vector2.Distance(center, at) > CollectRadius) return;
            var distance = Vector2.Distance(from, at);
            if (distance >= bestDistance) return;
            best = (at, lootId, oreId);
            bestDistance = distance;
        }
        if ((groups & PetCollectGroup.CreatureMaterials) != 0)
            foreach (var loot in map.LootOf(owner)) Consider(loot.Position, loot.Id, 0);
        if ((groups & PetCollectGroup.Crystals) != 0)
            foreach (var ore in map.Ores) Consider(ore.Position, 0, ore.Id);
        return best;
    }

    private void Collect(Map map, ShipEntity pet, ShipEntity owner, Vector2 at, int lootId, int oreId, long nowMs)
    {
        if (pet.TargetId != 0) map.SelectTarget(pet, 0, nowMs);
        if (Vector2.Distance(pet.PositionAt(nowMs), at) <= Map.LootPickupRange)
        {
            if (lootId != 0) map.CollectForOwner(owner, lootId);
            else map.CollectOreForOwner(owner, pet, oreId);
            return;
        }
        var pace = Math.Min(pet.MoveSpeed, _speedLimit);
        if (pet.Move.To != at || !OnPace(pet, pace)) map.MoveTo(pet, at, nowMs, pace); // right onto it
    }

    /// <summary>
    /// Heads for <paramref name="spot"/> (at <paramref name="pace"/>, or full speed, but no faster than it has gathered
    /// so far) unless already going (close enough) there at about that pace.
    /// </summary>
    private void Follow(Map map, ShipEntity pet, Vector2 spot, long nowMs, float? pace = null)
    {
        var position = pet.PositionAt(nowMs);
        if (Vector2.Distance(position, spot) <= Map.LootPickupRange / 2) return;
        var moving = pet.Move.IsMovingAt(nowMs);
        var speed = Math.Min(pace ?? pet.MoveSpeed, _speedLimit);
        if (moving && Vector2.Distance(pet.Move.To, spot) <= RepathDistance && OnPace(pet, speed)) return;
        if (!moving && Vector2.Distance(position, spot) <= RepathDistance) return;
        map.MoveTo(pet, spot, nowMs, speed);
    }

    private static bool OnPace(ShipEntity pet, float speed) => Math.Abs(pet.Move.Speed - speed) <= speed * PaceTolerance;
}
