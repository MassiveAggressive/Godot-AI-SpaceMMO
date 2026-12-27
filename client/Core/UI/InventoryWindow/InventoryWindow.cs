using Godot;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.UI;

/// <summary>
/// An inventory window (R): one <see cref="InventoryView"/>. More of them can be open, each on a place of its own (Shift and a
/// press on a place opens one, <see cref="InventoryView.WindowRequested"/>).
/// </summary>
[GlobalClass]
public partial class InventoryWindow : HudWindow
{
    public InventoryView View { get; } = new();

    private HangarDesk _desk = null!;

    public override void _Ready()
    {
        base._Ready();
        var column = UiKit.Column(6);
        Frame.GetNode<Control>("Body").AddChild(column);
        column.AddChild(View);
        if (!OS.IsDebugBuild()) return;
        var bring = UiKit.Button("Test: her şeyi buraya getir", () => _desk.Send(HangarActionType.DevBringAll), 26);
        bring.TooltipText = "Yalnızca test için: bütün gemilerin ve eşyaların bu istasyona gelir (geliştirme sunucusu)";
        column.AddChild(bring);
    }

    public void Setup(HangarDesk desk)
    {
        _desk = desk;
        View.Setup(desk);
    }

    protected override void OnOpened() => View.Opened();

    /// <summary>Opens on a place.</summary>
    public void Open(Place place)
    {
        View.Show(place);
        Open();
    }
}
