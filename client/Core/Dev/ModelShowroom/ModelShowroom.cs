using System;
using System.Collections.Generic;
using Godot;
using SpaceMMO.Client.Space;

namespace SpaceMMO.Client.Dev;

/// <summary>
/// Editor-only model showroom: cycles the player's ship through the project's models that no ship type uses yet
/// (<see cref="ProjectModels"/>) and the local test models in <see cref="Folder"/> (PageUp / PageDown or the on-screen
/// arrows; the panel at the top folds away). Only the look changes; the server, stats and shop know nothing of it.
/// The folder is git-ignored and may be missing; outside the editor the node removes itself. The last choice is kept
/// in <see cref="SettingsPath"/>.
/// </summary>
[GlobalClass]
public partial class ModelShowroom : CanvasLayer
{
    private const string Folder = "res://Assets/_Reference/Showroom";
    private const string SettingsPath = "user://dev_showroom.cfg";

    private const string El1 = "res://Assets/Weapons/EL1/EL1.glb";
    /// <summary>A ship's weapon seats are empty nodes named "Silah_01", "Silah_02"...; a weapon stands on one with no offset.</summary>
    private const string SeatPrefix = "Silah_";

    /// <summary>One look to choose. With a <paramref name="Weapon"/>, that model stands on every weapon seat of the ship.</summary>
    private sealed record Entry(string Name, string Path, string? Weapon = null);

    private static readonly Entry[] ProjectModels =
    [
        new("Kama, 10 EL-1 üstte", "res://Assets/Ships/Kama/Kama.glb", El1),
        new("Kama, silahsız", "res://Assets/Ships/Kama/Kama.glb"),
        new("Kama Alt, 10 EL-1 altta", "res://Assets/Ships/KamaAlt/KamaAlt.glb", El1),
        new("Kama Alt, silahsız", "res://Assets/Ships/KamaAlt/KamaAlt.glb"),
        new("Girdap", "res://Assets/Ships/Girdap/Girdap.glb"),
    ];

    [Export] public EntityManager Entities { get; set; } = null!;

    private readonly List<Entry> _entries = [];
    private readonly Dictionary<Entry, PackedScene> _scenes = [];
    /// <summary>Index into <see cref="_entries"/>; -1 shows the ship's own model.</summary>
    private int _index = -1;
    private ShipView? _shownOn;
    private Label _label = null!;
    private PanelContainer _panel = null!;
    private Button _toggle = null!;
    private bool _open = true;

    public override void _Ready()
    {
        if (!OS.HasFeature("editor"))
        {
            QueueFree();
            return;
        }
        _entries.AddRange(ProjectModels);
        if (DirAccess.DirExistsAbsolute(Folder))
        {
            var files = DirAccess.GetFilesAt(Folder);
            Array.Sort(files, StringComparer.Ordinal);
            foreach (var file in files)
                if (file.EndsWith(".glb", StringComparison.OrdinalIgnoreCase))
                    _entries.Add(new Entry(file.GetBaseName(), $"{Folder}/{file}"));
        }
        BuildPanel();
        LoadChoice();
        ShowPanel();
        UpdateLabel();
    }

    public override void _Process(double delta)
    {
        if (Entities.PlayerShip is { } ship && ship != _shownOn) ShowOn(ship);
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true } key) return;
        switch (key.Keycode)
        {
            case Key.Pageup:
                Step(-1);
                break;
            case Key.Pagedown:
                Step(1);
                break;
            default:
                return;
        }
        GetViewport().SetInputAsHandled();
    }

    private void Step(int by)
    {
        // -1 (own model) .. _entries.Count - 1, wrapping around
        var count = _entries.Count + 1;
        _index = ((_index + 1 + by) % count + count) % count - 1;
        SaveChoice();
        UpdateLabel();
        if (Entities.PlayerShip is { } ship) ShowOn(ship);
    }

    private void ShowOn(ShipView ship)
    {
        _shownOn = ship;
        ship.SetModelOverride(_index < 0 ? null : SceneAt(_index));
    }

    private PackedScene? SceneAt(int index)
    {
        var entry = _entries[index];
        if (_scenes.TryGetValue(entry, out var scene)) return scene;
        scene = Load(entry.Path);
        if (scene is not null && entry.Weapon is not null && Load(entry.Weapon) is { } weapon) scene = Armed(scene, weapon);
        return scene is null ? null : _scenes[entry] = scene;
    }

    private static PackedScene? Load(string path)
    {
        var scene = ResourceLoader.Load<PackedScene>(path);
        if (scene is null) GD.PushWarning($"[Showroom] Could not load {path}.");
        return scene;
    }

    /// <summary>The ship's model with the weapon's on each of its weapon seats, as one scene.</summary>
    private static PackedScene Armed(PackedScene ship, PackedScene weapon)
    {
        var root = ship.Instantiate<Node3D>();
        foreach (var seat in root.FindChildren($"{SeatPrefix}*", nameof(Node3D)))
        {
            var mounted = weapon.Instantiate<Node3D>();
            seat.AddChild(mounted);
            mounted.Owner = root; // only owned nodes are packed
        }
        var armed = new PackedScene();
        var error = armed.Pack(root);
        root.Free();
        if (error == Error.Ok) return armed;
        GD.PushWarning($"[Showroom] Could not put the weapons on the ship: {error}.");
        return ship;
    }

    /// <summary>The label's fixed width: the panel keeps its size (and the arrows their place) whatever the name.</summary>
    private const float LabelWidth = 420;

    private void BuildPanel()
    {
        // The panel over a small tab that folds it away.
        var column = new VBoxContainer
        {
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            GrowHorizontal = Control.GrowDirection.Both,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        column.AddThemeConstantOverride("separation", 0);
        _panel = new PanelContainer();
        _toggle = new Button { FocusMode = Control.FocusModeEnum.None, SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        _toggle.AddThemeFontSizeOverride("font_size", 10);
        _toggle.Pressed += () =>
        {
            _open = !_open;
            ShowPanel();
            SaveChoice();
        };
        var row = new HBoxContainer();
        var previous = new Button { Text = "◀", TooltipText = "Önceki model (PageUp)", FocusMode = Control.FocusModeEnum.None };
        var next = new Button { Text = "▶", TooltipText = "Sonraki model (PageDown)", FocusMode = Control.FocusModeEnum.None };
        previous.Pressed += () => Step(-1);
        next.Pressed += () => Step(1);
        _label = new Label
        {
            CustomMinimumSize = new Vector2(LabelWidth, 0),
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        row.AddChild(previous);
        row.AddChild(_label);
        _label.MouseFilter = Control.MouseFilterEnum.Pass; // the full name in the tooltip when it is cut
        row.AddChild(next);
        _panel.AddChild(row);
        column.AddChild(_panel);
        column.AddChild(_toggle);
        AddChild(column);
    }

    private void ShowPanel()
    {
        _panel.Visible = _open;
        _toggle.Text = _open ? "▲" : "▼ Showroom";
        _toggle.TooltipText = _open ? "Showroom'u gizle" : "Showroom'u göster";
    }

    private void UpdateLabel()
    {
        _label.Text = _index < 0
            ? $"Showroom: kendi modeli  (0/{_entries.Count})"
            : $"Showroom: {_entries[_index].Name}  ({_index + 1}/{_entries.Count})";
        _label.TooltipText = _label.Text;
    }

    private void LoadChoice()
    {
        var config = new ConfigFile();
        if (config.Load(SettingsPath) != Error.Ok) return;
        var chosen = (string)config.GetValue("showroom", "model", "");
        _index = _entries.FindIndex(entry => entry.Name == chosen);
        _open = (bool)config.GetValue("showroom", "open", true);
    }

    private void SaveChoice()
    {
        var config = new ConfigFile();
        config.SetValue("showroom", "model", _index < 0 ? "" : _entries[_index].Name);
        config.SetValue("showroom", "open", _open);
        config.Save(SettingsPath);
    }
}
