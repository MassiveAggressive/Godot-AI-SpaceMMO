using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Client.Net;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The star system window (Y): every map and how they are linked (<see cref="StarSystemMap"/>), with the current
/// map lit. The chart inside zooms and moves on its own; the window is sized freely.
/// <para>A map pressed is selected; one of the star system the ship is in can be warped to with the button at the bottom (to its
/// left tower, as from the <see cref="WarpMenu"/>). Debug builds also have a "Test: Işınla" button there: the ship goes to any map at
/// once (<see cref="HangarActionType"/>.DevTeleport; only development servers take it). It is for testing only
/// (docs/TEST-NOTLARI.md).</para>
/// </summary>
[GlobalClass]
public partial class StarSystemWindow : HudWindow
{
    [Export] public StarSystemMap Map { get; set; } = null!;

    private PlayerHangar? _hangar;
    private Label _target = null!;
    private Button _warp = null!;
    private Button? _devJump;

    /// <summary>The player wants to warp to a map of the current system.</summary>
    public event System.Action<int>? WarpRequested;

    public override void _Ready()
    {
        base._Ready();
        var row = UiKit.Row();
        _target = UiKit.Label("", color: UiStyle.TextDim);
        _target.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _target.VerticalAlignment = VerticalAlignment.Center;
        _warp = UiKit.Button("Warp", OnWarp, 30);
        row.AddChild(_target);
        row.AddChild(_warp);
        if (OS.IsDebugBuild())
        {
            _devJump = UiKit.Button("Test: Işınla", OnDevJump, 30);
            _devJump.TooltipText = "Yalnızca test için: seçtiğin haritaya hemen git (geliştirme sunucusu)";
            row.AddChild(_devJump);
        }
        var bar = new MarginContainer();
        foreach (var side in new[] { "left", "right", "top", "bottom" })
            bar.AddThemeConstantOverride($"margin_{side}", 6);
        bar.AddChild(row);
        Frame.AddChild(bar);
        Map.Picking = true;
        Map.SelectionChanged += ShowTarget;
        NetworkClient.Instance.Joined += OnJoined;
        ShowTarget();
    }

    public override void _ExitTree() => NetworkClient.Instance.Joined -= OnJoined;

    public void Setup(PlayerHangar hangar) => _hangar = hangar;

    /// <summary>Opens with a map chosen.</summary>
    public void Show(int map)
    {
        Open();
        Map.Select(map);
    }

    /// <summary>On another map the same choice may be out of reach, or be the map itself.</summary>
    private void OnJoined(WelcomePacket welcome)
    {
        if (Map.Selected == welcome.MapId) Map.Select(0);
        ShowTarget();
    }

    private void ShowTarget()
    {
        var reachable = Map.Selected != 0 && NetworkClient.Instance.CurrentMap is { } here && WarpRules.CanReach(here.Id, Map.Selected);
        _target.Text = Map.Selected == 0 ? "Gitmek için bir gezegen ya da uydu seç."
            : $"Hedef: {MapCatalog.Get(Map.Selected).Name}" + (reachable ? " · Sol kule" : " (başka sistem: önce dış gezegendeki portaldan geç)");
        _warp.Disabled = !reachable;
        if (_devJump is not null) _devJump.Disabled = Map.Selected == 0;
    }

    private void OnWarp()
    {
        var to = Map.Selected;
        if (to == 0) return;
        Map.Select(0);
        Close();
        WarpRequested?.Invoke(to);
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
