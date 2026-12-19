using Godot;
using SpaceMMO.Client.Combat;
using SpaceMMO.Client.Economy;
using SpaceMMO.Client.Net;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The "Pilot" panel (P), small and open by default: the pilot's name in the title, then experience, level
/// (<see cref="PilotLevels"/>), credits, Eter and energy, each after a small icon whose tooltip says what it is.
/// </summary>
[GlobalClass]
public partial class PlayerStatsWindow : HudWindow
{
    private const double RefreshSeconds = 0.3;

    private PlayerCombat _combat = null!;
    private PlayerHangar _hangar = null!;
    private double _untilRefresh;

    private Label _xp = null!;
    private Label _level = null!;
    private Label _credits = null!;
    private Label _eter = null!;
    private Label _energy = null!;

    public override void _Ready()
    {
        base._Ready();
        var grid = UiKit.IconGrid(1);
        Frame.GetNode<Control>("Body").AddChild(grid);
        _xp = UiKit.AddIconStat(grid, "Star", UiStyle.Amber, "Tecrübe puanı (XP)");
        _level = UiKit.AddIconStat(grid, "Rank", UiStyle.Amber, "Seviye");
        _credits = UiKit.AddIconStat(grid, "Credits", UiStyle.Amber, "Kredi");
        _eter = UiKit.AddIconStat(grid, "Eter", new Color(0.75f, 0.6f, 1f), "Eter: 4-1 ve ötesindeki yaratıklardan düşer, özel ekipman alır");
        _energy = UiKit.AddIconStat(grid, "Power", MaterialsWindow.EnergyColor, "Enerji: korsan hammaddeleri 5-2'deki karakolun ticaret noktasında satılınca verilir");
    }

    public void Setup(PlayerCombat combat, PlayerHangar hangar)
    {
        _combat = combat;
        _hangar = hangar;
    }

    protected override void OnOpened()
    {
        _untilRefresh = 0;
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _untilRefresh -= delta;
        if (_untilRefresh > 0) return;
        _untilRefresh = RefreshSeconds;
        Refresh();
    }

    private void Refresh()
    {
        if (_combat is null) return;
        if (NetworkClient.Instance.Welcome is { } welcome) SetTitle($"Pilot · {welcome.PilotName}");
        var xp = _combat.Xp;
        _xp.Text = $"{xp:N0} XP";
        _level.Text = $"Seviye {PilotLevels.LevelOf(xp)}";
        _credits.Text = $"{_hangar.Credits:N0} kredi";
        _eter.Text = $"{_hangar.State?.Eter ?? 0:N0} Eter";
        _energy.Text = $"{_hangar.State?.Energy ?? 0:N0} Enerji";
    }
}
