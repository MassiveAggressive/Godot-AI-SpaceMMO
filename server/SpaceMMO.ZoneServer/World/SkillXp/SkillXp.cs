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
/// <item>support skills, a share of what the main skill earned, or as much, when the deed was of their kind: hits on
/// moving or far targets, rockets fired and rockets that hit, damage the hull took, shield points regenerated;</item>
/// <item>units mined from asteroids: mining and the skill of the asteroid's kind;</item>
/// <item>damage the shield took; the way flown in a fight; gates jumped through; what was collected.</item>
/// </list>
/// The ship flown gets <see cref="SkillCatalog.ShipShare"/> of it all, each deed counted once (not again for the drones
/// or the pet that did it, nor for support skills).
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
        if (source == DamageSource.Rocket) Add(pilot, SkillType.Guidance, xp);
        if (source == DamageSource.Laser)
        {
            if (target.Move.IsMovingAt(nowMs)) Add(pilot, SkillType.FireControl, xp);
            if (Vector2.Distance(attacker.PositionAt(nowMs), target.PositionAt(nowMs)) > attacker.Stats.LaserRange * SkillCatalog.FarShare)
                Add(pilot, SkillType.Marksman, xp);
        }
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

    /// <summary>
    /// <paramref name="pilot"/> fired rockets that do <paramref name="damage"/> if they all hit: loading them teaches
    /// as much as that would, hit or not (and no more than the target still counts for).
    /// </summary>
    public void RocketsFired(ShipEntity pilot, ShipEntity target, int damage, long nowMs)
    {
        if (PilotOf(target) == pilot || _map.IsInSafeZone(target, nowMs)) return;
        var health = target.Stats.MaxHull + target.Stats.MaxShield;
        damage = Math.Min(damage, health - target.XpDamage.GetValueOrDefault(pilot.Id));
        if (damage <= 0) return;
        var xp = (double)damage / health * target.Stats.XpReward * SkillCatalog.DamageShare;
        Add(pilot, SkillType.QuickLoading, Limited(pilot, target, xp, nowMs, "rockets"));
    }

    /// <summary>
    /// <paramref name="target"/> was hit; if it is a player, what its shield took teaches the shield, and what went
    /// through teaches the hull.
    /// </summary>
    public void DamageTaken(ShipEntity target, ShipEntity attacker, DamageResult result, long nowMs)
    {
        var damage = result.ShieldDamage + result.HullDamage;
        if (!target.IsPlayer || PilotOf(attacker) == target || damage <= 0) return;
        var xp = Limited(target, attacker, attacker.Stats.XpReward * SkillCatalog.ShieldShare, nowMs, "hits");
        var toShield = xp * result.ShieldDamage / damage;
        Learn(target, SkillType.Shield, toShield);
        target.ShieldRepairXp += toShield;
        Add(target, SkillType.HullStrength, xp - toShield);
    }

    /// <summary>
    /// A player's shield regenerated <paramref name="points"/> of the <paramref name="missing"/> ones: shield management
    /// gets that part of what the shield learnt while losing them.
    /// </summary>
    public void Regenerated(ShipEntity ship, int points, int missing)
    {
        if (ship.ShieldRepairXp <= 0 || missing <= 0) return;
        var xp = ship.ShieldRepairXp * Math.Min(1.0, (double)points / missing);
        ship.ShieldRepairXp -= xp;
        Add(ship, SkillType.ShieldManagement, xp);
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

    /// <summary>The pilot's tools broke <paramref name="units"/> off an asteroid: each model learns by its share.</summary>
    public void Mined(ShipEntity pilot, MaterialType material, int units)
    {
        if (pilot.Hangar is not { } hangar) return;
        var xp = units * SkillCatalog.MiningXp(material);
        Learn(pilot, SkillType.Mining, xp);
        Add(pilot, MiningMath.IsCrystal(material) ? SkillType.CrystalCutting : SkillType.RockMining, xp);
        var all = MiningMath.Yield(hangar, material);
        foreach (var group in MiningMath.Tools(hangar).GroupBy(tool => tool.Type).ToList())
            Master(pilot, group.Key, xp * group.Count() * MiningMath.YieldOf(hangar, group.Key, material) / all);
    }

    /// <summary>The player whose ship or pet this is (null for NPCs, and for a pet whose pilot is gone).</summary>
    private ShipEntity? PilotOf(ShipEntity ship) => ship.IsPlayer ? ship : ship.IsPet ? _map.Find(ship.OwnerId) : null;

    /// <summary>
    /// XP from another player (or its pet) counts only up to a few of its kills an hour, for each
    /// <paramref name="source"/> (damage done to it, rockets fired at it, hits taken from it) on its own; from NPCs all of it.
    /// </summary>
    private double Limited(ShipEntity pilot, ShipEntity other, double xp, long nowMs, string source = "pilot") =>
        PilotOf(other) is { } player
            ? pilot.XpLimits.Take($"{source}:{player.Name}", xp,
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
