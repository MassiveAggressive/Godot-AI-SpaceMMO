using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.World;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// A pet's behaviour, thought through four times a second, by its pilot's chosen module
/// (<see cref="OwnedPet.ActiveModule"/>):
/// <list type="bullet">
/// <item>Defense: fires at the pilot's target while the pilot attacks it; otherwise at whoever attacked the pilot in
/// the last <see cref="DefendWindowMs"/>. It keeps within its laser range of the target but never strays more than
/// <see cref="LeashDistance"/> from the pilot.</item>
/// <item>Collect: flies onto the pilot's loot boxes within <see cref="CollectRadius"/> of the pilot (if their group is
/// chosen) and collects them for the pilot.</item>
/// <item>Kamikaze: while the pilot attacks a target, flies into it and blows up (<see cref="Map.Explode"/>).</item>
/// </list>
/// With nothing to do it stays near the pilot without copying its every move (<see cref="Wander"/>): a second after
/// the pilot sets off it heads for a random spot around (behind, by where the pilot flies) and picks a new one every
/// second while the pilot keeps moving, and once more a second after the pilot stops. It flies there at a pace of
/// its own (<see cref="Pace"/>): about the pilot's speed, faster the farther it is from its spot, slowly when it is
/// close, so it eases into a new spot next to a pilot standing still instead of darting there.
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

    /// <summary>How long after the pilot sets off (or stops) the pet picks a new spot.</summary>
    public const int WanderDelayMs = 1000;
    /// <summary>How often the pet picks a new spot while the pilot keeps moving.</summary>
    public const int WanderEveryMs = 1000;
    public const float WanderMinDistance = 6f;
    public const float WanderMaxDistance = 14f;
    /// <summary>While the pilot moves, spots are at most this far (radians) off straight behind it.</summary>
    private const float BehindSpread = 1.2f;
    /// <summary>Farther than this from its pilot (after a fight, say) the pet picks a spot at once.</summary>
    private const float CatchUpDistance = 60f;
    /// <summary>The idle pet flies this much faster (m/s) than its pilot per metre it is from its spot...</summary>
    public const float CatchUpGain = 0.7f;
    /// <summary>...but never slower than this (m/s), nor faster than it can.</summary>
    public const float MinPace = 3f;
    /// <summary>The pace is changed on the way when it is this share off what it should be.</summary>
    private const float PaceTolerance = 0.2f;

    private readonly Random _random;
    private long _nextThinkMs;
    /// <summary>The spot the idle pet heads for, or null when it was busy (a new one is picked at once).</summary>
    private Vector2? _spot;
    private long _nextSpotMs;
    private bool _ownerWasMoving;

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

        var wasSpot = _spot;
        _spot = null; // busy: an idle pet picks a new spot at once
        switch (owned.ActiveModule)
        {
            case PetModule.Kamikaze when PilotTarget(map, owner, nowMs) is { } target:
                Ram(map, pet, target, nowMs);
                return;
            case PetModule.Defense when DefenseTarget(map, owner, nowMs) is { } target:
                Fight(map, pet, owner, target, nowMs);
                return;
            case PetModule.Collect when (owned.CollectGroups & PetCollectGroup.CreatureMaterials) != 0
                                        && NearestLoot(map, pet, owner, nowMs) is { } loot:
                Collect(map, pet, owner, loot, nowMs);
                return;
        }
        if (pet.TargetId != 0) map.SelectTarget(pet, 0, nowMs);
        _spot = wasSpot;
        Wander(map, pet, owner, nowMs);
    }

    /// <summary>
    /// The idle pet: keeps its spot near the pilot. A second after the pilot sets off, and every second while it
    /// keeps moving, the pet picks a random spot around the pilot (behind it, so it trails); a second after the
    /// pilot stops it picks one more around where the pilot stopped. In between it stays where it was headed.
    /// </summary>
    private void Wander(Map map, ShipEntity pet, ShipEntity owner, long nowMs)
    {
        var center = owner.PositionAt(nowMs);
        var moving = owner.Move.IsMovingAt(nowMs);
        if (moving != _ownerWasMoving) _nextSpotMs = nowMs + WanderDelayMs; // set off or stopped: a second later
        _ownerWasMoving = moving;
        var due = _nextSpotMs != 0 && nowMs >= _nextSpotMs;
        if (_spot is null || due || Vector2.Distance(pet.PositionAt(nowMs), center) > CatchUpDistance)
        {
            _spot = WorldConfig.ClampToMap(center + RandomOffset(owner, moving, nowMs));
            _nextSpotMs = moving ? nowMs + WanderEveryMs : 0;
        }
        Follow(map, pet, _spot.Value, nowMs, Pace(pet, owner, _spot.Value, nowMs));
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

    /// <summary>The ship the pilot is firing at, if the pet may go for it.</summary>
    private static ShipEntity? PilotTarget(Map map, ShipEntity owner, long nowMs) =>
        owner.Attacking && map.Find(owner.TargetId) is { IsDead: false } target && Allowed(map, owner, target, nowMs)
            ? target
            : null;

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

    private static void Ram(Map map, ShipEntity pet, ShipEntity target, long nowMs)
    {
        var aim = target.PositionAt(nowMs);
        if (Vector2.Distance(pet.PositionAt(nowMs), aim) <= KamikazeHitDistance)
        {
            map.Explode(pet, target, nowMs);
            return;
        }
        Follow(map, pet, aim, nowMs);
    }

    private static void Fight(Map map, ShipEntity pet, ShipEntity owner, ShipEntity target, long nowMs)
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
        var range = pet.Stats.LaserRange;
        var distance = Vector2.Distance(position, aim);
        if (distance > range * 0.9f)
        {
            var away = distance > 0.01f ? (position - aim) / distance : Vector2.UnitX;
            Follow(map, pet, aim + away * range * PreferredRangeShare, nowMs);
        }
    }

    private static Loot? NearestLoot(Map map, ShipEntity pet, ShipEntity owner, long nowMs)
    {
        var center = owner.PositionAt(nowMs);
        var from = pet.PositionAt(nowMs);
        Loot? best = null;
        var bestDistance = float.MaxValue;
        foreach (var loot in map.LootOf(owner))
        {
            if (Vector2.Distance(center, loot.Position) > CollectRadius) continue;
            var distance = Vector2.Distance(from, loot.Position);
            if (distance >= bestDistance) continue;
            best = loot;
            bestDistance = distance;
        }
        return best;
    }

    private static void Collect(Map map, ShipEntity pet, ShipEntity owner, Loot loot, long nowMs)
    {
        if (pet.TargetId != 0) map.SelectTarget(pet, 0, nowMs);
        if (Vector2.Distance(pet.PositionAt(nowMs), loot.Position) <= Map.LootPickupRange)
        {
            map.CollectForOwner(owner, loot.Id);
            return;
        }
        if (pet.Move.To != loot.Position) map.MoveTo(pet, loot.Position, nowMs); // right onto it
    }

    /// <summary>
    /// Heads for <paramref name="spot"/> (at <paramref name="pace"/>, or full speed) unless already going (close
    /// enough) there at about that pace.
    /// </summary>
    private static void Follow(Map map, ShipEntity pet, Vector2 spot, long nowMs, float? pace = null)
    {
        var position = pet.PositionAt(nowMs);
        if (Vector2.Distance(position, spot) <= Map.LootPickupRange / 2) return;
        var moving = pet.Move.IsMovingAt(nowMs);
        var speed = pace ?? pet.MoveSpeed;
        var onPace = Math.Abs(pet.Move.Speed - speed) <= speed * PaceTolerance;
        if (moving && Vector2.Distance(pet.Move.To, spot) <= RepathDistance && onPace) return;
        if (!moving && Vector2.Distance(position, spot) <= RepathDistance) return;
        map.MoveTo(pet, spot, nowMs, pace);
    }
}
