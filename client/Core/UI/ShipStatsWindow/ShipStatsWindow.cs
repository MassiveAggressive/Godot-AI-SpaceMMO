using System.Linq;
using Godot;
using SpaceMMO.Client.Combat;
using SpaceMMO.Client.Economy;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using GameVector = System.Numerics.Vector2;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The "Gemi" panel (G), small and open by default: the active ship's hull and shield bars, then its values as
/// icons with numbers in two columns (damage, range, speed, fire interval, hit chance, ammunition), and its name
/// with what it is doing. Every icon's tooltip says what it is. Refreshed several times a second.
/// </summary>
[GlobalClass]
public partial class ShipStatsWindow : HudWindow
{
    private const double RefreshSeconds = 0.15;

    private EntityManager _entities = null!;
    private PlayerHangar _hangar = null!;
    private PlayerCombat _combat = null!;
    private double _untilRefresh;

    private ProgressBar _hullBar = null!;
    private Label _hullText = null!;
    private ProgressBar _shieldBar = null!;
    private Label _shieldText = null!;
    private Label _damage = null!;
    private Label _range = null!;
    private Label _speed = null!;
    private Label _fireRate = null!;
    private Label _hitChance = null!;
    private Label _ammo = null!;
    private Label _slots = null!;
    private Label _state = null!;

    public override void _Ready()
    {
        base._Ready();
        var main = UiKit.Column(4);
        Frame.GetNode<Control>("Body").AddChild(main);

        (_hullBar, _hullText) = UiKit.TextBar(new Color(0.3f, 0.75f, 0.3f));
        (_shieldBar, _shieldText) = UiKit.TextBar(new Color(0.25f, 0.55f, 1f));
        _hullBar.TooltipText = "Gövde";
        _shieldBar.TooltipText = "Kalkan";
        main.AddChild(_hullBar);
        main.AddChild(_shieldBar);

        var grid = UiKit.IconGrid();
        _damage = UiKit.AddIconStat(grid, "Laser", UiStyle.Bad, "Lazer hasarı (atış başına)");
        _range = UiKit.AddIconStat(grid, "Range", UiStyle.Heading, "Lazer menzili");
        _speed = UiKit.AddIconStat(grid, "Engine", UiStyle.Heading, "Hız");
        _fireRate = UiKit.AddIconStat(grid, "Clock", UiStyle.Heading, "Atış aralığı");
        _hitChance = UiKit.AddIconStat(grid, "Crosshair", UiStyle.Heading, "İsabet şansı");
        _ammo = UiKit.AddIconStat(grid, "Ammo", UiStyle.Amber, "Seçili cephane ve kalan mermi");
        _slots = UiKit.AddIconStat(grid, "Shield", UiStyle.Heading, "Takılı lazer / lazer slotu, takılı jeneratör / jeneratör slotu");
        _state = UiKit.AddIconStat(grid, "Ship", UiStyle.Heading, "Geminin durumu");
        main.AddChild(grid);
    }

    public void Setup(EntityManager entities, PlayerHangar hangar, PlayerCombat combat)
    {
        _entities = entities;
        _hangar = hangar;
        _combat = combat;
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
        var state = _hangar.State;
        var stats = state is not null ? LoadoutMath.Compute(state) : me?.Stats;
        if (stats is null) return;

        SetTitle($"Gemi · {stats.Name}");
        var hull = me?.HullPoints ?? 0;
        var shield = me?.ShieldPoints ?? 0;
        var maxHull = me?.Stats.MaxHull ?? stats.MaxHull;
        var maxShield = me?.Stats.MaxShield ?? stats.MaxShield;
        UiKit.SetBar(_hullBar, hull, maxHull);
        UiKit.SetBar(_shieldBar, shield, maxShield);
        _hullText.Text = $"{hull:N0} / {maxHull:N0}";
        _shieldText.Text = maxShield > 0 ? $"{shield:N0} / {maxShield:N0}" : "Kalkan yok";

        _damage.Text = stats.LaserDamageMax > 0 ? $"{stats.LaserDamageMin}-{stats.LaserDamageMax}" : "Lazer yok";
        _range.Text = $"{stats.LaserRange:F0} m";
        _speed.Text = $"{stats.Speed:F1} m/s";
        _fireRate.Text = $"{stats.FireIntervalMs / 1000f:0.0#} sn";
        _hitChance.Text = $"%{stats.HitChance * 100f:F0}";

        if (state is not null)
        {
            var ship = ShipCatalog.Get(state.ActiveShip);
            var equipped = state.ItemsOn(state.ActiveShip).ToList();
            var lasers = equipped.Count(i => ItemCatalog.Get(i.Type).UsesLaserSlot);
            _slots.Text = $"L {lasers}/{ship.LaserSlots} · J {equipped.Count - lasers}/{ship.GeneratorSlots}";
            var ammo = AmmoCatalog.Get(state.SelectedAmmo);
            _ammo.Text = ammo.IsUnlimited ? $"{ammo.Name} ∞" : $"{ammo.Name} {state.AmmoCount(state.SelectedAmmo):N0}";
        }

        var moving = me is not null && GameVector.Distance(me.GamePosition, me.Destination) > 1f;
        _state.Text = _combat.IsDead ? "Yok edildi"
            : _combat.Attacking ? "Saldırıyor"
            : me is not null && NetworkClient.Instance.CurrentMap?.IsAtStation(me.GamePosition) == true ? "İstasyonda"
            : moving ? "Uçuyor" : "Bekliyor";
        _state.AddThemeColorOverride("font_color", _combat.IsDead || _combat.Attacking ? UiStyle.Bad : UiStyle.Text);
    }
}
