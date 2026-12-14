using System.Numerics;
using SpaceMMO.Shared.Economy;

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
/// With nothing to do it follows the pilot, a little behind and to the side.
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

    private long _nextThinkMs;

    /// <summary>Where the pet keeps relative to its pilot: behind it (by where it flies) and to its left.</summary>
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
        Follow(map, pet, owner.PositionAt(nowMs) + FollowOffset(owner, nowMs), nowMs);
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
        map.MayAttack(owner, target) && !map.IsInSafeZone(owner, nowMs)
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

    /// <summary>Heads for <paramref name="spot"/> unless already going (close enough) there.</summary>
    private static void Follow(Map map, ShipEntity pet, Vector2 spot, long nowMs)
    {
        var position = pet.PositionAt(nowMs);
        if (Vector2.Distance(position, spot) <= Map.LootPickupRange / 2) return;
        if (pet.Move.IsMovingAt(nowMs) && Vector2.Distance(pet.Move.To, spot) <= RepathDistance) return;
        if (!pet.Move.IsMovingAt(nowMs) && Vector2.Distance(position, spot) <= RepathDistance) return;
        map.MoveTo(pet, spot, nowMs);
    }
}
