using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Settings;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.UI;

/// <summary>
/// Shown while the ship gets ready to warp or to pass a portal, above the quick bar: where to, a filling line, the seconds left and a button
/// that calls it off (as Esc does).
/// </summary>
[GlobalClass]
public partial class WarpBar : PanelContainer
{
    private const float Width = 300f;

    private PlayerWarp _warp = null!;
    private Label _text = null!;
    private Label _left = null!;
    private ProgressBar _bar = null!;

    public void Setup(PlayerWarp warp) => _warp = warp;

    public override void _Ready()
    {
        Visible = false;
        CustomMinimumSize = new Vector2(Width, 0);
        var column = UiKit.Column(4);
        var row = UiKit.Row();
        _text = UiKit.Label(color: UiStyle.Heading);
        _text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _left = UiKit.Label(color: UiStyle.Accent);
        var stop = UiKit.Button("Vazgeç", () => _warp.Cancel(), 24);
        stop.TooltipText = "Warp'tan vazgeç (Esc)";
        stop.FocusMode = FocusModeEnum.None;
        row.AddChild(_text);
        row.AddChild(_left);
        row.AddChild(stop);
        _bar = UiKit.Bar(UiStyle.Accent, 3);
        column.AddChild(row);
        column.AddChild(_bar);
        AddChild(column);
    }

    public override void _Process(double delta)
    {
        var net = NetworkClient.Instance;
        var warp = net.Warp;
        Visible = warp.Phase == WarpPhase.Preparing && net.CurrentState == NetworkClient.State.InGame;
        if (!Visible) return;
        var left = Mathf.Max(0.0, warp.EndMs - net.ServerNowMs);
        _text.Text = warp.Target.Tower is { } side
            ? $"Warp hazırlanıyor: {MapCatalog.Get(warp.Target.MapId).Name} · {TowerDefinition.NameOf(side)}"
            : $"Portal hazırlanıyor: {MapCatalog.Get(warp.Target.MapId).Name} · {StarSystemCatalog.Of(warp.Target.MapId).Name}";
        _left.Text = $"{left / 1000.0:0.0} sn";
        UiKit.SetBar(_bar, warp.EndMs - warp.StartMs - left, warp.EndMs - warp.StartMs);
    }
}
