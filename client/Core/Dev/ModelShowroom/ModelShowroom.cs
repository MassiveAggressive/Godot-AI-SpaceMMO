using System;
using System.Collections.Generic;
using Godot;
using SpaceMMO.Client.Space;

namespace SpaceMMO.Client.Dev;

/// <summary>
/// Editor-only model showroom: cycles the player's ship through the <see cref="TestShips"/> and then the local test
/// models in <see cref="Folder"/> (PageUp / PageDown or the on-screen arrows; the panel at the top folds away). Only the
/// look changes; the server, stats and shop know nothing of it. The folder is git-ignored and may be missing; outside
/// the editor, or without any model, the node removes itself. The last choice is kept in <see cref="SettingsPath"/>.
/// </summary>
[GlobalClass]
public partial class ModelShowroom : CanvasLayer
{
    private const string Folder = "res://Assets/_Reference/Showroom";
    private const string SettingsPath = "user://dev_showroom.cfg";

    /// <summary>
    /// The ships modelled from sketches 1-21, tried out on this branch: folder and file name under Assets/Ships, and
    /// the name shown. Listed in the order of the sketches.
    /// </summary>
    private static readonly (string File, string Name)[] TestShips =
    [
        ("Tolga", "Tolga"), ("Kizak", "Kızak"), ("Zipkin", "Zıpkın"), ("Mors", "Mors"), ("Tekkanat", "Tekkanat"),
        ("Pence", "Pençe"), ("Mantis", "Mantis"), ("Akbaba", "Akbaba"), ("Marti", "Martı"), ("Tirpan", "Tırpan"),
        ("Kirkayak", "Kırkayak"), ("Yabanarisi", "Yaban Arısı"), ("Turna", "Turna"), ("Manta", "Manta"),
        ("Katar", "Katar"), ("Katamaran", "Katamaran"), ("Kanca", "Kanca"), ("Kiskac", "Kıskaç"), ("Pece", "Peçe"),
        ("Kondor", "Kondor"), ("Albatros", "Albatros"),
    ];

    [Export] public EntityManager Entities { get; set; } = null!;

    private readonly List<string> _paths = [];
    /// <summary>The name shown for each of <see cref="_paths"/>.</summary>
    private readonly List<string> _names = [];
    private readonly Dictionary<string, PackedScene> _scenes = [];
    /// <summary>Index into <see cref="_paths"/>; -1 shows the ship's own model.</summary>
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
        for (var i = 0; i < TestShips.Length; i++)
        {
            var path = $"res://Assets/Ships/{TestShips[i].File}/{TestShips[i].File}.glb";
            if (!ResourceLoader.Exists(path)) continue;
            _paths.Add(path);
            _names.Add($"{i + 1:00} {TestShips[i].Name}");
        }
        if (DirAccess.DirExistsAbsolute(Folder))
        {
            var files = new List<string>(DirAccess.GetFilesAt(Folder));
            files.Sort(StringComparer.Ordinal);
            foreach (var file in files)
            {
                if (!file.EndsWith(".glb", StringComparison.OrdinalIgnoreCase)) continue;
                _paths.Add($"{Folder}/{file}");
                _names.Add(file.GetBaseName());
            }
        }
        if (_paths.Count == 0)
        {
            QueueFree();
            return;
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
        // -1 (own model) .. _paths.Count - 1, wrapping around
        var count = _paths.Count + 1;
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
        var path = _paths[index];
        if (_scenes.TryGetValue(path, out var scene)) return scene;
        scene = ResourceLoader.Load<PackedScene>(path);
        if (scene is null)
        {
            GD.PushWarning($"[Showroom] Could not load {path}.");
            return null;
        }
        return _scenes[path] = scene;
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
            ? $"Showroom: kendi modeli  (0/{_paths.Count})"
            : $"Showroom: {_names[_index]}  ({_index + 1}/{_paths.Count})";
        _label.TooltipText = _label.Text;
    }

    private void LoadChoice()
    {
        var config = new ConfigFile();
        if (config.Load(SettingsPath) != Error.Ok) return;
        _index = _paths.IndexOf((string)config.GetValue("showroom", "model", ""));
        _open = (bool)config.GetValue("showroom", "open", true);
    }

    private void SaveChoice()
    {
        var config = new ConfigFile();
        config.SetValue("showroom", "model", _index < 0 ? "" : _paths[_index]);
        config.SetValue("showroom", "open", _open);
        config.Save(SettingsPath);
    }
}
