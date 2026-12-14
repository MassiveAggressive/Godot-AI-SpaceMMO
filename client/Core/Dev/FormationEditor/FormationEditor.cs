using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.Dev;

/// <summary>
/// Development tool for laying out drone formations by hand (opened from the editor's "Sunucu" panel). Pick a
/// formation and a drone count, drag the drones on the board or type their coordinates (metres, X to the right,
/// Y forward from the ship's centre, for a ship of goliath_solace's size). Every change is written to
/// <see cref="FormationLayouts.Path"/> at once, so a game running beside it shows it within a second. "Yerleşiğe
/// Döndür" deletes the hand-made layout of that count, bringing back the built-in places; Ctrl+Z undoes.
/// </summary>
[GlobalClass]
public partial class FormationEditor : Control
{
    private static readonly (string Name, float Step)[] Snaps =
        [("Serbest", 0f), ("0,1 m", 0.1f), ("0,25 m", 0.25f), ("0,5 m", 0.5f), ("1 m", 1f)];

    private readonly List<(FormationType Formation, int Count, Vector2[]? Places)> _undo = new();
    private OptionButton _formations = null!;
    private OptionButton _counts = null!;
    private FormationCanvas _canvas = null!;
    private SpinBox _x = null!;
    private SpinBox _y = null!;
    private Label _selected = null!;
    private Label _status = null!;
    private bool _showingSelection;
    /// <summary>The layout as it was before the edit going on now (for undo).</summary>
    private Vector2[]? _before;

    private FormationType Formation => FormationCatalog.All[_formations.Selected];
    private int Count => _counts.Selected + 1;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var back = new ColorRect { Color = new Color(0.08f, 0.09f, 0.12f) };
        back.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(back);
        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 10);
        AddChild(margin);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 8);
        margin.AddChild(column);

        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 8);
        top.AddChild(new Label { Text = "Formasyon" });
        _formations = new OptionButton();
        foreach (var type in FormationCatalog.All) _formations.AddItem(FormationCatalog.Get(type).Name);
        _formations.ItemSelected += _ => ShowLayout();
        top.AddChild(_formations);
        top.AddChild(new Label { Text = "Dron sayısı" });
        _counts = new OptionButton();
        for (var i = 1; i <= HangarRules.MaxDrones; i++) _counts.AddItem(i.ToString());
        _counts.Selected = HangarRules.MaxDrones - 1;
        _counts.ItemSelected += _ => ShowLayout();
        top.AddChild(_counts);
        top.AddChild(new Label { Text = "Izgara" });
        var snaps = new OptionButton();
        foreach (var (name, _) in Snaps) snaps.AddItem(name);
        snaps.Selected = 2;
        snaps.ItemSelected += index => _canvas.Snap = Snaps[index].Step;
        top.AddChild(snaps);
        var mirror = new CheckBox
        {
            Text = "Ayna",
            ButtonPressed = true,
            TooltipText = "Sürüklenen dronun öbür taraftaki eşi de aynalı olarak gelir",
        };
        mirror.Toggled += on => _canvas.Mirror = on;
        top.AddChild(mirror);
        column.AddChild(top);

        var second = new HBoxContainer();
        second.AddThemeConstantOverride("separation", 8);
        _selected = new Label { CustomMinimumSize = new Vector2(90, 0) };
        second.AddChild(_selected);
        second.AddChild(new Label { Text = "X (sağ)" });
        _x = Coordinate();
        second.AddChild(_x);
        second.AddChild(new Label { Text = "Y (ileri)" });
        _y = Coordinate();
        second.AddChild(_y);
        var undo = new Button { Text = "Geri Al (Ctrl+Z)" };
        undo.Pressed += Undo;
        second.AddChild(undo);
        var reset = new Button
        {
            Text = "Yerleşiğe Döndür",
            TooltipText = "Bu formasyonun bu dron sayısı için elle yapılmış dizilimini siler; oyunun yerleşik dizilimi geri gelir",
        };
        reset.Pressed += Reset;
        second.AddChild(reset);
        _status = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, HorizontalAlignment = HorizontalAlignment.Right };
        second.AddChild(_status);
        column.AddChild(second);

        _canvas = new FormationCanvas { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _canvas.SelectionChanged += ShowSelection;
        _canvas.Edited += OnEdited;
        column.AddChild(_canvas);

        column.AddChild(new Label
        {
            Text = "Dronu sürükle ya da seçip ok tuşlarıyla kaydır. Ölçüler metre; gemi goliath_solace boyunda (6 x 7,9 m), " +
                   "burnu yukarıda. Her değişiklik hemen kaydedilir; açık oyun bir saniye içinde gösterir.",
            Modulate = new Color(1, 1, 1, 0.6f),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        });

        ShowLayout();
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Keycode: Key.Z, CtrlPressed: true })
        {
            Undo();
            GetViewport().SetInputAsHandled();
        }
    }

    private SpinBox Coordinate()
    {
        var box = new SpinBox { MinValue = -40, MaxValue = 40, Step = 0.01, Suffix = "m", CustomMinimumSize = new Vector2(110, 0) };
        box.ValueChanged += _ => OnCoordinateTyped();
        return box;
    }

    /// <summary>Shows the chosen formation and count: the hand-made layout, or the built-in places to start from.</summary>
    private void ShowLayout()
    {
        _canvas.Places = (Vector2[])DroneFormation.Layout(Formation, Count).Clone();
        _canvas.Select(-1);
        _before = (Vector2[])_canvas.Places.Clone();
        ShowStatus();
    }

    private void ShowSelection()
    {
        var index = _canvas.Selected;
        _showingSelection = true;
        _x.Editable = _y.Editable = index >= 0;
        _selected.Text = index >= 0 ? $"Dron {index + 1}" : "Dron seç";
        if (index >= 0)
        {
            _x.Value = _canvas.Places[index].X;
            _y.Value = _canvas.Places[index].Y;
        }
        _showingSelection = false;
    }

    private void OnCoordinateTyped()
    {
        if (_showingSelection || _canvas.Selected < 0) return;
        _canvas.MoveSelected(new Vector2((float)_x.Value, (float)_y.Value), snap: false);
    }

    /// <summary>A drone was moved: keep the old layout for undo and write the new one.</summary>
    private void OnEdited()
    {
        _undo.Add((Formation, Count, FormationLayouts.Get(Formation, Count) is null ? null : _before));
        Store(_canvas.Places);
        _before = (Vector2[])_canvas.Places.Clone();
    }

    private void Reset()
    {
        if (FormationLayouts.Get(Formation, Count) is not { } made) return;
        _undo.Add((Formation, Count, (Vector2[])made.Clone()));
        Store(null);
        ShowLayout();
    }

    private void Undo()
    {
        if (_undo.Count == 0) return;
        var (formation, count, places) = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        _formations.Selected = FormationCatalog.All.ToList().IndexOf(formation);
        _counts.Selected = count - 1;
        Store(places);
        ShowLayout();
    }

    private void Store(Vector2[]? places)
    {
        FormationLayouts.Set(Formation, Count, places);
        var error = FormationLayouts.Save();
        ShowStatus(error == Error.Ok ? null : $"Kaydedilemedi: {error}");
    }

    private void ShowStatus(string? problem = null) =>
        _status.Text = problem ?? (FormationLayouts.Get(Formation, Count) is null
            ? "Yerleşik dizilim (dokununca elle yapılmış olur)"
            : $"Elle yapılmış dizilim, kaydedildi: {FormationLayouts.Path.GetFile()}");
}
