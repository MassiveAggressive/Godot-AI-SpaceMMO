using System;
using Godot;
using SpaceMMO.Client.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The material sale window, opened with the "Hammadde Sat" button that shows while the ship is at a station's trade
/// post (<see cref="Shared.World.MapDefinition.IsAtTradePost"/>); it closes when the ship leaves it. Holds a
/// <see cref="MaterialTradePanel"/> and how full the hold is.
/// </summary>
[GlobalClass]
public partial class TradeWindow : HudWindow
{
    private const double RefreshSeconds = 0.5;
    /// <summary>The window's width never changes with what is sold (its columns have fixed widths).</summary>
    private const float Width = 470f;

    private PlayerHangar _hangar = null!;
    private MaterialTradePanel _panel = null!;
    private Label _cargo = null!;
    private double _untilRefresh;

    public override void _Ready()
    {
        base._Ready();
        CustomMinimumSize = new Vector2(Width, 0);
        var column = UiKit.Column(6);
        Frame.GetNode<Control>("Body").AddChild(column);
        _cargo = UiKit.Label("", 13, UiStyle.TextDim);
        column.AddChild(_cargo);
        _panel = new MaterialTradePanel { ShowHeading = false };
        column.AddChild(_panel);
    }

    public void Setup(PlayerHangar hangar, Func<bool> atOutpost)
    {
        _hangar = hangar;
        _panel.Setup(hangar, atOutpost);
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

    private void Refresh()
    {
        if (!Visible || _hangar?.State is not { } state) return;
        _cargo.Text = $"Depo: {state.MaterialsHeld:N0} / {state.CargoCapacity:N0}";
        _panel.Refresh();
        ResetSize(); // as tall as its rows
    }
}
