using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Net;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The log book (N): what happened to the pilot lately, newest first, each line with the time it happened. It keeps
/// what the gain lines on top of the screen showed (experience, credits, Eter, collected materials) and the creatures
/// the pilot or its pet destroyed. Kept on this computer per pilot in <c>user://logbook.cfg</c>, at most
/// <see cref="MaxEntries"/> lines (older ones are dropped); saved half a minute after a change and when the game closes.
/// </summary>
[GlobalClass]
public partial class LogBookWindow : HudWindow
{
    public const int MaxEntries = 100;
    private const string FilePath = "user://logbook.cfg";
    private const double SaveDelaySeconds = 30.0; // writing the file takes a few ms: not after every kill

    private readonly List<Entry> _entries = new();
    private VBoxContainer _lines = null!;
    private Label _empty = null!;
    private string? _pilot;
    private double _saveIn = -1;
    private bool _dirty;

    private readonly record struct Entry(DateTime Time, string Text, Color Color)
    {
        public string Save() => $"{Time:O}\t{Color.ToHtml()}\t{Text}";

        public static Entry? Load(string line)
        {
            var parts = line.Split('\t', 3);
            if (parts.Length != 3 || !DateTime.TryParse(parts[0], null, System.Globalization.DateTimeStyles.RoundtripKind, out var time))
                return null;
            return new Entry(time, parts[2], Color.FromHtml(parts[1]));
        }
    }

    public override void _Ready()
    {
        base._Ready();
        var body = Frame.GetNode<Control>("Body");
        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        body.AddChild(scroll);
        _lines = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _lines.AddThemeConstantOverride("separation", 2);
        scroll.AddChild(_lines);
        _empty = new Label { Text = "Henüz kayıt yok.", Modulate = new Color(1, 1, 1, 0.6f) };
        _lines.AddChild(_empty);
        NetworkClient.Instance.Joined += _ => SwitchPilot(NetworkClient.Instance.Welcome?.PilotName);
        SwitchPilot(NetworkClient.Instance.Welcome?.PilotName);
    }

    public override void _ExitTree()
    {
        Save();
        base._ExitTree();
    }

    /// <summary>Writes a line into the log book (now), dropping the oldest past <see cref="MaxEntries"/>.</summary>
    public void Add(string text, Color color)
    {
        _entries.Add(new Entry(DateTime.Now, text, color));
        if (_entries.Count > MaxEntries) _entries.RemoveRange(0, _entries.Count - MaxEntries);
        _dirty = true;
        if (_saveIn < 0) _saveIn = SaveDelaySeconds;
        if (!Visible) return;
        // Only the new line: the whole list takes several ms to build.
        _empty.Visible = false;
        var row = Row(_entries[^1]);
        _lines.AddChild(row);
        _lines.MoveChild(row, _empty.GetIndex() + 1);
        if (_lines.GetChildCount() > MaxEntries + 1) _lines.GetChild(-1).QueueFree();
    }

    protected override void OnOpened() => Rebuild();

    public override void _Process(double delta)
    {
        if (_saveIn < 0) return;
        _saveIn -= delta;
        if (_saveIn <= 0) Save();
    }

    /// <summary>Another pilot logged in (or the first): saves the last one's lines and shows this one's.</summary>
    private void SwitchPilot(string? pilot)
    {
        if (pilot == _pilot) return;
        Save();
        _pilot = pilot;
        _entries.Clear();
        if (pilot is not null)
        {
            var file = new ConfigFile();
            if (file.Load(FilePath) == Error.Ok && file.HasSectionKey("pilots", pilot))
                _entries.AddRange(file.GetValue("pilots", pilot).AsStringArray()
                    .Select(Entry.Load).OfType<Entry>().TakeLast(MaxEntries));
        }
        if (Visible) Rebuild();
    }

    private void Save()
    {
        _saveIn = -1;
        if (!_dirty || _pilot is null) return;
        _dirty = false;
        var file = new ConfigFile();
        file.Load(FilePath); // keeps the other pilots' lines; a missing file starts empty
        file.SetValue("pilots", _pilot, _entries.Select(entry => entry.Save()).ToArray());
        var error = file.Save(FilePath);
        if (error != Error.Ok) GD.PushWarning($"Could not save the log book: {error}.");
    }

    private void Rebuild()
    {
        foreach (var child in _lines.GetChildren())
        {
            if (child == _empty) continue;
            _lines.RemoveChild(child);
            child.QueueFree();
        }
        _empty.Visible = _entries.Count == 0;
        for (var i = _entries.Count - 1; i >= 0; i--) _lines.AddChild(Row(_entries[i])); // newest first
    }

    private static HBoxContainer Row(Entry entry)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        var time = new Label
        {
            Text = entry.Time.Date == DateTime.Today ? entry.Time.ToString("HH:mm:ss") : entry.Time.ToString("dd.MM HH:mm"),
            Modulate = new Color(1, 1, 1, 0.55f),
        };
        var text = new Label
        {
            Text = entry.Text,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        text.AddThemeColorOverride("font_color", entry.Color);
        row.AddChild(time);
        row.AddChild(text);
        return row;
    }
}
