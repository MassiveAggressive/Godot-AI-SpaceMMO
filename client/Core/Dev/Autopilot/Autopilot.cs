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
/// With <c>--autopilot=jump</c> it travels instead: warps to every planet of the star system (the towers in turn), then from
/// the outermost one through the portal to the next system, so it changes server where a map lives on another one. With
/// <c>--autopilot=portal</c> it goes straight to the portal each time.
/// </para>
/// <para>
/// With <c>--autopilot=rockets</c> it hunts with its rockets alone (the ship needs a launcher), its lasers quiet.
/// With <c>--autopilot=weapons</c> it hunts with a single laser turned on by itself, as a weapon slot of the quick bar does.
/// </para>
/// <para>
/// With <c>--autopilot=ore</c> it mines (as <c>--autopilot=mine</c>; the ship needs a tool) and, at the outpost's
/// station on 5-4, trades the ore it carries for energy.
/// </para>
/// <para>
/// With <c>--pointer-test</c> (debug) it adds <see cref="PointerTest"/>, which plays a held mouse press near the ship;
/// with <c>--window-test</c> <see cref="WindowTest"/>, which tries out the HUD's windows.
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

    /// <summary>After arriving on a map the traveller waits this long before setting off again.</summary>
    private const double ArrivalPauseMs = 2000;

    private double _nextThinkLocalMs;
    private double _nextRoamLocalMs;
    private bool _travel;
    /// <summary>Travels from portal to portal, without a tour of each system.</summary>
    private bool _portals;
    /// <summary>The planets of the current system the traveller has been to.</summary>
    private readonly System.Collections.Generic.HashSet<int> _visited = [];
    private bool _ore;
    private bool _mine;
    private bool _rockets;
    /// <summary>Fires a single laser (<c>--autopilot=weapons</c>), the others stay silent.</summary>
    private bool _weapons;
    private double _nextTradeLocalMs;
    private int _jumps;
    private double _travelFromLocalMs;

    public override void _Ready()
    {
        if (OS.IsDebugBuild() && (CommandLine.Has("pointer-test") || CommandLine.Value("pointer-test") is not null))
            AddChild(new PointerTest { Entities = Entities, Camera = Entities.Camera, StopTest = CommandLine.Value("pointer-test") == "stop",
                CircleRate = float.TryParse(CommandLine.Value("circle"), System.Globalization.CultureInfo.InvariantCulture, out var rate) ? rate : 1.5f,
                HitchMs = int.TryParse(CommandLine.Value("hitch"), out var hitch) ? hitch : 0,
                ClickPixels = int.TryParse(CommandLine.Value("click"), out var click) ? click : 0,
                HoldSeconds = double.TryParse(CommandLine.Value("hold"), System.Globalization.CultureInfo.InvariantCulture, out var hold) ? hold : 0 });
        if (OS.IsDebugBuild() && double.TryParse(CommandLine.Value("frame-probe"), System.Globalization.CultureInfo.InvariantCulture, out var seconds))
            AddChild(new FrameProbe { Entities = Entities, Seconds = seconds });
        if (OS.IsDebugBuild() && (CommandLine.Has("window-test") || CommandLine.Value("window-test") is not null)) AddChild(new WindowTest());
        _portals = CommandLine.Value("autopilot") == "portal";
        _travel = _portals || CommandLine.Value("autopilot") == "jump";
        _ore = CommandLine.Value("autopilot") == "ore";
        _mine = CommandLine.Value("autopilot") == "mine";
        _rockets = CommandLine.Value("autopilot") == "rockets";
        _weapons = CommandLine.Value("autopilot") == "weapons";
        var enabled = CommandLine.Has("autopilot") || _rockets || _weapons || _travel || _ore || _mine;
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
            MineOre(me);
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
        if (_rockets) Combat.SetRocketAttack(true);
        else if (_weapons)
        {
            if (Combat.Fighting || Hangar.State is not { } state || LoadoutMath.ShipLasers(state).FirstOrDefault() is not { } laser) return;
            Combat.SetWeapons([laser.Id], true);
            GD.Print($"[Autopilot] Firing only weapon {laser.Id} ({laser.Type})");
        }
        else if (!Combat.Attacking) Combat.SetAttack(true);
    }

    /// <summary>
    /// Mines the nearest crystal; on the outpost's map, once it carries crystals, flies to the outpost and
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
        MineOre(me);
    }

    /// <summary>Mines the nearest ore, small or large, until it is gone, then the next (<c>--autopilot=mine</c>; the ship needs a tool).</summary>
    private void MineOre(ShipView me)
    {
        if (Combat.Ore is not { } rock)
        {
            if (Entities.Ores.MinBy(ore => GameVector.Distance(ore.GamePosition, me.GamePosition)) is not { } nearest) return;
            rock = nearest;
            GD.Print($"[Autopilot] Mining {rock.Ore} {rock.OreId} ({rock.OreAmount} units), hold {Hangar.State?.MaterialsHeld}");
            Combat.SelectOre(rock.OreId);
        }
        var offset = rock.GamePosition - me.GamePosition;
        if (offset.Length() > MiningMath.Range * ApproachAbove)
            FlyTo(rock.GamePosition - GameVector.Normalize(offset) * MiningMath.Range * ApproachTo);
        if (!Combat.Mining) Combat.SetMining(true);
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

    /// <summary>Warps to the next planet it has not been to; once through with the system, flies to its portal and passes.</summary>
    private void Travel(ShipView me)
    {
        if (NetworkClient.LocalNowMs < _travelFromLocalMs || NetworkClient.Instance.CurrentMap is not { } map
            || NetworkClient.Instance.Warp.Phase != WarpPhase.None) return;
        var planets = WarpRules.Planets(map.Id);
        if (!planets.Any(planet => _visited.Contains(planet.Id))) _visited.Clear(); // another system
        _visited.Add(map.Id);
        var next = _portals ? null : planets.FirstOrDefault(planet => !_visited.Contains(planet.Id));
        if (next is null && map.Portal is null) next = planets.First(planet => planet.Portal is not null);
        if (next is not null)
        {
            _travelFromLocalMs = NetworkClient.LocalNowMs + ArrivalPauseMs; // in case the warp is refused
            var tower = next.Towers[_jumps++ % 2];
            GD.Print($"[Autopilot] Warping to {next.Name}, {tower.Side}.");
            NetworkClient.Instance.Send(new WarpPacket(next.Id, tower.Side));
            return;
        }
        var portal = map.Portal!;
        if (!map.IsAtPortal(me.GamePosition))
        {
            if (GameVector.Distance(me.Destination, portal.Position) > 1f) FlyTo(portal.Position);
            return;
        }
        var exit = portal.Exits[_jumps++ % portal.Exits.Count];
        _travelFromLocalMs = NetworkClient.LocalNowMs + ArrivalPauseMs;
        _visited.Clear();
        GD.Print($"[Autopilot] Through the portal to {MapCatalog.Get(exit).Name}.");
        NetworkClient.Instance.Send(new JumpPacket(exit));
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
