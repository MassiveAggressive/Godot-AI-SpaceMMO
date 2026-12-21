using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The "Gemi" panel (G), small and open by default: the active ship's name in the title, then its hull, shield and
/// speed as numbers, the number of the configuration in use and how full the hold is (materials carried of what the
/// ship takes), each after a small icon whose tooltip says what it is. A press on the configuration (or C) switches to the other one. Refreshed several times a second.
/// </summary>
[GlobalClass]
public partial class ShipStatsWindow : HudWindow
{
    private const double RefreshSeconds = 0.15;

    private EntityManager _entities = null!;
    private PlayerHangar _hangar = null!;
    private double _untilRefresh;

    private Label _hull = null!;
    private Label _shield = null!;
    private Label _speed = null!;
    private Label _config = null!;
    private Label _cargo = null!;

    public override void _Ready()
    {
        base._Ready();
        var rows = UiKit.Column(3);
        Frame.GetNode<Control>("Body").AddChild(rows);
        var grid = UiKit.IconGrid(1);
        rows.AddChild(grid);
        _hull = UiKit.AddIconStat(grid, "Hull", new Color(0.4f, 0.85f, 0.4f), "Gövde (can)");
        _shield = UiKit.AddIconStat(grid, "Shield", new Color(0.35f, 0.65f, 1f), "Kalkan");
        // Speed and configuration share the last row, so the panel is no taller than before.
        var last = UiKit.IconGrid(2);
        rows.AddChild(last);
        _speed = UiKit.AddIconStat(last, "Engine", UiStyle.Heading, "Hız");
        _config = UiKit.AddIconStat(last, "Config", UiStyle.Amber, "Konfigürasyon: değiştirmek için bas (C)");
        // The icon and the number both switch the configuration.
        foreach (var part in new[] { (Control)last.GetChild(last.GetChildCount() - 2), _config })
        {
            part.MouseFilter = MouseFilterEnum.Stop;
            part.MouseDefaultCursorShape = CursorShape.PointingHand;
            part.GuiInput += OnConfigInput;
        }
        var hold = UiKit.IconGrid(1);
        rows.AddChild(hold);
        _cargo = UiKit.AddIconStat(hold, "Material", new Color(0.35f, 0.75f, 0.9f), "Depo: taşınan hammadde / geminin alabileceği");
    }

    public void Setup(EntityManager entities, PlayerHangar hangar)
    {
        _entities = entities;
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
        if (_entities is null) return;
        var me = _entities.PlayerShip;
        var stats = _hangar.State is { } state ? LoadoutMath.Compute(state) : me?.Stats;
        if (stats is null) return;

        SetTitle($"Gemi · {stats.Name}");
        var maxHull = me?.Stats.MaxHull ?? stats.MaxHull;
        var maxShield = me?.Stats.MaxShield ?? stats.MaxShield;
        _hull.Text = $"{me?.HullPoints ?? 0:N0} / {maxHull:N0}";
        _shield.Text = maxShield > 0 ? $"{me?.ShieldPoints ?? 0:N0} / {maxShield:N0}" : "Kalkan yok";
        var slowed = me is { SpeedFactor: < 1f };
        _speed.Text = $"{stats.Speed * (slowed ? me!.SpeedFactor : 1f):F1} m/s"; // blue while a mine slows the ship
        _speed.TooltipText = slowed ? "Yavaşlatıcı mayın: geçici olarak yavaşsın" : "";
        _speed.Modulate = slowed ? new Color(0.55f, 0.8f, 1f) : Colors.White;
        _config.Text = _hangar.State is { } hangar ? hangar.ActiveConfig.ToString() : "-";
        if (_hangar.State is { } hold)
        {
            _cargo.Text = $"{hold.MaterialsHeld:N0} / {hold.CargoCapacity:N0}";
            _cargo.Modulate = hold.CargoRoom <= 0 ? new Color(1f, 0.5f, 0.4f) : Colors.White; // full
        }
    }

    private void OnConfigInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) return;
        _hangar.ToggleConfig();
        _config.AcceptEvent();
    }
}
