using System.Linq;
using Godot;
using SpaceMMO.Client.Combat;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;
using GameVector = System.Numerics.Vector2;

namespace SpaceMMO.Client.Dev;

/// <summary>
/// Test helper: with <c>--autopilot</c> on the command line, hunts NPCs (the weak ones first): locks onto the
/// nearest, flies into laser range and fires until it dies. With nothing to hunt it flies to random points
/// around itself. With a mine layer it lays its mines, the blast and the slowing kind in turn, whenever it can. Gives a
/// second client something to watch and exercises combat end to end.
/// <para>
/// With <c>--autopilot=jump</c> it travels instead: flies to a gate of the current map and jumps, taking the
/// frontier's gates in turn, so it visits every map (and changes server where a map lives on another one).
/// </para>
/// <para>
/// With <c>--autopilot=teleport</c> it hunts as above and uses the teleporter (if fitted) whenever it is ready.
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

    /// <summary>After arriving on a map the traveller waits this long before heading for the next gate.</summary>
    private const double ArrivalPauseMs = 2000;

    private double _nextThinkLocalMs;
    private double _nextRoamLocalMs;
    private bool _travel;
    private bool _teleport;
    private int _jumps;
    private double _travelFromLocalMs;

    public override void _Ready()
    {
        _travel = CommandLine.Value("autopilot") == "jump";
        _teleport = CommandLine.Value("autopilot") == "teleport";
        var enabled = CommandLine.Has("autopilot") || _travel || _teleport;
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

        // Between fights, pick up what the last kill left (the ship flies onto the box).
        if (Combat.Target is null && Entities.LootBoxes.FirstOrDefault() is { } loot)
        {
            if (_collecting != loot.LootId)
            {
                _collecting = loot.LootId;
                NetworkClient.Instance.Send(new CollectLootPacket(loot.LootId));
                Entities.PredictPlayerMove(loot.GamePosition);
                GD.Print($"[Autopilot] Collecting loot {loot.LootId}");
            }
            return;
        }

        LayMine();
        if (_teleport) Teleport();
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

    private double _nextTeleportMs;

    /// <summary>
    /// Every <see cref="TeleportEveryMs"/>, once the teleporter is ready and not under way, uses it to go to another
    /// map of the pilot's faction (the server says so if it is not fitted).
    /// </summary>
    private void Teleport()
    {
        var launchers = Combat.Launchers;
        var now = NetworkClient.Instance.ServerNowMs;
        if (now < _nextTeleportMs || launchers.TeleportAtMs != 0 || now < launchers.TeleportReadyMs + 200) return;
        if (NetworkClient.Instance.CurrentMap is not { } here) return;
        _nextTeleportMs = now + TeleportEveryMs;
        var maps = MapCatalog.All.Where(m => m.Id / 10 == here.Id / 10 && m.Id != here.Id).ToList();
        if (maps.Count == 0) return;
        var to = maps[(int)(GD.Randi() % (uint)maps.Count)];
        GD.Print($"[Autopilot] Teleporting to {to.Name}");
        Combat.UseExtra(SpaceMMO.Shared.Economy.ItemType.Teleporter, to.Id);
    }

    private const double TeleportEveryMs = 15_000;

    private int _minesLaid;

    /// <summary>Lays a mine (the kinds in turn) when the mine layer has reloaded.</summary>
    private void LayMine()
    {
        var launchers = Combat.Launchers;
        if (launchers.MineReloadMs <= 0 || NetworkClient.Instance.ServerNowMs < launchers.MineReadyMs + 200) return;
        var mines = SpaceMMO.Shared.Economy.AmmoCatalog.Mines;
        Combat.LayMine(mines[_minesLaid++ % mines.Count]);
    }

    /// <summary>The nearest Drifter, or the nearest NPC of any kind if there is none.</summary>
    private ShipView? PickPrey(ShipView me)
    {
        ShipView? best = null;
        var bestScore = float.MaxValue;
        foreach (var ship in Entities.Ships)
        {
            if (ship.Kind != EntityKind.Npc) continue;
            var score = GameVector.Distance(ship.GamePosition, me.GamePosition);
            if (ship.Type != ShipType.Drifter) score += 100_000f; // only when no weak prey is left
            if (score >= bestScore) continue;
            best = ship;
            bestScore = score;
        }
        return best;
    }

    /// <summary>Flies to the next gate of the current map and jumps once there.</summary>
    private void Travel(ShipView me)
    {
        if (NetworkClient.LocalNowMs < _travelFromLocalMs || NetworkClient.Instance.CurrentMap is not { } map
            || map.Gates.Count == 0)
            return;
        var gate = map.Gates[_jumps % map.Gates.Count];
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
        target = WorldConfig.ClampToMap(target);
        NetworkClient.Instance.Send(new MoveToPacket(target.X, target.Y));
        Entities.PredictPlayerMove(target);
    }
}
