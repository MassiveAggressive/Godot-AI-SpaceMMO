using System;
using Godot;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The star system window (Y): every map and how they are linked (<see cref="StarSystemMap"/>), with the current
/// map lit. The chart inside zooms and moves on its own; the window is sized freely.
/// <para>The teleporter opens it to pick where to go (<see cref="PickTeleportTarget"/>): a press on another map picks
/// it and closes the window; closing it otherwise gives up.</para>
/// </summary>
[GlobalClass]
public partial class StarSystemWindow : HudWindow
{
    [Export] public StarSystemMap Map { get; set; } = null!;

    private Action<int>? _onPicked;
    private string _title = "";

    public override void _Ready()
    {
        base._Ready();
        _title = Title;
        Map.MapPicked += OnMapPicked;
    }

    /// <summary>Opens the chart to pick a map; <paramref name="onPicked"/> gets the one pressed.</summary>
    public void PickTeleportTarget(Action<int> onPicked)
    {
        _onPicked = onPicked;
        Map.Picking = true;
        SetTitle("Işınlanma: gideceğin haritaya bas");
        Open();
    }

    private void OnMapPicked(int mapId)
    {
        var picked = _onPicked;
        StopPicking();
        Close();
        picked?.Invoke(mapId);
    }

    protected override void OnClosed() => StopPicking();

    private void StopPicking()
    {
        _onPicked = null;
        Map.Picking = false;
        SetTitle(_title);
    }
}
