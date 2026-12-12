using Godot;
using SpaceMMO.Client.Combat;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Protocol;
using GameVector = System.Numerics.Vector2;

namespace SpaceMMO.Client.UI;

/// <summary>
/// In-game HUD: the pilot's name and faction with a logout button; the player's hull, shield, XP and credits; the
/// locked target with an attack button; the death notice and reward pop-ups. The buttons do what the keyboard shortcuts do, so touch screens need no keys.
/// The root ignores the mouse, so clicks outside the panels reach the space view.
/// </summary>
[GlobalClass]
public partial class Hud : Control
{
    private const float RewardShowSeconds = 2.5f;

    [Signal] public delegate void LogoutRequestedEventHandler();

    [Export] public PlayerCombat Combat { get; set; } = null!;
    [Export] public EntityManager Entities { get; set; } = null!;

    [Export] public Control PilotPanel { get; set; } = null!;
    [Export] public Label PilotLabel { get; set; } = null!;
    [Export] public Button LogoutButton { get; set; } = null!;

    [Export] public Control PlayerPanel { get; set; } = null!;
    [Export] public ProgressBar PlayerHullBar { get; set; } = null!;
    [Export] public Label PlayerHullText { get; set; } = null!;
    [Export] public ProgressBar PlayerShieldBar { get; set; } = null!;
    [Export] public Label PlayerShieldText { get; set; } = null!;
    [Export] public Label PlayerStatsLabel { get; set; } = null!;

    [Export] public Control TargetPanel { get; set; } = null!;
    [Export] public Label TargetNameLabel { get; set; } = null!;
    [Export] public ProgressBar TargetHullBar { get; set; } = null!;
    [Export] public ProgressBar TargetShieldBar { get; set; } = null!;
    [Export] public Label TargetInfoLabel { get; set; } = null!;
    [Export] public Button AttackButton { get; set; } = null!;
    [Export] public Button ClearTargetButton { get; set; } = null!;

    [Export] public Label DeathLabel { get; set; } = null!;
    [Export] public Label RewardLabel { get; set; } = null!;

    private float _rewardTimeLeft;

    public override void _Ready()
    {
        AttackButton.Pressed += OnAttackPressed;
        ClearTargetButton.Pressed += OnClearTargetPressed;
        LogoutButton.Pressed += OnLogoutPressed;
        Combat.Rewarded += OnRewarded;
        RewardLabel.Visible = false;
        DeathLabel.Visible = false;
    }

    public override void _ExitTree() => Combat.Rewarded -= OnRewarded;

    public override void _Process(double delta)
    {
        var inGame = NetworkClient.Instance.CurrentState == NetworkClient.State.InGame;
        UpdatePilot();
        UpdatePlayer(inGame);
        UpdateTarget(inGame);
        UpdateDeath(inGame);

        if (_rewardTimeLeft > 0f)
        {
            _rewardTimeLeft -= (float)delta;
            RewardLabel.Visible = _rewardTimeLeft > 0f;
            RewardLabel.Modulate = RewardLabel.Modulate with { A = Mathf.Clamp(_rewardTimeLeft / 0.5f, 0f, 1f) };
        }
    }

    private void UpdatePilot()
    {
        var welcome = NetworkClient.Instance.Welcome;
        PilotLabel.Text = welcome is { } w ? $"{w.PilotName}\n{Factions.Name(w.Faction)}" : "";
    }

    private void UpdatePlayer(bool inGame)
    {
        PlayerPanel.Visible = inGame;
        if (!inGame) return;

        if (Entities.PlayerShip is { } me)
        {
            SetBar(PlayerHullBar, me.HullPoints, me.Stats.MaxHull);
            SetBar(PlayerShieldBar, me.ShieldPoints, me.Stats.MaxShield);
            PlayerHullText.Text = $"Gövde {me.HullPoints} / {me.Stats.MaxHull}";
            PlayerShieldText.Text = $"Kalkan {me.ShieldPoints} / {me.Stats.MaxShield}";
        }
        else
        {
            SetBar(PlayerHullBar, 0, 1);
            SetBar(PlayerShieldBar, 0, 1);
            PlayerHullText.Text = "Gövde 0";
            PlayerShieldText.Text = "Kalkan 0";
        }
        PlayerStatsLabel.Text = $"XP {Combat.Xp}    Kredi {Combat.Credits}";
    }

    private void UpdateTarget(bool inGame)
    {
        var target = inGame ? Combat.Target : null;
        TargetPanel.Visible = target is not null;
        if (target is null) return;

        TargetNameLabel.Text = target.Kind == EntityKind.Npc ? $"{target.ShipName}  (NPC)" : target.ShipName;
        SetBar(TargetHullBar, target.HullPoints, target.Stats.MaxHull);
        SetBar(TargetShieldBar, target.ShieldPoints, target.Stats.MaxShield);

        if (Entities.PlayerShip is { } me)
        {
            var distance = GameVector.Distance(me.GamePosition, target.GamePosition);
            var outOfRange = distance > me.Stats.LaserRange;
            TargetInfoLabel.Text = outOfRange
                ? $"Menzil dışı: {distance:F0} m (menzil {me.Stats.LaserRange:F0} m)"
                : $"Mesafe: {distance:F0} m";
            TargetInfoLabel.Modulate = outOfRange ? new Color(1f, 0.6f, 0.4f) : Colors.White;
        }
        else
            TargetInfoLabel.Text = "";

        AttackButton.Text = Combat.Attacking ? "Ateşi Kes (Space)" : "Saldır (Space)";
        AttackButton.Disabled = Combat.IsDead;
    }

    private void UpdateDeath(bool inGame)
    {
        DeathLabel.Visible = inGame && Combat.IsDead;
        if (!DeathLabel.Visible) return;
        var seconds = Mathf.Max(0.0, (Combat.RespawnAtLocalMs - NetworkClient.LocalNowMs) / 1000.0);
        DeathLabel.Text = $"Gemin yok edildi\n{Mathf.CeilToInt(seconds)} sn içinde yeniden doğacaksın";
    }

    private void OnRewarded(RewardPacket reward)
    {
        RewardLabel.Text = $"+{reward.Xp} XP   +{reward.Credits} Kredi";
        RewardLabel.Modulate = Colors.White;
        RewardLabel.Visible = true;
        _rewardTimeLeft = RewardShowSeconds;
    }

    private void OnLogoutPressed() => EmitSignal(SignalName.LogoutRequested);

    private void OnAttackPressed() => Combat.ToggleAttack();

    private void OnClearTargetPressed() => Combat.ClearTarget();

    private static void SetBar(ProgressBar bar, int value, int max)
    {
        bar.MaxValue = Mathf.Max(max, 1);
        bar.Value = value;
    }
}
