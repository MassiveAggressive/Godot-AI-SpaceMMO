using System;
using System.Collections.Generic;
using Godot;
using SpaceMMO.Client.Space;

namespace SpaceMMO.Client.Dev;

/// <summary>
/// Editor-only model showroom: cycles the player's ship through the local test models in <see cref="Folder"/>
/// (PageUp / PageDown or the on-screen arrows). Only the look changes; the server, stats and shop know nothing of
/// it. The folder is git-ignored and never shipped: outside the editor, or without the folder, the node removes
/// itself. The last choice is kept in <see cref="SettingsPath"/>.
/// </summary>
[GlobalClass]
public partial class ModelShowroom : CanvasLayer
{
    private const string Folder = "res://Assets/_Reference/Showroom";
    private const string SettingsPath = "user://dev_showroom.cfg";

    [Export] public EntityManager Entities { get; set; } = null!;

    private readonly List<string> _paths = [];
    private readonly Dictionary<string, PackedScene> _scenes = [];
    /// <summary>Index into <see cref="_paths"/>; -1 shows the ship's own model.</summary>
    private int _index = -1;
    private ShipView? _shownOn;
    private Label _label = null!;

    public override void _Ready()
    {
        if (!OS.HasFeature("editor") || !DirAccess.DirExistsAbsolute(Folder))
        {
            QueueFree();
            return;
        }
        foreach (var file in DirAccess.GetFilesAt(Folder))
            if (file.EndsWith(".glb", StringComparison.OrdinalIgnoreCase))
                _paths.Add($"{Folder}/{file}");
        if (_paths.Count == 0)
        {
            QueueFree();
            return;
        }
        _paths.Sort(StringComparer.Ordinal);
        BuildPanel();
        _index = _paths.IndexOf(LoadChoice());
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
        var panel = new PanelContainer
        {
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            OffsetTop = 8,
            GrowHorizontal = Control.GrowDirection.Both,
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
        panel.AddChild(row);
        AddChild(panel);
    }

    private void UpdateLabel()
    {
        _label.Text = _index < 0
            ? $"Showroom: kendi modeli  (0/{_paths.Count})"
            : $"Showroom: {_paths[_index].GetFile().GetBaseName()}  ({_index + 1}/{_paths.Count})";
        _label.TooltipText = _label.Text;
    }

    private string LoadChoice()
    {
        var config = new ConfigFile();
        return config.Load(SettingsPath) == Error.Ok ? (string)config.GetValue("showroom", "model", "") : "";
    }

    private void SaveChoice()
    {
        var config = new ConfigFile();
        config.SetValue("showroom", "model", _index < 0 ? "" : _paths[_index]);
        config.Save(SettingsPath);
    }
}
