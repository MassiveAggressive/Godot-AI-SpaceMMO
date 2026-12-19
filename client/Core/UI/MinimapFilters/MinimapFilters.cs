using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The map's filters: a small button in the <see cref="Minimap"/>'s corner opens a list of what can be found on the
/// current map (<see cref="MapContents"/>): its NPC kinds and its materials. Each one turned on shows on the map
/// where it is found: NPCs anywhere on the map for now, crystals in their ore regions, the materials NPCs leave
/// behind wherever the NPCs are. Turned off, its areas go.
/// </summary>
[GlobalClass]
public partial class MinimapFilters : Button
{
    /// <summary>The NPCs' area colour: unlike the dots of ships, the station, the gates and the materials.</summary>
    public static readonly Color CreatureColor = new(1f, 0.4f, 0.85f);

    private readonly HashSet<ShipType> _creatures = new();
    private readonly HashSet<MaterialType> _materials = new();
    private PopupPanel? _popup;

    /// <summary>A filter was turned on or off.</summary>
    public event Action? Changed;

    public IReadOnlyCollection<ShipType> Creatures => _creatures;
    public IReadOnlyCollection<MaterialType> Materials => _materials;
    public bool AnyOn => _creatures.Count + _materials.Count > 0;

    public override void _Ready()
    {
        FocusMode = FocusModeEnum.None;
        AddThemeFontSizeOverride("font_size", 11);
        CustomMinimumSize = new Vector2(0, 20);
        TooltipText = "Filtreler: seçtiğin yaratığın ya da hammaddenin haritada nerede bulunduğunu gösterir";
        Pressed += Open;
        ShowCount();
    }

    private void ShowCount()
    {
        var on = _creatures.Count + _materials.Count;
        Text = on > 0 ? $"Filtre ({on})" : "Filtre";
        Modulate = on > 0 ? UiStyle.Amber : Colors.White;
    }

    private void Open()
    {
        if (_popup is not null && IsInstanceValid(_popup)) _popup.QueueFree();
        _popup = null;
        var map = NetworkClient.Instance.CurrentMap ?? MapCatalog.Default;
        var popup = new PopupPanel();
        _popup = popup;
        var column = UiKit.Column(2);
        column.CustomMinimumSize = new Vector2(190, 0);

        column.AddChild(UiKit.Label("Yaratıklar (haritanın her yerinde)", 12, UiStyle.TextDim));
        foreach (var kind in MapContents.Creatures(map).Select(c => c.Type).Distinct())
            column.AddChild(Check(ShipCatalog.Get(kind).Name, CreatureColor, _creatures.Contains(kind),
                on => Toggle(_creatures, kind, on)));

        var crystals = MapContents.OreRegions(map).SelectMany(r => r.Crystals.Select(c => c.Type));
        var materials = crystals.Concat(MapContents.CreatureMaterials(map)).Distinct().ToList();
        if (materials.Count > 0)
        {
            column.AddChild(new HSeparator());
            column.AddChild(UiKit.Label("Hammaddeler", 12, UiStyle.TextDim));
            foreach (var material in materials)
                column.AddChild(Check(MaterialCatalog.Get(material).Name, MaterialsWindow.ColorOf(material),
                    _materials.Contains(material), on => Toggle(_materials, material, on)));
        }
        column.AddChild(new HSeparator());
        column.AddChild(UiKit.Button("Hepsini kapat", () =>
        {
            _creatures.Clear();
            _materials.Clear();
            ShowCount();
            Changed?.Invoke();
            popup.Hide();
        }, 24));

        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            CustomMinimumSize = new Vector2(200, Math.Min(360, 24 * (column.GetChildCount() + 1))),
        };
        scroll.AddChild(column);
        popup.AddChild(scroll);
        AddChild(popup);
        var at = GetScreenPosition() + new Vector2(Size.X, Size.Y + 2) - new Vector2(214, 0);
        popup.Position = new Vector2I((int)at.X, (int)at.Y);
        // Closed, the list is freed: the field must not keep the freed popup, or the next press would fail on it.
        popup.PopupHide += () =>
        {
            if (_popup == popup) _popup = null;
            popup.QueueFree();
        };
        popup.Popup();
    }

    private static CheckBox Check(string text, Color color, bool on, Action<bool> toggled)
    {
        var check = new CheckBox { Text = text, ButtonPressed = on, FocusMode = FocusModeEnum.None };
        check.AddThemeFontSizeOverride("font_size", 12);
        check.AddThemeColorOverride("font_color", color);
        check.AddThemeColorOverride("font_pressed_color", color);
        check.AddThemeColorOverride("font_hover_color", color.Lightened(0.2f));
        check.AddThemeColorOverride("font_hover_pressed_color", color.Lightened(0.2f));
        check.Toggled += pressed => toggled(pressed);
        return check;
    }

    private void Toggle<T>(HashSet<T> set, T item, bool on)
    {
        if (on) set.Add(item);
        else set.Remove(item);
        ShowCount();
        Changed?.Invoke();
    }
}
