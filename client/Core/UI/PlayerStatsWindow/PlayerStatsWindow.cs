using Godot;
using SpaceMMO.Client.Combat;
using SpaceMMO.Client.Economy;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Social;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The "Pilot" panel (P), small and open by default: the pilot's name in the title, then icons with values in two
/// columns (level, experience, credits, faction, clan, map) and a thin bar of the experience to the next level
/// (<see cref="PilotLevels"/>). Every icon's tooltip says what it is.
/// </summary>
[GlobalClass]
public partial class PlayerStatsWindow : HudWindow
{
    private const double RefreshSeconds = 0.3;

    private PlayerCombat _combat = null!;
    private PlayerHangar _hangar = null!;
    private PlayerSocial _social = null!;
    private double _untilRefresh;

    private Label _level = null!;
    private Label _xp = null!;
    private Label _credits = null!;
    private Label _faction = null!;
    private Label _clan = null!;
    private Label _map = null!;
    private ProgressBar _xpBar = null!;
    private Label _xpText = null!;

    public override void _Ready()
    {
        base._Ready();
        var main = UiKit.Column(4);
        Frame.GetNode<Control>("Body").AddChild(main);

        var grid = UiKit.IconGrid();
        _level = UiKit.AddIconStat(grid, "Rank", UiStyle.Amber, "Seviye");
        _xp = UiKit.AddIconStat(grid, "Star", UiStyle.Amber, "Toplam deneyim (XP)");
        _credits = UiKit.AddIconStat(grid, "Credits", UiStyle.Amber, "Kredi");
        _faction = UiKit.AddIconStat(grid, "Flag", UiStyle.Heading, "Fraksiyon");
        _clan = UiKit.AddIconStat(grid, "Social", UiStyle.Heading, "Klan");
        _map = UiKit.AddIconStat(grid, "Location", UiStyle.Heading, "Bulunduğun harita");
        main.AddChild(grid);

        (_xpBar, _xpText) = UiKit.TextBar(new Color(0.85f, 0.65f, 0.2f), 14, 11);
        _xpBar.TooltipText = "Sonraki seviyeye deneyim";
        main.AddChild(_xpBar);
    }

    public void Setup(PlayerCombat combat, PlayerHangar hangar, PlayerSocial social)
    {
        _combat = combat;
        _hangar = hangar;
        _social = social;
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
        var net = NetworkClient.Instance;
        if (net.Welcome is { } welcome)
        {
            SetTitle($"Pilot · {welcome.PilotName}");
            _faction.Text = Factions.Name(welcome.Faction);
        }

        var xp = _combat.Xp;
        var level = PilotLevels.LevelOf(xp);
        _level.Text = $"Seviye {level}";
        _xp.Text = xp.ToString("N0");
        if (level >= PilotLevels.MaxLevel)
        {
            UiKit.SetBar(_xpBar, 1, 1);
            _xpText.Text = "En yüksek seviye";
        }
        else
        {
            var from = PilotLevels.XpFor(level);
            var to = PilotLevels.XpFor(level + 1);
            UiKit.SetBar(_xpBar, xp - from, to - from);
            _xpText.Text = $"{xp - from:N0} / {to - from:N0}";
        }
        _credits.Text = _hangar.Credits.ToString("N0");
        var social = _social.State;
        _clan.Text = social.InClan ? $"[{social.ClanTag}] {social.ClanName}" : "Klan yok";
        _map.Text = net.CurrentMap?.Name ?? "-";
    }
}
