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
/// The active ship's state as it is now (G): hull and shield bars, speed, laser damage, range, fire rate and hit
/// chance, the equipment slots, the selected ammunition and what the ship is doing. Refreshed several times a
/// second while open.
/// </summary>
[GlobalClass]
public partial class ShipStatsWindow : HudWindow
{
    private const double RefreshSeconds = 0.2;

    private EntityManager _entities = null!;
    private PlayerHangar _hangar = null!;
    private PlayerCombat _combat = null!;
    private double _untilRefresh;

    private Label _name = null!;
    private ProgressBar _hullBar = null!;
    private Label _hullText = null!;
    private ProgressBar _shieldBar = null!;
    private Label _shieldText = null!;
    private Label _state = null!;
    private Label _speed = null!;
    private Label _damage = null!;
    private Label _range = null!;
    private Label _fireRate = null!;
    private Label _hitChance = null!;
    private Label _laserSlots = null!;
    private Label _generatorSlots = null!;
    private Label _ammo = null!;
    private Label _position = null!;

    public override void _Ready()
    {
        base._Ready();
        var main = UiKit.Column(8);
        Frame.GetNode<Control>("Body").AddChild(main);

        _name = UiKit.Label("", 20, UiStyle.Heading);
        main.AddChild(_name);
        (_hullBar, _hullText) = AddBar(main, new Color(0.3f, 0.8f, 0.3f));
        (_shieldBar, _shieldText) = AddBar(main, new Color(0.25f, 0.55f, 1f));

        var grid = UiKit.StatGrid();
        _state = UiKit.AddStat(grid, "Durum");
        _speed = UiKit.AddStat(grid, "Hız");
        _damage = UiKit.AddStat(grid, "Lazer hasarı");
        _range = UiKit.AddStat(grid, "Menzil");
        _fireRate = UiKit.AddStat(grid, "Atış aralığı");
        _hitChance = UiKit.AddStat(grid, "İsabet");
        _laserSlots = UiKit.AddStat(grid, "Lazerler");
        _generatorSlots = UiKit.AddStat(grid, "Jeneratörler");
        _ammo = UiKit.AddStat(grid, "Cephane");
        _position = UiKit.AddStat(grid, "Konum");
        main.AddChild(UiKit.Inset(grid, 10));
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
        if (stats is null)
        {
            _name.Text = "Gemi bekleniyor...";
            return;
        }

        _name.Text = stats.Name;
        var hull = me?.HullPoints ?? 0;
        var shield = me?.ShieldPoints ?? 0;
        var maxHull = me?.Stats.MaxHull ?? stats.MaxHull;
        var maxShield = me?.Stats.MaxShield ?? stats.MaxShield;
        UiKit.SetBar(_hullBar, hull, maxHull);
        UiKit.SetBar(_shieldBar, shield, maxShield);
        _hullText.Text = $"Gövde {hull:N0} / {maxHull:N0}";
        _shieldText.Text = maxShield > 0 ? $"Kalkan {shield:N0} / {maxShield:N0}" : "Kalkan yok (jeneratör tak)";

        var moving = me is not null && GameVector.Distance(me.GamePosition, me.Destination) > 1f;
        _state.Text = _combat.IsDead ? "Yok edildi"
            : _combat.Attacking ? "Saldırıyor"
            : IsAtStation(me) ? "Üs istasyonunda"
            : moving ? "Uçuyor" : "Bekliyor";
        _state.AddThemeColorOverride("font_color", _combat.IsDead || _combat.Attacking ? UiStyle.Bad : UiStyle.Text);
        _speed.Text = $"{stats.Speed:F1} m/s";
        _damage.Text = stats.LaserDamageMax > 0 ? $"{stats.LaserDamageMin}-{stats.LaserDamageMax}" : "Lazer yok";
        _range.Text = $"{stats.LaserRange:F0} m";
        _fireRate.Text = $"{stats.FireIntervalMs / 1000f:0.0#} sn";
        _hitChance.Text = $"%{stats.HitChance * 100f:F0}";

        if (state is not null)
        {
            var ship = ShipCatalog.Get(state.ActiveShip);
            var equipped = state.ItemsOn(state.ActiveShip).ToList();
            var lasers = equipped.Count(i => ItemCatalog.Get(i.Type).UsesLaserSlot);
            _laserSlots.Text = $"{lasers} / {ship.LaserSlots}";
            _generatorSlots.Text = $"{equipped.Count - lasers} / {ship.GeneratorSlots}";
            var ammo = AmmoCatalog.Get(state.SelectedAmmo);
            _ammo.Text = ammo.IsUnlimited ? $"{ammo.Name} (sınırsız)" : $"{ammo.Name}: {state.AmmoCount(state.SelectedAmmo):N0}";
        }
        _position.Text = me is null
            ? "-"
            : $"{NetworkClient.Instance.CurrentMap?.Name}  {me.GamePosition.X:F0}, {me.GamePosition.Y:F0}";
    }

    private static bool IsAtStation(ShipView? me) =>
        me is not null && NetworkClient.Instance.CurrentMap?.IsAtStation(me.GamePosition) == true;

    private static (ProgressBar, Label) AddBar(Container parent, Color fill)
    {
        var bar = UiKit.Bar(fill, 22);
        var text = UiKit.Label("", 14);
        text.HorizontalAlignment = HorizontalAlignment.Center;
        text.AddThemeColorOverride("font_outline_color", Colors.Black);
        text.AddThemeConstantOverride("outline_size", 4);
        text.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        bar.AddChild(text);
        parent.AddChild(bar);
        return (bar, text);
    }
}
