using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The star system window (Y): every map and how they are linked (<see cref="StarSystemMap"/>), with the current
/// map lit. The chart inside zooms and moves on its own; the window is sized freely.
/// <para>Debug builds also let a map be selected and show a bar with the "Test: Işınla" button: the ship goes there at
/// once (<see cref="HangarActionType"/>.DevTeleport; only development servers take it). It is for testing only
/// (docs/TEST-NOTLARI.md).</para>
/// </summary>
[GlobalClass]
public partial class StarSystemWindow : HudWindow
{
    [Export] public StarSystemMap Map { get; set; } = null!;

    private PlayerHangar? _hangar;
    private Label? _target;
    private Button? _devJump;

    public override void _Ready()
    {
        base._Ready();
        if (!OS.IsDebugBuild()) return;
        var row = UiKit.Row();
        _target = UiKit.Label("", color: UiStyle.TextDim);
        _target.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _target.VerticalAlignment = VerticalAlignment.Center;
        _devJump = UiKit.Button("Test: Işınla", OnDevJump, 30);
        _devJump.TooltipText = "Yalnızca test için: seçtiğin haritaya hemen git (geliştirme sunucusu)";
        row.AddChild(_target);
        row.AddChild(_devJump);
        var bar = new MarginContainer();
        foreach (var side in new[] { "left", "right", "top", "bottom" })
            bar.AddThemeConstantOverride($"margin_{side}", 6);
        bar.AddChild(row);
        Frame.AddChild(bar);
        Map.Picking = true;
        Map.SelectionChanged += ShowTarget;
        ShowTarget();
    }

    public void Setup(PlayerHangar hangar) => _hangar = hangar;

    private void ShowTarget()
    {
        if (_target is null || _devJump is null) return;
        _target.Text = Map.Selected != 0 ? $"Hedef: {MapCatalog.Get(Map.Selected).Name}" : "Test: gitmek için bir harita seç.";
        _devJump.Disabled = Map.Selected == 0;
    }

    private void OnDevJump()
    {
        if (Map.Selected == 0 || _hangar is null) return;
        var to = Map.Selected;
        Map.Select(0);
        _hangar.Send(HangarActionType.DevTeleport, to);
        Close();
    }
}
