using Godot;
using SpaceMMO.Client.Combat;
using SpaceMMO.Client.Dev;
using SpaceMMO.Client.Economy;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Social;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;
using GameVector = System.Numerics.Vector2;

namespace SpaceMMO.Client.UI;

/// <summary>
/// In-game HUD: the locked target with an attack button; the <see cref="QuickBar"/> at the bottom (keys 1-9, 0);
/// the jump button (next to a gate); invitations; the death notice, reward pop-ups and short notices (the server's
/// too).
/// <para>
/// Everything else is a <see cref="HudWindow"/>, opened from the <see cref="WindowBar"/> in the top left corner or
/// with its key: hangar (H), shop (B), chat (C), social (O), map (M), ship (G), pilot (P) and settings (F10); the
/// ship's hull and shield and the pilot's name, level and credits are in the small "Gemi" and "Pilot" windows. The
/// last button of the bar logs out. The buttons do what the keyboard shortcuts (also Space, Esc, J, Enter, 1-0) do,
/// so touch screens need no keys.
/// </para>
/// The root ignores the mouse, so clicks outside the panels reach the space view.
/// </summary>
[GlobalClass]
public partial class Hud : Control
{
    private const float RewardShowSeconds = 2.5f;
    private const float NoticeShowSeconds = 3f;
    /// <summary>The jump button waits this long after a press (the server answers with a new map or a notice).</summary>
    private const double JumpRetryMs = 1200;

    [Signal] public delegate void LogoutRequestedEventHandler();

    [Export] public PlayerCombat Combat { get; set; } = null!;
    [Export] public EntityManager Entities { get; set; } = null!;
    [Export] public PlayerHangar Hangar { get; set; } = null!;

    [Export] public Control TargetPanel { get; set; } = null!;
    [Export] public Label TargetNameLabel { get; set; } = null!;
    [Export] public ProgressBar TargetHullBar { get; set; } = null!;
    [Export] public ProgressBar TargetShieldBar { get; set; } = null!;
    [Export] public Label TargetInfoLabel { get; set; } = null!;
    [Export] public Button AttackButton { get; set; } = null!;
    [Export] public Button ClearTargetButton { get; set; } = null!;

    [Export] public Label DeathLabel { get; set; } = null!;
    [Export] public Label RewardLabel { get; set; } = null!;
    [Export] public Label NoticeLabel { get; set; } = null!;

    [Export] public QuickBar QuickBar { get; set; } = null!;
    [Export] public Button JumpButton { get; set; } = null!;
    [Export] public PlayerSocial Social { get; set; } = null!;
    [Export] public InvitePanel Invites { get; set; } = null!;

    [Export] public WindowBar Bar { get; set; } = null!;
    /// <summary>Holds every window; shown only in game.</summary>
    [Export] public Control Windows { get; set; } = null!;
    [Export] public HangarWindow HangarWindow { get; set; } = null!;
    [Export] public ShopWindow ShopWindow { get; set; } = null!;
    [Export] public ChatPanel Chat { get; set; } = null!;
    [Export] public SocialWindow SocialWindow { get; set; } = null!;
    [Export] public MapWindow MapWindow { get; set; } = null!;
    [Export] public ShipStatsWindow ShipStatsWindow { get; set; } = null!;
    [Export] public PlayerStatsWindow PlayerStatsWindow { get; set; } = null!;
    [Export] public SettingsWindow SettingsWindow { get; set; } = null!;

    private float _rewardTimeLeft;
    private float _noticeTimeLeft;
    private double _jumpAllowedAtMs;
    /// <summary>Debug builds with <c>--open-hangar[=tab]</c> open the window once in game (screenshot tests).</summary>
    private int _openHangarTab = -1;
    /// <summary>Debug builds with <c>--open-shop[=tab]</c> open the shop once in game (screenshot tests).</summary>
    private int _openShopTab = -1;
    /// <summary>Debug builds with <c>--open-stats</c> open the ship and pilot windows once in game (screenshot tests).</summary>
    private bool _openStats;
    /// <summary>Debug builds with <c>--open-social[=tab]</c> open the social window once in game (screenshot tests).</summary>
    private int _openSocialTab = -1;
    /// <summary>Debug builds with <c>--open-settings</c> open the settings window once in game (screenshot tests).</summary>
    private bool _openSettings;
    /// <summary>Debug builds with <c>--open-quickbar</c> open the quick bar's palette once in game (screenshot tests).</summary>
    private bool _openQuickBar;

    public override void _Ready()
    {
        AttackButton.Pressed += OnAttackPressed;
        ClearTargetButton.Pressed += OnClearTargetPressed;
        JumpButton.Pressed += Jump;
        NetworkClient.Instance.Noticed += ShowNotice;
        Combat.Rewarded += OnRewarded;
        Hangar.Refused += OnHangarRefused;
        Hangar.AmmoRanOut += OnAmmoRanOut;
        Theme = UiStyle.CreateTheme();
        HangarWindow.Setup(Hangar, IsDocked);
        ShopWindow.Setup(Hangar, IsDocked);
        MapWindow.Minimap.Setup(Entities, Combat);
        Chat.Setup(Social);
        SocialWindow.Setup(Social, Chat);
        QuickBar.Setup(Hangar, Combat, ShowNotice);
        ShipStatsWindow.Setup(Entities, Hangar);
        PlayerStatsWindow.Setup(Combat, Hangar);
        Invites.Setup(Social);
        Bar.Setup(HangarWindow, ShopWindow, Chat, SocialWindow, MapWindow, ShipStatsWindow, PlayerStatsWindow,
            SettingsWindow);
        Bar.AddAction("Logout", "Çıkış Yap", OnLogoutPressed);
        RewardLabel.Visible = false;
        DeathLabel.Visible = false;
        NoticeLabel.Visible = false;

        if (OS.IsDebugBuild() && (CommandLine.Has("open-hangar") || CommandLine.Value("open-hangar") is not null))
            _openHangarTab = int.TryParse(CommandLine.Value("open-hangar"), out var tab) ? tab : 0;
        if (OS.IsDebugBuild() && (CommandLine.Has("open-shop") || CommandLine.Value("open-shop") is not null))
            _openShopTab = int.TryParse(CommandLine.Value("open-shop"), out var shopTab) ? shopTab : 0;
        _openStats = OS.IsDebugBuild() && CommandLine.Has("open-stats");
        if (OS.IsDebugBuild() && (CommandLine.Has("open-social") || CommandLine.Value("open-social") is not null))
            _openSocialTab = int.TryParse(CommandLine.Value("open-social"), out var socialTab) ? socialTab : 0;
        _openSettings = OS.IsDebugBuild() && CommandLine.Has("open-settings");
        _openQuickBar = OS.IsDebugBuild() && CommandLine.Has("open-quickbar");
    }

    public override void _ExitTree()
    {
        Combat.Rewarded -= OnRewarded;
        Hangar.Refused -= OnHangarRefused;
        Hangar.AmmoRanOut -= OnAmmoRanOut;
        NetworkClient.Instance.Noticed -= ShowNotice;
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (!IsVisibleInTree() || @event is not InputEventKey { Pressed: true, Echo: false } key) return;
        switch (key.Keycode)
        {
            case Key.H:
                HangarWindow.Toggle();
                break;
            case Key.B:
                ShopWindow.Toggle();
                break;
            case Key.J:
                Jump();
                break;
            case Key.O:
                SocialWindow.Toggle();
                break;
            case Key.M:
                MapWindow.Toggle();
                break;
            case Key.C:
                Chat.Toggle();
                break;
            case Key.G:
                ShipStatsWindow.Toggle();
                break;
            case Key.P:
                PlayerStatsWindow.Toggle();
                break;
            case Key.F10:
                SettingsWindow.Toggle();
                break;
            case >= Key.Key1 and <= Key.Key9:
                QuickBar.Activate((int)(key.Keycode - Key.Key1));
                break;
            case Key.Key0:
                QuickBar.Activate(9);
                break;
            default:
                return;
        }
        GetViewport().SetInputAsHandled();
    }

    public override void _Process(double delta)
    {
        var inGame = NetworkClient.Instance.CurrentState == NetworkClient.State.InGame;
        UpdateTarget(inGame);
        UpdateDeath(inGame);
        UpdateWindows(inGame);
        UpdateJump(inGame);

        if (_noticeTimeLeft > 0f)
        {
            _noticeTimeLeft -= (float)delta;
            NoticeLabel.Visible = _noticeTimeLeft > 0f;
        }

        if (_rewardTimeLeft > 0f)
        {
            _rewardTimeLeft -= (float)delta;
            RewardLabel.Visible = _rewardTimeLeft > 0f;
            RewardLabel.Modulate = RewardLabel.Modulate with { A = Mathf.Clamp(_rewardTimeLeft / 0.5f, 0f, 1f) };
        }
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
        var where = NetworkClient.Instance.CurrentMap is { HasStation: false } ? "ana haritanda " : "";
        DeathLabel.Text = $"Gemin yok edildi\n{Mathf.CeilToInt(seconds)} sn içinde {where}yeniden doğacaksın";
    }

    /// <summary>The window bar and the windows show only in game; debug flags open some once the ship is there.</summary>
    private void UpdateWindows(bool inGame)
    {
        QuickBar.Visible = inGame && Hangar.State is not null;
        Bar.Visible = inGame;
        Windows.Visible = inGame;
        if (!inGame || Entities.PlayerShip is null || Hangar.State is null) return;
        if (_openSocialTab >= 0)
        {
            SocialWindow.OpenTab(_openSocialTab);
            _openSocialTab = -1;
        }
        if (_openHangarTab >= 0)
        {
            HangarWindow.OpenTab(_openHangarTab);
            if (CommandLine.Has("maximize")) HangarWindow.ToggleMaximized();
            _openHangarTab = -1;
        }
        if (_openShopTab >= 0)
        {
            ShopWindow.OpenTab(_openShopTab);
            if (CommandLine.Has("maximize")) ShopWindow.ToggleMaximized();
            _openShopTab = -1;
        }
        if (_openStats)
        {
            ShipStatsWindow.Open();
            PlayerStatsWindow.Open();
            _openStats = false;
        }
        if (_openQuickBar)
        {
            if (!QuickBar.PaletteOpen) QuickBar.TogglePalette();
            _openQuickBar = false;
        }
        if (_openSettings)
        {
            SettingsWindow.Open();
            _openSettings = false;
        }
    }

    /// <summary>At the station, where the hangar and the shop take changes (the server checks it too).</summary>
    private bool IsDocked() =>
        NetworkClient.Instance.CurrentState == NetworkClient.State.InGame && !Combat.IsDead && Hangar.State is not null
        && Entities.PlayerShip is { } me && NetworkClient.Instance.CurrentMap?.IsAtStation(me.GamePosition) == true;

    /// <summary>The gate the player's ship is next to, if any (the jump button shows only then).</summary>
    private GateDefinition? GateInRange(bool inGame) =>
        inGame && !Combat.IsDead && Entities.PlayerShip is { } me
            ? NetworkClient.Instance.CurrentMap?.GateInRange(me.GamePosition)
            : null;

    private void UpdateJump(bool inGame)
    {
        var gate = GateInRange(inGame);
        JumpButton.Visible = gate is not null;
        if (gate is null) return;
        JumpButton.Text = $"Atla: {MapCatalog.Get(gate.TargetMapId).Name} (J)";
        JumpButton.Disabled = NetworkClient.LocalNowMs < _jumpAllowedAtMs;
    }

    private void Jump()
    {
        if (GateInRange(NetworkClient.Instance.CurrentState == NetworkClient.State.InGame) is not { } gate)
        {
            ShowNotice("Atlamak için bir kapıya yaklaş.");
            return;
        }
        if (NetworkClient.LocalNowMs < _jumpAllowedAtMs) return;
        _jumpAllowedAtMs = NetworkClient.LocalNowMs + JumpRetryMs;
        NetworkClient.Instance.Send(new JumpPacket(gate.Id));
        GD.Print($"[Hud] Jumping through gate {gate.Id} to {MapCatalog.Get(gate.TargetMapId).Name}.");
    }

    private void OnHangarRefused(string message)
    {
        if (!HangarWindow.Visible && !ShopWindow.Visible) ShowNotice(message); // an open window shows it itself
    }

    private void OnAmmoRanOut(AmmoType type) =>
        ShowNotice($"{AmmoCatalog.Get(type).Name} cephane bitti, standart cephaneye geçildi.");

    private void ShowNotice(string text)
    {
        NoticeLabel.Text = text;
        NoticeLabel.Visible = true;
        _noticeTimeLeft = NoticeShowSeconds;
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
