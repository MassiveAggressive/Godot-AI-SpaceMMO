using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The "Gemi" panel (G), small and open by default: the active ship's name in the title, then its hull, shield and
/// speed as numbers, the power and CPU its online items use of what it has (red while a fitted item is offline) and how
/// full the hold is (materials carried of what the ship takes), each after a small icon whose tooltip says what it is.
/// Refreshed several times a second.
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
    private Label _power = null!;
    private Label _cpu = null!;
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
        _speed = UiKit.AddIconStat(grid, "Engine", UiStyle.Heading, "Hız");
        var fitting = UiKit.IconGrid(); // short numbers: the two share a row
        rows.AddChild(fitting);
        _power = UiKit.AddIconStat(fitting, "Power", UiStyle.Amber, "Güç: çalışan silahların kullandığı / geminin gücü");
        _cpu = UiKit.AddIconStat(fitting, "Cpu", UiStyle.Accent, "CPU: çalışan silahların kullandığı / geminin CPU'su");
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
        _speed.Text = $"{stats.Speed:F1} m/s";
        if (_hangar.State is { } hold)
        {
            var fitting = Fitting.Of(hold, hold.ActiveShip);
            _power.Text = $"{fitting.PowerUsed:N0} / {fitting.Power:N0}";
            _cpu.Text = $"{fitting.CpuUsed:N0} / {fitting.Cpu:N0}";
            _power.Modulate = _cpu.Modulate = fitting.AnyOffline ? new Color(1f, 0.5f, 0.4f) : Colors.White;
            _cargo.Text = $"{hold.MaterialsHeld:N0} / {hold.CargoCapacity:N0}";
            _cargo.Modulate = hold.CargoRoom <= 0 ? new Color(1f, 0.5f, 0.4f) : Colors.White; // full
        }
    }
}
