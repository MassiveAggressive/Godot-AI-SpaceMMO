using Godot;
using SpaceMMO.Client.Combat;
using SpaceMMO.Client.Economy;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Social;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The pilot (P): name, faction and clan, level with the experience bar to the next one (<see cref="PilotLevels"/>),
/// credits, where the pilot is, and what the hangar holds.
/// </summary>
[GlobalClass]
public partial class PlayerStatsWindow : HudWindow
{
    private const double RefreshSeconds = 0.5;

    private PlayerCombat _combat = null!;
    private PlayerHangar _hangar = null!;
    private PlayerSocial _social = null!;
    private double _untilRefresh;

    private Label _name = null!;
    private Label _faction = null!;
    private Label _level = null!;
    private ProgressBar _xpBar = null!;
    private Label _xpText = null!;
    private Label _credits = null!;
    private Label _clan = null!;
    private Label _map = null!;
    private Label _ship = null!;
    private Label _ships = null!;
    private Label _items = null!;
    private Label _totalXp = null!;

    public override void _Ready()
    {
        base._Ready();
        var main = UiKit.Column(8);
        Frame.GetNode<Control>("Body").AddChild(main);

        var top = UiKit.Row(12);
        top.AddChild(new TextureRect
        {
            Texture = UiStyle.Icon("PlayerStats"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(52, 52),
            Modulate = UiStyle.Heading,
        });
        var names = UiKit.Column(0);
        names.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _name = UiKit.Label("", 21, UiStyle.Heading);
        _faction = UiKit.Label("", 14, UiStyle.TextDim);
        names.AddChild(_name);
        names.AddChild(_faction);
        top.AddChild(names);
        _level = UiKit.Label("", 26, UiStyle.Amber);
        top.AddChild(_level);
        main.AddChild(top);

        _xpBar = UiKit.Bar(new Color(0.85f, 0.65f, 0.2f), 20);
        _xpText = UiKit.Label("", 13);
        _xpText.HorizontalAlignment = HorizontalAlignment.Center;
        _xpText.AddThemeColorOverride("font_outline_color", Colors.Black);
        _xpText.AddThemeConstantOverride("outline_size", 4);
        _xpText.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _xpBar.AddChild(_xpText);
        main.AddChild(_xpBar);

        var grid = UiKit.StatGrid();
        _totalXp = UiKit.AddStat(grid, "Toplam deneyim");
        _credits = UiKit.AddStat(grid, "Kredi");
        _clan = UiKit.AddStat(grid, "Klan");
        _map = UiKit.AddStat(grid, "Harita");
        _ship = UiKit.AddStat(grid, "Gemi");
        _ships = UiKit.AddStat(grid, "Hangardaki gemiler");
        _items = UiKit.AddStat(grid, "Eşyalar");
        main.AddChild(UiKit.Inset(grid, 10));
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
            _name.Text = welcome.PilotName;
            _faction.Text = Factions.Name(welcome.Faction);
        }

        var xp = _combat.Xp;
        var level = PilotLevels.LevelOf(xp);
        _level.Text = $"Sv. {level}";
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
            _xpText.Text = $"{xp - from:N0} / {to - from:N0} XP  (seviye {level + 1} için {to - xp:N0} XP)";
        }
        _totalXp.Text = $"{xp:N0} XP";
        _credits.Text = _hangar.Credits.ToString("N0");
        var social = _social.State;
        _clan.Text = social.InClan ? $"[{social.ClanTag}] {social.ClanName}" : "Yok";
        _map.Text = net.CurrentMap?.Name ?? "-";
        if (_hangar.State is { } state)
        {
            _ship.Text = ShipCatalog.Get(state.ActiveShip).Name;
            _ships.Text = state.Ships.Count.ToString();
            _items.Text = $"{state.Items.Count} / {HangarRules.MaxItems}";
        }
    }
}
