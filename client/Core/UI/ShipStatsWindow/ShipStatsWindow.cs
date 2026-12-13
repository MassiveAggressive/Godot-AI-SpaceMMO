using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The "Gemi" panel (G), small and open by default: the active ship's name in the title, then its hull, shield and
/// speed as numbers, each after a small icon whose tooltip says what it is. Refreshed several times a second.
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

    public override void _Ready()
    {
        base._Ready();
        var grid = UiKit.IconGrid(1);
        Frame.GetNode<Control>("Body").AddChild(grid);
        _hull = UiKit.AddIconStat(grid, "Hull", new Color(0.4f, 0.85f, 0.4f), "Gövde (can)");
        _shield = UiKit.AddIconStat(grid, "Shield", new Color(0.35f, 0.65f, 1f), "Kalkan");
        _speed = UiKit.AddIconStat(grid, "Engine", UiStyle.Heading, "Hız");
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
    }
}
