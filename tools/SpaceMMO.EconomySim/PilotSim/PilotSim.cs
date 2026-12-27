using System.Numerics;
using SpaceMMO.Shared.Combat;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;
using SpaceMMO.Shared.World;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.EconomySim;

/// <summary>
/// One pilot alone on a real server map (its creatures, ore, rules), played by simple rules: a fighter goes for the
/// creature that pays best for the time it takes and can be survived, keeps out of its reach where its own range allows,
/// gives up on what repairs itself faster than it can be hurt, takes the loot, and flees to a warp tower and home to repair when nearly destroyed. A miner digs the ore that brings most for the
/// time, fights back with its drones, flees as well and sells whenever the hold is full. Flights beyond the map are
/// reckoned (<see cref="Travel"/>), not flown, and nobody attacks there. Skills stay as they are, unless it learns
/// (<see cref="Career"/>): then they rise by the server's own rules, and its flight goes on as long as wanted (<see cref="Fly"/>).
/// </summary>
internal sealed class PilotSim
{
    private const int TickMs = 50;
    private const int ThinkMs = 250;
    private const double SellSeconds = 10;
    private const double RebuySeconds = 20;
    /// <summary>Share of hull and shield at which it flees, and above which it starts another fight.</summary>
    private const float FleeBelow = 0.35f;
    private const float ReadyAbove = 0.7f;
    /// <summary>It keeps its target this share of its laser range away.</summary>
    private const float KeepAt = 0.92f;

    private readonly bool _miner;
    private readonly bool _learns;
    private readonly AmmoType _ammo;
    private readonly HangarState _template;
    private readonly Map _map;
    private SimResult _result = new();
    private readonly Payment _netLoss;
    private HangarState _hangar;
    private ShipEntity? _ship;
    private long _backMs;
    private Vector2 _backAt;
    private bool _fleeing;
    private bool _selling;
    private long _now;
    /// <summary>When the target should have been destroyed at the latest: then it is left alone for a while.</summary>
    private long _giveUpMs;
    private readonly Dictionary<int, long> _leftAloneUntil = new();
    private const int LeaveAloneMs = 600_000;

    /// <param name="template">What it flies with; bought again after every loss.</param>
    /// <param name="learns">Its skills and quests go on in <paramref name="template"/>.</param>
    public PilotSim(HangarState template, bool miner, int mapId, int seed, bool learns)
    {
        _miner = miner;
        _learns = learns;
        _template = template;
        _ammo = template.SelectedAmmo;
        _hangar = Outfit();
        var definition = MapCatalog.Get(mapId);
        _map = new Map(new SimEvents(() => _result), new Random(seed), MapLayout.For(definition), definition,
            oreFields: MapLayout.OreFieldsFor(definition), richOre: MapContents.RichOre(definition))
        {
            SafeZones = true,
            XpFactor = learns ? 1 : 0,
        };
        // The insurance pays part of the ship; the pilot flies back and takes from the wreck what it left of the rest.
        var loss = HangarRules.LossOf(_template);
        var hull = ShipCatalog.Get(loss.Type).Price;
        var all = HangarRules.RebuyPrice(loss);
        _netLoss = new Payment(Credits: hull - Insurance.For(loss.Type) + (long)((all.Credits - hull) * (1 - Wreckage.KeptShare)),
            Eter: (long)(all.Eter * (1 - Wreckage.KeptShare)));
        _backAt = definition.Towers[0].Position;
    }

    public static SimResult Run(Stage stage, int mapId, int seed, double hours) => new PilotSim(stage.Build(), stage.Miner, mapId, seed, learns: false).Run(hours);

    /// <summary>Flies this long and sells what is in the hold then.</summary>
    public SimResult Run(double hours)
    {
        Fly(hours);
        Sell();
        return _result;
    }

    /// <summary>Flies on for this long; returns what that brought (what is in the hold counts once it is sold).</summary>
    public SimResult Fly(double hours)
    {
        _result = new SimResult { Hours = hours };
        for (var end = _now + (long)(hours * 3_600_000); _now < end; _now += TickMs)
        {
            _map.Update(_now);
            if (_ship is null)
            {
                if (_now >= _backMs) _ship = _map.SpawnPlayerShip("Sim", _now, _backAt, _hangar, Faction.Helion);
                else _result.AwayMinutes += TickMs / 60_000.0;
            }
            else if (_now % ThinkMs == 0) Think(_ship);
        }
        CountAmmo();
        return _result;
    }

    /// <summary>A new set of what it flies with; the skills and quests of a pilot that learns are the same ones on.</summary>
    private HangarState Outfit()
    {
        var hangar = Stage.Copy(_template);
        if (_learns) (hangar.Skills, hangar.Quests) = (_template.Skills, _template.Quests);
        return hangar;
    }

    private void Think(ShipEntity ship)
    {
        if (ship.IsDead)
        {
            Died(ship);
            return;
        }
        if (_hangar.AmmoCount(_ammo) < AmmoRules.DefaultRounds / 2) CountAmmo();
        var at = ship.PositionAt(_now);
        var health = (float)(ship.Hull + ship.Shield) / (ship.Stats.MaxHull + ship.Stats.MaxShield);
        if (_fleeing || _selling)
        {
            Leave(ship, at);
            return;
        }
        var attackers = _map.AliveShips.Where(npc => !npc.IsPlayerSide && npc.TargetId == ship.Id).ToList();
        if (health < FleeBelow && attackers.Count > 0)
        {
            _fleeing = true;
            if (ship.TargetId != 0) _leftAloneUntil[ship.TargetId] = _now + LeaveAloneMs; // too much for this ship
            _result.Retreats++;
            Leave(ship, at);
            return;
        }
        if (_miner) Mine(ship, at, health, attackers);
        else Hunt(ship, at, health, attackers);
    }

    // ---- Fighting ----

    private void Hunt(ShipEntity ship, Vector2 at, float health, List<ShipEntity> attackers)
    {
        var target = _map.Find(ship.TargetId);
        attackers.RemoveAll(IsLeftAlone);
        if (target is { IsDead: false } && _now > _giveUpMs) // it repairs itself faster than it is hurt
        {
            _leftAloneUntil[target.Id] = _now + LeaveAloneMs;
            _map.SelectTarget(ship, 0, _now);
            target = null;
        }
        if (target is null or { IsDead: true })
        {
            if (attackers.Count == 0 && _map.LootBoxes.Where(loot => loot.OwnerId == ship.Id).MinBy(loot => Vector2.Distance(at, loot.Position)) is { } loot
                && _hangar.CargoRoom > 0)
            {
                if (ship.CollectLootId != loot.Id) _map.CollectLoot(ship, loot.Id, _now);
                return;
            }
            target = attackers.MinBy(npc => Vector2.Distance(at, npc.PositionAt(_now)));
            if (target is null && health < ReadyAbove) return; // repairs where it is
            target ??= Prey(ship, at);
            if (target is null) return;
            _map.SelectTarget(ship, target.Id, _now);
            _map.SetAttacking(ship, true, _now);
            _giveUpMs = _now + (long)(1000 * (3 * KillSeconds(ship, target) + 20 + Vector2.Distance(at, target.PositionAt(_now)) / ship.Stats.Speed));
        }
        KeepDistance(ship, at, target);
    }

    /// <summary>The creature that pays best for the time, of those the ship outlasts.</summary>
    private ShipEntity? Prey(ShipEntity ship, Vector2 at)
    {
        var npcs = _map.AliveShips.Where(npc => !npc.IsPlayerSide).ToList();
        ShipEntity? best = null;
        var bestScore = 0.0;
        foreach (var npc in npcs)
        {
            var kill = KillSeconds(ship, npc);
            if (kill > 600 || IsLeftAlone(npc) || !Outlasts(ship, npc, npcs, kill)) continue;
            var fly = Math.Max(0, Vector2.Distance(at, npc.PositionAt(_now)) - ship.Stats.LaserRange) / ship.Stats.Speed;
            var score = npc.Stats.CreditReward / (kill + fly + 4);
            if (score <= bestScore) continue;
            (best, bestScore) = (npc, score);
        }
        return best;
    }

    private bool IsLeftAlone(ShipEntity npc) => _leftAloneUntil.GetValueOrDefault(npc.Id) > _now;

    private double KillSeconds(ShipEntity ship, ShipEntity npc)
    {
        var damage = (ship.Stats.LaserDamageMin + ship.Stats.LaserDamageMax) / 2.0 * AmmoCatalog.Get(_ammo).DamageMultiplier
                     * ship.Stats.HitChance * 1000 / ship.Stats.FireIntervalMs;
        return damage <= 0 ? double.PositiveInfinity : (npc.Hull + npc.Shield) / damage;
    }

    /// <summary>Whether what it and its neighbours do meanwhile leaves the ship half its health; slow ones barely reach it.</summary>
    private bool Outlasts(ShipEntity ship, ShipEntity npc, List<ShipEntity> npcs, double seconds)
    {
        var place = npc.PositionAt(_now);
        var hurt = 0.0;
        foreach (var other in npcs)
        {
            var near = other == npc ? 1.0 : other.Stats.Aggressive && Vector2.Distance(place, other.PositionAt(_now)) < 80 ? 0.5 : 0;
            if (near == 0) continue;
            var reach = other.Stats.Speed < ship.Stats.Speed * 0.8f ? 0.4 : 1.0;
            hurt += near * reach * (other.Stats.LaserDamageMin + other.Stats.LaserDamageMax) / 2.0 * other.Stats.HitChance;
        }
        return hurt * seconds < 0.5 * (ship.Hull + ship.Shield);
    }

    private void KeepDistance(ShipEntity ship, Vector2 at, ShipEntity target)
    {
        var place = target.PositionAt(_now);
        var away = at - place;
        var distance = away.Length();
        var keep = ship.Stats.LaserRange * KeepAt;
        if (Math.Abs(distance - keep) < 2f) return;
        var direction = distance < 0.1f ? Vector2.UnitX : away / distance;
        var goal = place + direction * keep;
        if (!_map.Definition.Contains(goal)) // along the edge instead of out into the radiation
            goal = _map.Definition.Clamp(place + new Vector2(-direction.Y, direction.X) * keep);
        _map.MoveTo(ship, goal, _now);
    }

    // ---- Mining ----

    private void Mine(ShipEntity ship, Vector2 at, float health, List<ShipEntity> attackers)
    {
        if (_hangar.CargoRoom <= 0)
        {
            _selling = true;
            _result.Trips++;
            Leave(ship, at);
            return;
        }
        var npcs = _map.AliveShips.Where(npc => !npc.IsPlayerSide).ToList();
        if (_map.Find(ship.TargetId) is { IsDead: false } fought)
        {
            KeepDistance(ship, at, fought);
            return;
        }
        if (attackers.MinBy(npc => Vector2.Distance(at, npc.PositionAt(_now))) is { } attacker
            && Outlasts(ship, attacker, npcs, KillSeconds(ship, attacker)))
        {
            _map.SelectTarget(ship, attacker.Id, _now);
            _map.SetAttacking(ship, true, _now);
            return;
        }
        if (ship.MineOreId != 0) return;
        if (attackers.Count == 0 && health < ReadyAbove) return;

        var cycle = MiningMath.CycleMs(_hangar) / 1000.0;
        Ore? best = null;
        var bestScore = 0.0;
        foreach (var ore in _map.Ores)
        {
            var price = MaterialCatalog.Get(ore.Type).SellPrice;
            if (price == 0) continue;
            var guard = npcs.Where(npc => npc.Stats.Aggressive && Vector2.Distance(npc.PositionAt(_now), ore.Position) < npc.Stats.AggroRadius)
                .MaxBy(npc => npc.Stats.LaserDamageMax);
            if (guard is not null && !Outlasts(ship, guard, npcs, KillSeconds(ship, guard))) continue;
            var units = Math.Min(ore.Amount, _hangar.CargoRoom);
            var fly = Math.Max(0, Vector2.Distance(at, ore.Position) - MiningMath.Range) / ship.Stats.Speed;
            var score = units * price / (fly + 1 + Math.Ceiling(units / MiningMath.Yield(_hangar, ore.Type)) * cycle);
            if (score <= bestScore) continue;
            (best, bestScore) = (ore, score);
        }
        if (best is null) return;
        var offset = at - best.Position;
        if (offset.Length() > MiningMath.Range * 0.8f)
            _map.MoveTo(ship, best.Position + Vector2.Normalize(offset) * MiningMath.Range * 0.75f, _now);
        _map.CollectOre(ship, best.Id, _now);
    }

    // ---- Off the map ----

    /// <summary>Flies to the station on this map or, fleeing, to the nearest tower (it warps away from anywhere to sell), and is gone for the time selling or repairing takes.</summary>
    private void Leave(ShipEntity ship, Vector2 at)
    {
        var definition = _map.Definition;
        var here = definition is { HasStation: true, Owner: Faction.Helion };
        var goal = here ? definition.StationPosition : _fleeing ? definition.Towers.MinBy(tower => Vector2.Distance(at, tower.Position))!.Position : at;
        if (Vector2.Distance(at, goal) > (here ? WorldConfig.StationRadius : WorldConfig.ShelterRadius) * 0.8f)
        {
            if (!ship.Move.IsMovingAt(_now) || Vector2.Distance(ship.Move.To, goal) > 1f) _map.MoveTo(ship, goal, _now);
            return;
        }
        var away = SellSeconds;
        if (_fleeing)
        {
            var missing = 1.0 - (double)ship.Hull / ship.Stats.MaxHull;
            away = Math.Max(CombatMath.ShieldRegenDelayMs / 1000.0 + 1 / CombatMath.ShieldRegenPerSecond,
                CombatMath.HullRegenDelayMs / 1000.0 + missing / CombatMath.HullRegenPerSecond);
        }
        _backAt = goal;
        if (_selling)
        {
            Sell();
            if (!here)
            {
                var home = Travel.Route(definition.Id, at, ship.Stats.Speed, null);
                var back = Travel.Route(home.Map, home.At, ship.Stats.Speed, definition.Id);
                away += home.Seconds + back.Seconds;
                _backAt = back.At;
            }
        }
        _map.RemovePlayerShip(ship);
        Gone(away);
    }

    private void Died(ShipEntity ship)
    {
        _result.Deaths++;
        _result.Losses += _netLoss.Credits;
        _result.LossesEter += _netLoss.Eter;
        CountAmmo(); // the hold's contents are gone
        _map.RemovePlayerShip(ship);
        _hangar = Outfit();
        var home = MapCatalog.Get(MapCatalog.RespawnMapFor(Faction.Helion, _map.Definition.Id));
        var back = home.Id == _map.Definition.Id
            ? (Seconds: 0, Map: home.Id, At: home.StationPosition)
            : Travel.Route(home.Id, home.StationPosition, ship.Stats.Speed, _map.Definition.Id);
        _backAt = back.At;
        Gone(WorldConfig.PlayerRespawnDelayMs / 1000.0 + RebuySeconds + back.Seconds);
    }

    private void Gone(double seconds)
    {
        _ship = null;
        _fleeing = _selling = false;
        _backMs = _now + (long)(seconds * 1000);
    }

    /// <summary>Sells what is in the hold.</summary>
    public void Sell()
    {
        foreach (var (type, count) in _hangar.Materials)
        {
            var stats = MaterialCatalog.Get(type);
            if (_learns) QuestRules.Progress(_template.Quests, QuestGoal.SellMaterials, (int)type, count);
            if (stats.Use != MaterialUse.None) _result.Loot += (double)count * stats.SellPrice;
            else
            {
                _result.Ore += (double)count * stats.SellPrice;
                _result.Units += count;
            }
        }
        _hangar.Materials.Clear();
    }

    /// <summary>Counts what was fired since the last time and fills the hold up again.</summary>
    private void CountAmmo()
    {
        _result.Ammo += (_template.AmmoCount(_ammo) - _hangar.AmmoCount(_ammo)) * (double)AmmoCatalog.Get(_ammo).PricePerRound;
        _hangar.Ammo[_ammo] = _template.AmmoCount(_ammo);
    }
}
