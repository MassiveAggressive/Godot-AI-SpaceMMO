using System.Numerics;
using SpaceMMO.Shared.Combat;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// Game state of one map, without any networking: the server feeds it commands and <see cref="Update"/> calls, and
/// it reports every change through <see cref="IMapEvents"/>. Times are server milliseconds.
/// </summary>
public sealed class Map
{
    private const int RegenStepMs = 1000;

    private readonly Dictionary<int, ShipEntity> _ships = new();
    private readonly List<NpcSpawner> _spawners;
    private readonly IMapEvents _events;
    private readonly List<ShipEntity> _updateBuffer = new();
    private int _nextEntityId = 1;

    public Map(IMapEvents events, Random? random = null, IEnumerable<SpawnerConfig>? spawners = null)
    {
        _events = events;
        Random = random ?? new Random();
        _spawners = (spawners ?? []).Select(config => new NpcSpawner(config)).ToList();
    }

    public Random Random { get; }

    /// <summary>All ships, including destroyed player ships waiting to respawn.</summary>
    public IReadOnlyCollection<ShipEntity> Ships => _ships.Values;

    public IEnumerable<ShipEntity> AliveShips => _ships.Values.Where(ship => !ship.IsDead);

    public ShipEntity? Find(int entityId) => entityId == 0 ? null : _ships.GetValueOrDefault(entityId);

    // ---- Spawning ----

    /// <summary>
    /// Places a player ship at <paramref name="position"/> (where the pilot logged out) or, without one, at a random
    /// point near the spawn center.
    /// </summary>
    public ShipEntity SpawnPlayerShip(string name, long nowMs, Vector2? position = null)
    {
        var ship = new ShipEntity(_nextEntityId++, EntityKind.PlayerShip, ShipType.Starter, name,
            MoveState.Stationary(position is { } at ? WorldConfig.ClampToMap(at) : RandomSpawnPoint(), nowMs));
        _ships.Add(ship.Id, ship);
        _events.ShipSpawned(ship);
        return ship;
    }

    public ShipEntity SpawnNpc(NpcSpawner spawner, long nowMs)
    {
        var type = spawner.Config.Type;
        var ship = new ShipEntity(_nextEntityId++, EntityKind.Npc, type, ShipCatalog.Get(type).Name,
            MoveState.Stationary(spawner.RandomPoint(Random), nowMs))
        {
            Brain = new NpcBrain(spawner),
        };
        _ships.Add(ship.Id, ship);
        _events.ShipSpawned(ship);
        return ship;
    }

    /// <summary>A player leaves the map (disconnect).</summary>
    public void RemovePlayerShip(ShipEntity ship)
    {
        if (!_ships.Remove(ship.Id)) return;
        _events.ShipRemoved(ship);
    }

    // ---- Commands ----

    /// <summary>Sends the ship from where it is now toward <paramref name="target"/> (clamped to the map).</summary>
    public void MoveTo(ShipEntity ship, Vector2 target, long nowMs)
    {
        if (ship.IsDead) return;
        ship.Move = new MoveState(ship.PositionAt(nowMs), WorldConfig.ClampToMap(target), ship.Stats.Speed, nowMs);
        _events.ShipMoved(ship);
    }

    /// <summary>
    /// Locks onto <paramref name="targetId"/> (0 clears). An invalid target (missing, dead, itself) clears the lock.
    /// A new target stops the attack, so a misclick never fires at the wrong ship.
    /// </summary>
    public void SelectTarget(ShipEntity ship, int targetId, long nowMs)
    {
        if (ship.IsDead) return;
        var target = Find(targetId);
        var newTargetId = target is null || target.IsDead || target == ship ? 0 : targetId;
        if (newTargetId != ship.TargetId) ship.Attacking = false;
        ship.TargetId = newTargetId;
        _events.CombatStateChanged(ship);
    }

    /// <summary>Starts or stops firing at the locked target. Starting without a valid target is refused.</summary>
    public void SetAttacking(ShipEntity ship, bool attacking, long nowMs)
    {
        if (ship.IsDead) return;
        var target = Find(ship.TargetId);
        ship.Attacking = attacking && target is { IsDead: false };
        _events.CombatStateChanged(ship);
    }

    // ---- Simulation ----

    public void Update(long nowMs)
    {
        foreach (var spawner in _spawners)
            spawner.Update(this, nowMs);

        // Copy: ships may die (and NPCs be removed) during the loop.
        _updateBuffer.Clear();
        _updateBuffer.AddRange(_ships.Values);
        foreach (var ship in _updateBuffer)
        {
            if (ship.IsDead)
            {
                if (ship.IsPlayer && nowMs >= ship.RespawnAtMs) Respawn(ship, nowMs);
                continue;
            }
            ship.Brain?.Update(this, ship, nowMs);
            Fire(ship, nowMs);
            Regenerate(ship, nowMs);
        }

        foreach (var ship in _updateBuffer)
        {
            if (!ship.HealthDirty) continue;
            ship.HealthDirty = false;
            if (!ship.IsDead) _events.HealthChanged(ship);
        }
    }

    private void Fire(ShipEntity ship, long nowMs)
    {
        if (!ship.Attacking) return;

        var target = Find(ship.TargetId);
        if (target is null || target.IsDead)
        {
            ship.Attacking = false;
            ship.TargetId = 0;
            _events.CombatStateChanged(ship);
            return;
        }

        if (nowMs < ship.NextFireMs) return;
        var stats = ship.Stats;
        if (Vector2.Distance(ship.PositionAt(nowMs), target.PositionAt(nowMs)) > stats.LaserRange)
            return; // keeps attacking; fires once back in range

        ship.NextFireMs = nowMs + stats.FireIntervalMs;
        var hit = CombatMath.RollHit(Random, stats.HitChance);
        var damage = hit ? CombatMath.RollDamage(Random, stats.LaserDamageMin, stats.LaserDamageMax) : 0;
        _events.ShotFired(ship, target, damage, hit);
        if (hit) Damage(target, damage, ship, nowMs);
    }

    private void Damage(ShipEntity target, int damage, ShipEntity attacker, long nowMs)
    {
        var result = CombatMath.Apply(target.Hull, target.Shield, damage);
        target.Hull = result.Hull;
        target.Shield = result.Shield;
        target.LastDamagedMs = nowMs;
        target.HealthDirty = true;

        if (target.Hull <= 0)
        {
            Kill(target, attacker, nowMs);
            return;
        }
        target.Brain?.OnDamaged(this, target, attacker, nowMs);
    }

    private void Kill(ShipEntity ship, ShipEntity? killer, long nowMs)
    {
        ship.IsDead = true;
        ship.Attacking = false;
        ship.TargetId = 0;
        ship.HealthDirty = false;
        ship.Move = MoveState.Stationary(ship.PositionAt(nowMs), nowMs);
        _events.ShipDied(ship, killer);

        // Everyone locked onto it loses the target now, not at their next shot.
        foreach (var other in _ships.Values)
        {
            if (other.TargetId != ship.Id) continue;
            other.TargetId = 0;
            other.Attacking = false;
            _events.CombatStateChanged(other);
        }

        if (killer is { IsPlayer: true } && !ship.IsPlayer)
            _events.Rewarded(killer, ship.Stats.XpReward, ship.Stats.CreditReward);

        if (ship.IsPlayer)
        {
            ship.RespawnAtMs = nowMs + WorldConfig.PlayerRespawnDelayMs;
            _events.CombatStateChanged(ship);
        }
        else
        {
            _ships.Remove(ship.Id);
            ship.Brain?.Home.OnNpcDied(nowMs);
        }
    }

    private void Respawn(ShipEntity ship, long nowMs)
    {
        ship.IsDead = false;
        ship.Hull = ship.Stats.MaxHull;
        ship.Shield = ship.Stats.MaxShield;
        ship.Move = MoveState.Stationary(RandomSpawnPoint(), nowMs);
        ship.LastDamagedMs = long.MinValue / 2;
        _events.ShipSpawned(ship);
    }

    /// <summary>Out of combat, shield and then hull fill up again in one-second steps.</summary>
    private static void Regenerate(ShipEntity ship, long nowMs)
    {
        if (nowMs < ship.NextRegenMs) return;
        ship.NextRegenMs = nowMs + RegenStepMs;

        var stats = ship.Stats;
        var sinceDamage = nowMs - ship.LastDamagedMs;
        if (sinceDamage >= CombatMath.ShieldRegenDelayMs && ship.Shield < stats.MaxShield)
        {
            ship.Shield = Math.Min(stats.MaxShield,
                ship.Shield + CombatMath.RegenAmount(stats.MaxShield, CombatMath.ShieldRegenPerSecond));
            ship.HealthDirty = true;
        }
        if (sinceDamage >= CombatMath.HullRegenDelayMs && ship.Hull < stats.MaxHull)
        {
            ship.Hull = Math.Min(stats.MaxHull,
                ship.Hull + CombatMath.RegenAmount(stats.MaxHull, CombatMath.HullRegenPerSecond));
            ship.HealthDirty = true;
        }
    }

    private Vector2 RandomSpawnPoint()
    {
        var angle = Random.NextSingle() * MathF.Tau;
        var distance = MathF.Sqrt(Random.NextSingle()) * WorldConfig.SpawnRadius;
        return WorldConfig.ClampToMap(
            WorldConfig.SpawnCenter + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance);
    }
}
