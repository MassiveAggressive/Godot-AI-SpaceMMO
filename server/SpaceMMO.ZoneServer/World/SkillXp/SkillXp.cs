using System.Numerics;
using SpaceMMO.Shared.Combat;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// What teaches a pilot's skills on a <see cref="Map"/>, and everything that does not count (all in one place; the
/// numbers are in <see cref="SkillCatalog"/>):
/// <list type="bullet">
/// <item>damage done to NPCs, enemy players and their pets: to the weapon's line; drones' and the pet's share also to
/// drone or pet control and the drone model, and to the mastery of the item models that did it;</item>
/// <item>damage the shield took; the way flown in a fight; gates jumped through; what was collected.</item>
/// </list>
/// The ship flown gets <see cref="SkillCatalog.ShipShare"/> of it all, each deed counted once (not again for the drones
/// or the pet that did it).
/// <para>
/// Not counted: one's own pet, radiation, safe zones, more of a target than its whole health (a target that repairs
/// itself is not an endless source), more than <see cref="SkillCatalog.PlayerKillsPerHour"/> kills' worth an hour from
/// one player and its pet, and flying outside a fight or off the map.
/// </para>
/// </summary>
internal sealed class SkillXp
{
    private readonly Map _map;

    public SkillXp(Map map) => _map = map;

    /// <summary><paramref name="attacker"/> (a player or a pet) took <paramref name="result"/> from <paramref name="target"/>.</summary>
    public void DamageDone(ShipEntity attacker, ShipEntity target, DamageResult result, DamageSource source, ItemType? launcher,
        long nowMs)
    {
        if (PilotOf(attacker) is not { Hangar: { } hangar } pilot || PilotOf(target) == pilot || _map.IsInSafeZone(target, nowMs)) return;
        var health = target.Stats.MaxHull + target.Stats.MaxShield;
        var counted = target.XpDamage.GetValueOrDefault(pilot.Id);
        var damage = Math.Min(result.HullDamage + result.ShieldDamage, health - counted);
        if (damage <= 0) return;
        target.XpDamage[pilot.Id] = counted + damage;
        var xp = (double)damage / health * target.Stats.XpReward * SkillCatalog.DamageShare;
        xp = Limited(pilot, target, xp, nowMs);
        if (xp <= 0) return;

        if (source != DamageSource.Kamikaze) Add(pilot, source == DamageSource.Rocket ? SkillType.Launcher : SkillType.Laser, xp);
        if (launcher is { } model)
            Master(pilot, model, xp);
        else if (source == DamageSource.Laser)
            foreach (var (laser, share) in LoadoutMath.ModelShares(hangar, attacker.IsPet ? LoadoutMath.PetItems(hangar) : hangar.ActiveItems))
                Master(pilot, laser, xp * share);
        if (attacker.IsPet)
            Add(pilot, SkillType.PetControl, xp);
        else if (source == DamageSource.Laser)
            foreach (var (drone, share) in LoadoutMath.DroneShares(hangar))
            {
                Add(pilot, SkillType.DroneControl, xp * share);
                Add(pilot, SkillCatalog.Of(drone), xp * share);
            }
        AddToShip(pilot, xp);
    }

    /// <summary><paramref name="target"/> was hit; if it is a player, what its shield took teaches it.</summary>
    public void DamageTaken(ShipEntity target, ShipEntity attacker, DamageResult result, long nowMs)
    {
        if (!target.IsPlayer || PilotOf(attacker) == target || result.ShieldDamage <= 0) return;
        var share = (double)result.ShieldDamage / (result.ShieldDamage + result.HullDamage);
        var xp = Limited(target, attacker, attacker.Stats.XpReward * SkillCatalog.ShieldShare * share, nowMs);
        Learn(target, SkillType.Shield, xp);
    }

    /// <summary>Counts the way a player's ship flew since the last tick, while it fights.</summary>
    public void Flown(ShipEntity ship, long nowMs)
    {
        if (!ship.IsPlayer) return;
        var at = ship.PositionAt(nowMs);
        var from = ship.FlownFrom;
        ship.FlownFrom = at;
        if (from is not { } start || start == at) return;
        if (nowMs - Math.Max(ship.LastAttackMs, ship.LastAttackedMs) > SkillCatalog.FightMs) return;
        if (_map.IsInSafeZone(ship, nowMs) || !_map.Definition.Contains(at)) return;
        Learn(ship, SkillType.Engine, Vector2.Distance(start, at) / SkillCatalog.EngineMeters * _map.Definition.Tier);
    }

    /// <summary>The player jumps through a gate of this map.</summary>
    public void Jumped(ShipEntity ship, int gateId, long nowMs) =>
        Learn(ship, SkillType.Navigation, ship.XpLimits.Take($"gate:{_map.Definition.Id}:{gateId}", SkillCatalog.JumpXp,
            SkillCatalog.JumpXp * SkillCatalog.JumpsPerHour, nowMs));

    /// <summary>The pilot collected <paramref name="units"/> from creatures' boxes or crystals, itself or with its pet.</summary>
    public void Collected(ShipEntity pilot, int units, bool loot, bool byPet)
    {
        if (loot) Add(pilot, SkillType.Looting, units);
        if (byPet) Add(pilot, SkillType.PetControl, units);
        if (loot || byPet) AddToShip(pilot, units);
    }

    /// <summary>The player whose ship or pet this is (null for NPCs, and for a pet whose pilot is gone).</summary>
    private ShipEntity? PilotOf(ShipEntity ship) => ship.IsPlayer ? ship : ship.IsPet ? _map.Find(ship.OwnerId) : null;

    /// <summary>XP from another player (or its pet) counts only up to a few of its kills an hour; from NPCs all of it.</summary>
    private double Limited(ShipEntity pilot, ShipEntity other, double xp, long nowMs) =>
        PilotOf(other) is { } player
            ? pilot.XpLimits.Take($"pilot:{player.Name}", xp,
                player.Stats.XpReward * SkillCatalog.DamageShare * SkillCatalog.PlayerKillsPerHour, nowMs)
            : other.IsPlayerSide ? 0 : xp;

    private void Learn(ShipEntity pilot, SkillType skill, double xp)
    {
        Add(pilot, skill, xp);
        AddToShip(pilot, xp);
    }

    private void AddToShip(ShipEntity pilot, double xp)
    {
        if (pilot.Hangar is { } hangar) Add(pilot, SkillCatalog.Of(hangar.ActiveShip), xp * SkillCatalog.ShipShare);
    }

    private void Master(ShipEntity pilot, ItemType model, double xp)
    {
        if (pilot.Hangar is not { } hangar || xp <= 0) return;
        if (Mastery.Add(hangar.Skills, model, xp * _map.XpFactor) > 0) pilot.RaisedModels.Add(model);
        pilot.ProgressDirty = true;
    }

    private void Add(ShipEntity pilot, SkillType skill, double xp)
    {
        if (pilot.Hangar is not { } hangar || xp <= 0) return;
        var rose = SkillRules.AddXp(hangar.Skills, skill, xp * _map.XpFactor);
        pilot.ProgressDirty = true;
        if (rose > 0) pilot.RaisedSkills.Add(skill);
    }
}
