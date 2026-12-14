using System;
using System.Collections.Generic;
using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The raw materials (K): one row per material with how many the pilot carries, what it strengthens and a switch to
/// use it (<see cref="MaterialCatalog"/>); a generator boost shows its time left. At the station "Tümünü Sat" sells
/// them all.
/// </summary>
[GlobalClass]
public partial class MaterialsWindow : HudWindow
{
    private const double RefreshSeconds = 0.5;

    private PlayerHangar _hangar = null!;
    private Func<bool> _isDocked = () => false;
    private double _untilRefresh;

    private readonly Dictionary<MaterialType, (Label Count, Label State, CheckButton Use)> _rows = new();
    private Button _sell = null!;

    public override void _Ready()
    {
        base._Ready();
        var column = UiKit.Column(8);
        Frame.GetNode<Control>("Body").AddChild(column);

        var grid = new GridContainer { Columns = 6 };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 4);
        foreach (var type in MaterialCatalog.All)
        {
            var stats = MaterialCatalog.Get(type);
            grid.AddChild(new TextureRect
            {
                Texture = UiStyle.Icon("Material"),
                Modulate = ColorOf(type),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(22, 22),
            });
            grid.AddChild(UiKit.Label(stats.Name, 14, UiStyle.Text));
            var count = UiKit.Label("", 14, UiStyle.Amber);
            count.HorizontalAlignment = HorizontalAlignment.Right;
            count.CustomMinimumSize = new Vector2(48, 0);
            grid.AddChild(count);
            grid.AddChild(UiKit.Label(Effect(type), 13, UiStyle.TextDim));
            var state = UiKit.Label("", 13, UiStyle.Good);
            state.CustomMinimumSize = new Vector2(60, 0);
            grid.AddChild(state);
            var use = new CheckButton { Text = "Kullan", FocusMode = FocusModeEnum.None };
            use.Toggled += on => _hangar?.UseMaterial(type, on);
            grid.AddChild(use);
            _rows[type] = (count, state, use);
        }
        column.AddChild(UiKit.Inset(grid));

        _sell = UiKit.Button("Tümünü Sat", OnSellPressed);
        column.AddChild(_sell);
    }

    public void Setup(PlayerHangar hangar, Func<bool> isDocked)
    {
        _hangar = hangar;
        _isDocked = isDocked;
        _hangar.Changed += Refresh;
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        if (_hangar is not null) _hangar.Changed -= Refresh;
    }

    protected override void OnOpened() => Refresh();

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _untilRefresh -= delta;
        if (_untilRefresh > 0) return;
        _untilRefresh = RefreshSeconds;
        Refresh();
    }

    /// <summary>The color a material is drawn in (also on the HUD's notes).</summary>
    public static Color ColorOf(MaterialType type) => type switch
    {
        MaterialType.Lumen => new Color(0.45f, 0.9f, 1f),
        MaterialType.Pyrox => new Color(1f, 0.6f, 0.3f),
        MaterialType.Aegit => new Color(0.5f, 0.65f, 1f),
        _ => new Color(0.55f, 1f, 0.6f),
    };

    private static string Effect(MaterialType type)
    {
        var percent = $"+%{(MaterialCatalog.BoostFactor - 1f) * 100:0}";
        var minutes = MaterialCatalog.GeneratorBoostMs / 60_000;
        return MaterialCatalog.Get(type).Use switch
        {
            MaterialUse.LaserAmmo => $"{MaterialCatalog.LaserRoundsPerUnit} lazer mermisi {percent}",
            MaterialUse.Rocket => $"1 roket {percent}",
            MaterialUse.Shield => $"Kalkan {percent}, {minutes} dk",
            _ => $"Hız {percent}, {minutes} dk",
        };
    }

    private void Refresh()
    {
        if (!Visible || _hangar?.State is not { } state) return;
        foreach (var (type, row) in _rows)
        {
            row.Count.Text = state.MaterialCount(type).ToString("N0");
            row.Use.SetPressedNoSignal(state.IsInUse(type));
            var left = _hangar.BoostLeftMs(type);
            row.State.Text = MaterialCatalog.IsTimed(type)
                ? left > 0 ? $"{left / 60_000}:{left / 1000 % 60:00}" : ""
                : type == MaterialType.Lumen && state.LaserBoostRounds > 0 ? $"{state.LaserBoostRounds} atış" : "";
        }
        var value = HangarRules.MaterialsValue(state);
        var docked = _isDocked();
        _sell.Text = value > 0 ? $"Tümünü Sat ({UiKit.Money(value, Currency.Credits)})" : "Tümünü Sat";
        _sell.Disabled = !docked || value == 0;
        _sell.TooltipText = docked ? "" : "Yalnızca üs istasyonunda.";
    }

    private void OnSellPressed() => _hangar.Send(HangarActionType.SellMaterials, 0);
}
