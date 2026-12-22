using System.Linq;
using Godot;
using SpaceMMO.Client.Combat;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;
using GameVector = System.Numerics.Vector2;

namespace SpaceMMO.Client.Dev;

/// <summary>
/// Test helper: with <c>--autopilot</c> on the command line, hunts NPCs (the weak ones first): locks onto the
/// nearest, flies into laser range and fires until it dies. With nothing to hunt it flies to random points
/// around itself. Gives a
/// second client something to watch and exercises combat end to end.
/// <para>
/// With <c>--autopilot=jump</c> it travels instead: flies to a gate of the current map and jumps, taking the
/// frontier's gates in turn, so it visits every map (and changes server where a map lives on another one).
/// </para>
/// <para>
/// With <c>--autopilot=ore</c> it only picks up ore crystals (the nearest first) and, at the outpost's
/// station on 5-4, trades the ore it carries for energy.
/// </para>
/// <para>
/// With <c>--pointer-test</c> (debug) it adds <see cref="PointerTest"/>, which plays a held mouse press near the ship.
/// </para>
/// Does nothing otherwise.
/// </summary>
[GlobalClass]
public partial class Autopilot : Node
{
    private const double ThinkIntervalMs = 500;
    private const double RoamIntervalMs = 2000;
    private const float RoamRange = 120f;
    /// <summary>Re-approach when the target drifts beyond this share of laser range...</summary>
    private const float ApproachAbove = 0.85f;
    /// <summary>...and stop this share of laser range away from it.</summary>
    private const float ApproachTo = 0.6f;

    [Export] public EntityManager Entities { get; set; } = null!;
    [Export] public PlayerCombat Combat { get; set; } = null!;
    /// <summary>For trading ore at the outpost (<c>--autopilot=ore</c>).</summary>
    [Export] public SpaceMMO.Client.Economy.PlayerHangar Hangar { get; set; } = null!;

    /// <summary>After arriving on a map the traveller waits this long before heading for the next gate.</summary>
    private const double ArrivalPauseMs = 2000;

    private double _nextThinkLocalMs;
    private double _nextRoamLocalMs;
    private bool _travel;
    private bool _ore;
    private bool _mine;
    private int _collectingOre;
    private double _nextTradeLocalMs;
    private int _jumps;
    private double _travelFromLocalMs;

    public override void _Ready()
    {
        if (OS.IsDebugBuild() && (CommandLine.Has("pointer-test") || CommandLine.Value("pointer-test") is not null))
            AddChild(new PointerTest { Entities = Entities, Camera = Entities.Camera, StopTest = CommandLine.Value("pointer-test") == "stop",
                CircleRate = float.TryParse(CommandLine.Value("circle"), System.Globalization.CultureInfo.InvariantCulture, out var rate) ? rate : 1.5f,
                HitchMs = int.TryParse(CommandLine.Value("hitch"), out var hitch) ? hitch : 0,
                ClickPixels = int.TryParse(CommandLine.Value("click"), out var click) ? click : 0 });
        _travel = CommandLine.Value("autopilot") == "jump";
        _ore = CommandLine.Value("autopilot") == "ore";
        _mine = CommandLine.Value("autopilot") == "mine";
        var enabled = CommandLine.Has("autopilot") || _travel || _ore || _mine;
        SetProcess(enabled);
        if (!enabled) return;
        Combat.Rewarded += reward => GD.Print($"[Autopilot] Kill! +{reward.Xp} XP, +{reward.Credits} credits");
        NetworkClient.Instance.Joined += welcome =>
        {
            _travelFromLocalMs = NetworkClient.LocalNowMs + ArrivalPauseMs;
            GD.Print($"[Autopilot] Arrived on {NetworkClient.Instance.CurrentMap?.Name} (map {welcome.MapId}).");
        };
    }

    /// <summary>The loot box the ship was last sent to.</summary>
    private int _collecting;

    public override void _Process(double delta)
    {
        var net = NetworkClient.Instance;
        if (net.CurrentState != NetworkClient.State.InGame || Combat.IsDead || Entities.PlayerShip is not { } me) return;
        if (NetworkClient.LocalNowMs < _nextThinkLocalMs) return;
        _nextThinkLocalMs = NetworkClient.LocalNowMs + ThinkIntervalMs;

        if (_travel)
        {
            Travel(me);
            return;
        }
        if (_ore)
        {
            GatherOre(me);
            return;
        }
        if (_mine)
        {
            MineRocks(me);
            return;
        }

        // Between fights, pick up what the last kill left (the ship flies onto the box).
        if (Combat.Target is null && Entities.LootBoxes.FirstOrDefault() is { } loot)
        {
            if (_collecting != loot.LootId)
            {
                _collecting = loot.LootId;
                NetworkClient.Instance.Send(new CollectLootPacket(loot.LootId));
                Entities.PredictPlayerMove(loot.GamePosition);
                Space.LootBox.Claim(loot);
                GD.Print($"[Autopilot] Collecting loot {loot.LootId}");
            }
            return;
        }

        var target = Combat.Target ?? PickPrey(me);
        if (target is null)
        {
            Roam(me);
            return;
        }
        if (Combat.TargetId != target.EntityId)
        {
            Combat.Select(target.EntityId);
            GD.Print($"[Autopilot] Hunting {target.ShipName} ({target.EntityId})");
        }

        var range = me.Stats.LaserRange;
        var offset = target.GamePosition - me.GamePosition;
        var distance = offset.Length();
        if (distance > range * ApproachAbove)
        {
            var stop = target.GamePosition - offset / distance * range * ApproachTo;
            FlyTo(stop);
        }
        if (!Combat.Attacking) Combat.SetAttack(true);
    }

    /// <summary>
    /// Picks up the nearest crystal; on the outpost's map, once it carries crystals, flies to the outpost and
    /// trades them for energy there.
    /// </summary>
    private void GatherOre(ShipView me)
    {
        var carried = Hangar.State?.Materials.Where(pair => MaterialCatalog.Get(pair.Key).Pirate).Sum(pair => pair.Value) ?? 0;
        if (NetworkClient.Instance.CurrentMap is { Outpost: true } map && carried > 0)
        {
            if (!map.IsAtStation(me.GamePosition))
            {
                if (GameVector.Distance(me.Destination, map.StationPosition) > 1f) FlyTo(map.StationPosition);
                return;
            }
            if (NetworkClient.LocalNowMs < _nextTradeLocalMs) return;
            _nextTradeLocalMs = NetworkClient.LocalNowMs + 3000;
            GD.Print($"[Autopilot] Trading {carried} pirate materials for energy");
            Hangar.Send(SpaceMMO.Shared.Protocol.HangarActionType.SellMaterials, 0);
            return;
        }
        var nearest = Entities.Ores.Where(ore => !ore.Rock).OrderBy(ore => (ore.GamePosition - me.GamePosition).LengthSquared()).FirstOrDefault();
        if (nearest is null || (_collectingOre == nearest.OreId && GameVector.Distance(me.Destination, nearest.GamePosition) < 0.5f)) return;
        _collectingOre = nearest.OreId;
        NetworkClient.Instance.Send(new CollectOrePacket(nearest.OreId));
        Entities.PredictPlayerMove(nearest.GamePosition);
        Space.LootBox.Claim(nearest);
        GD.Print($"[Autopilot] Collecting ore {nearest.OreId} ({nearest.Ore})");
    }

    /// <summary>Mines the nearest asteroid until it is gone, then the next (<c>--autopilot=mine</c>; the ship needs a tool).</summary>
    private void MineRocks(ShipView me)
    {
        if (Space.MiningBeam.Own is not null || me.Destination != me.GamePosition && GameVector.Distance(me.Destination, me.GamePosition) > 0.5f) return;
        if (NetworkClient.LocalNowMs < _nextTradeLocalMs) return;
        _nextTradeLocalMs = NetworkClient.LocalNowMs + 2000;
        if (Entities.Ores.Where(ore => ore.Rock).MinBy(ore => GameVector.Distance(ore.GamePosition, me.GamePosition)) is not { } rock) return;
        GD.Print($"[Autopilot] Mining {rock.Ore} {rock.OreId} ({rock.OreAmount} units), hold {Hangar.State?.MaterialsHeld}");
        Entities.Mine(rock);
    }

    /// <summary>The nearest Ikarus, or the nearest NPC of any kind if there is none.</summary>
    private ShipView? PickPrey(ShipView me)
    {
        ShipView? best = null;
        var bestScore = float.MaxValue;
        foreach (var ship in Entities.Ships)
        {
            if (ship.Kind != EntityKind.Npc) continue;
            var score = GameVector.Distance(ship.GamePosition, me.GamePosition);
            if (ship.Type != ShipType.Ikarus) score += 100_000f; // only when no weak prey is left
            if (score >= bestScore) continue;
            best = ship;
            bestScore = score;
        }
        return best;
    }

    /// <summary>Flies to the next gate of the current map and jumps once there.</summary>
    private void Travel(ShipView me)
    {
        if (NetworkClient.LocalNowMs < _travelFromLocalMs || NetworkClient.Instance.CurrentMap is not { } map)
            return;
        var gates = map.Gates.Where(g => !g.ExitOnly).ToList(); // exits of one-way links lead nowhere
        if (gates.Count == 0) return;
        var gate = gates[_jumps % gates.Count];
        if (map.IsInGateRange(gate, me.GamePosition))
        {
            _jumps++;
            _travelFromLocalMs = NetworkClient.LocalNowMs + ArrivalPauseMs; // in case the jump is refused
            GD.Print($"[Autopilot] Jumping through gate {gate.Id} to {MapCatalog.Get(gate.TargetMapId).Name}.");
            NetworkClient.Instance.Send(new JumpPacket(gate.Id));
            return;
        }
        if (GameVector.Distance(me.Destination, gate.Position) > 1f) FlyTo(gate.Position);
    }

    private void Roam(ShipView me)
    {
        if (NetworkClient.LocalNowMs < _nextRoamLocalMs) return;
        _nextRoamLocalMs = NetworkClient.LocalNowMs + RoamIntervalMs;
        FlyTo(me.GamePosition + new GameVector((float)GD.RandRange(-RoamRange, RoamRange),
                                                       (float)GD.RandRange(-RoamRange, RoamRange)));
    }

    private void FlyTo(GameVector target)
    {
        target = (NetworkClient.Instance.CurrentMap ?? MapCatalog.Default).Clamp(target);
        NetworkClient.Instance.Send(new MoveToPacket(target.X, target.Y));
        Entities.PredictPlayerMove(target);
    }
}
