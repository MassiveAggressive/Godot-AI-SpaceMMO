using System;
using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The star system window (Y): every map and how they are linked (<see cref="StarSystemMap"/>), with the current
/// map lit. The chart inside zooms and moves on its own; the window is sized freely.
/// <para>With a teleporter fitted to the ship, however the window was opened (its key, the window bar or the
/// teleporter's quick bar slot), a press on another map selects it and the bar at the bottom shows it with the
/// "Atla" button, which teleports there (and closes the window). Without one the bar is hidden.</para>
/// <para>Debug builds always show the bar with a "Test: Işınla" button too: any map (the pirate ones as well) may be
/// selected and the ship goes there at once (<see cref="HangarActionType"/>.DevTeleport; only development servers
/// take it). It is for testing only (docs/TEST-NOTLARI.md).</para>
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
    /// <summary>Debug builds: goes to the selected map at once, without a teleporter (development servers only).</summary>
    private Button? _devJump;
    private static bool DevTeleport => OS.IsDebugBuild();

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
        if (DevTeleport)
        {
            _devJump = UiKit.Button("Test: Işınla", OnDevJump, 30);
            _devJump.TooltipText = "Yalnızca test için: seçtiğin haritaya hemen git (geliştirme sunucusu)";
            row.AddChild(_devJump);
        }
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
        Map.Picking = DevTeleport || (fitted && !OnPirateMap); // nobody teleports out of the pirate maps
        Map.AnyMap = DevTeleport;
        _jumpBar.Visible = fitted || DevTeleport;
        _jump.Visible = fitted;
        ShowTarget();
    }

    private void ShowTarget()
    {
        var selected = Map.Selected;
        _target.Text = selected != 0 ? $"Hedef: {MapCatalog.Get(selected).Name}"
            : OnPirateMap && !DevTeleport ? "Korsan haritalarından ışınlanılamaz."
            : "Işınlanmak için bir harita seç.";
        _jump.Disabled = selected == 0 || OnPirateMap || MapCatalog.Get(selected).Pirate;
        if (_devJump is not null) _devJump.Disabled = selected == 0;
    }

    private void OnDevJump()
    {
        if (Map.Selected == 0 || _hangar is null) return;
        var to = Map.Selected;
        Map.Select(0);
        _hangar.Send(HangarActionType.DevTeleport, to);
        Close();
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
