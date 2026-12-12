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
/// around itself. Gives a second client something to watch and exercises combat end to end. Does nothing otherwise.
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

    private double _nextThinkLocalMs;
    private double _nextRoamLocalMs;

    public override void _Ready()
    {
        var enabled = CommandLine.Has("autopilot");
        SetProcess(enabled);
        if (enabled) Combat.Rewarded += reward => GD.Print($"[Autopilot] Kill! +{reward.Xp} XP, +{reward.Credits} credits");
    }

    public override void _Process(double delta)
    {
        var net = NetworkClient.Instance;
        if (net.CurrentState != NetworkClient.State.InGame || Combat.IsDead || Entities.PlayerShip is not { } me) return;
        if (NetworkClient.LocalNowMs < _nextThinkLocalMs) return;
        _nextThinkLocalMs = NetworkClient.LocalNowMs + ThinkIntervalMs;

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
