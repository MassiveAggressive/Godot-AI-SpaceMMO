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
/// around itself. With a mine layer it lays its mines, the blast and the slowing kind in turn, whenever it can. Gives a
/// second client something to watch and exercises combat end to end.
/// <para>
/// With <c>--autopilot=jump</c> it travels instead: flies to a gate of the current map and jumps, taking the
/// frontier's gates in turn, so it visits every map (and changes server where a map lives on another one).
/// </para>
/// <para>
/// With <c>--autopilot=teleport</c> it hunts as above and uses the teleporter (if fitted) whenever it is ready.
/// </para>
/// <para>
/// With <c>--autopilot=ore</c> it only picks up ore crystals (the nearest first, on 5-3) and, at the outpost's
/// station on 5-2, trades the ore it carries for energy.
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
    /// <summary>Marks where the ship is sent, as for a click (optional).</summary>
    [Export] public MoveGuide? Guide { get; set; }

    /// <summary>After arriving on a map the traveller waits this long before heading for the next gate.</summary>
    private const double ArrivalPauseMs = 2000;

    private double _nextThinkLocalMs;
    private double _nextRoamLocalMs;
    private bool _travel;
    private bool _teleport;
    private bool _ore;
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
        _teleport = CommandLine.Value("autopilot") == "teleport";
        _ore = CommandLine.Value("autopilot") == "ore";
        var enabled = CommandLine.Has("autopilot") || _travel || _teleport || _ore;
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

        // Between fights, pick up what the last kill left (the ship flies onto the box).
        if (Combat.Target is null && Entities.LootBoxes.FirstOrDefault() is { } loot)
        {
            if (_collecting != loot.LootId)
            {
                _collecting = loot.LootId;
                NetworkClient.Instance.Send(new CollectLootPacket(loot.LootId));
                Entities.PredictPlayerMove(loot.GamePosition);
                Guide?.Mark(loot.GamePosition);
                Space.LootBox.Claim(loot);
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
                if (GameVector.Distance(me.Destination, WorldConfig.StationPosition) > 1f) FlyTo(WorldConfig.StationPosition);
                return;
            }
            if (NetworkClient.LocalNowMs < _nextTradeLocalMs) return;
            _nextTradeLocalMs = NetworkClient.LocalNowMs + 3000;
            GD.Print($"[Autopilot] Trading {carried} pirate materials for energy");
            Hangar.Send(SpaceMMO.Shared.Protocol.HangarActionType.SellMaterials, 0);
            return;
        }
        var nearest = Entities.Ores.OrderBy(ore => (ore.GamePosition - me.GamePosition).LengthSquared()).FirstOrDefault();
        if (nearest is null || (_collectingOre == nearest.OreId && GameVector.Distance(me.Destination, nearest.GamePosition) < 0.5f)) return;
        _collectingOre = nearest.OreId;
        NetworkClient.Instance.Send(new CollectOrePacket(nearest.OreId));
        Entities.PredictPlayerMove(nearest.GamePosition);
        Space.LootBox.Claim(nearest);
        GD.Print($"[Autopilot] Collecting ore {nearest.OreId} ({nearest.Ore})");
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
        target = WorldConfig.ClampToMap(target);
        NetworkClient.Instance.Send(new MoveToPacket(target.X, target.Y));
        Entities.PredictPlayerMove(target);
        Guide?.Mark(target);
    }
}
