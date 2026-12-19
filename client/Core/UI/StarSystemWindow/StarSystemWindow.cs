using System;
using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The star system window (Y): every map and how they are linked (<see cref="StarSystemMap"/>), with the current
/// map lit. The chart inside zooms and moves on its own; the window is sized freely.
/// <para>With a teleporter fitted to the ship, however the window was opened (its key, the window bar or the
/// teleporter's quick bar slot), a press on another map selects it and the bar at the bottom shows it with the
/// "Atla" button, which teleports there (and closes the window). Without one the bar is hidden.</para>
/// </summary>
[GlobalClass]
public partial class StarSystemWindow : HudWindow
{
    [Export] public StarSystemMap Map { get; set; } = null!;

    private PlayerHangar? _hangar;
    private Action<int>? _teleport;
    private MarginContainer _jumpBar = null!;
    private Label _target = null!;
    private Button _jump = null!;

    public override void _Ready()
    {
        base._Ready();
        var row = UiKit.Row();
        _target = UiKit.Label("", color: UiStyle.TextDim);
        _target.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _target.VerticalAlignment = VerticalAlignment.Center;
        _jump = UiKit.Button("Atla", OnJump, 30);
        _jump.CustomMinimumSize = new Vector2(90, 30);
        _jump.TooltipText = "Seçtiğin haritaya ışınlan";
        row.AddChild(_target);
        row.AddChild(_jump);
        _jumpBar = new MarginContainer { Visible = false };
        foreach (var side in new[] { "left", "right", "top", "bottom" })
            _jumpBar.AddThemeConstantOverride($"margin_{side}", 6);
        _jumpBar.AddChild(row);
        Frame.AddChild(_jumpBar);
        Map.SelectionChanged += ShowTarget;
    }

    /// <param name="teleport">Uses the teleporter to go to the map given.</param>
    public void Setup(PlayerHangar hangar, Action<int> teleport)
    {
        _hangar = hangar;
        _teleport = teleport;
        hangar.Changed += OnHangarChanged;
        OnHangarChanged();
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        if (_hangar is not null) _hangar.Changed -= OnHangarChanged;
    }

    /// <summary>The map may have changed since it was last open.</summary>
    protected override void OnOpened() => OnHangarChanged();

    private static bool OnPirateMap => SpaceMMO.Client.Net.NetworkClient.Instance.CurrentMap?.Pirate == true;

    /// <summary>The jump bar and selecting maps come and go with the teleporter.</summary>
    private void OnHangarChanged()
    {
        var fitted = _hangar?.State is { } state && LoadoutMath.Extra(state, ItemType.Teleporter) is not null;
        Map.Picking = fitted && !OnPirateMap; // nobody teleports out of the pirate maps
        _jumpBar.Visible = fitted;
        ShowTarget();
    }

    private void ShowTarget()
    {
        var selected = Map.Selected;
        _target.Text = OnPirateMap ? "Korsan haritalarından ışınlanılamaz."
            : selected == 0 ? "Işınlanmak için bir harita seç."
            : $"Hedef: {MapCatalog.Get(selected).Name}";
        _jump.Disabled = selected == 0;
    }

    private void OnJump()
    {
        if (Map.Selected == 0) return;
        var to = Map.Selected;
        Map.Select(0);
        _teleport?.Invoke(to);
        Close();
    }
}
