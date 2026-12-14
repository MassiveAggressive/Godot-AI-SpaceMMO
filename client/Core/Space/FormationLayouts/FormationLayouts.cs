using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.Space;

/// <summary>
/// Hand-made drone layouts: for a formation and a drone count, where each drone sits (metres in the formation's
/// frame, X to the right, Y forward, for a ship of 4.5 m radius). Made with the formation editor
/// (<c>Core/Dev/FormationEditor</c>) and kept in <see cref="Path"/>; a formation and count without one falls back to
/// the built-in places (<see cref="DroneFormation.Layout"/>). In debug builds the file is read again when it changes,
/// so a running game shows each save at once. Only a look: the server never reads it.
/// </summary>
public static class FormationLayouts
{
    public const string Path = "res://Assets/Formations/FormationLayouts.json";
    private const ulong CheckEveryMs = 1000;

    private static Dictionary<(FormationType, int), Vector2[]>? _layouts;
    private static ulong _modified;
    private static ulong _checkedAtMs;

    private static int _version;

    /// <summary>
    /// Goes up each time the layouts change (read again or edited), so users can tell theirs are stale. Asking also
    /// looks for a changed file (at most once a second).
    /// </summary>
    public static int Version
    {
        get
        {
            Refresh();
            return _version;
        }
    }

    /// <summary>The hand-made layout of <paramref name="count"/> drones in <paramref name="type"/>, if there is one.</summary>
    public static Vector2[]? Get(FormationType type, int count)
    {
        Refresh();
        return _layouts!.TryGetValue((type, count), out var places) ? places : null;
    }

    /// <summary>Sets (or with null removes) a layout in memory; <see cref="Save"/> writes them all.</summary>
    public static void Set(FormationType type, int count, Vector2[]? places)
    {
        Refresh();
        if (places is null) _layouts!.Remove((type, count));
        else _layouts![(type, count)] = (Vector2[])places.Clone();
        _version++;
    }

    /// <summary>Writes every layout to <see cref="Path"/> (only where the project folder is writable: the editor).</summary>
    public static Error Save()
    {
        Refresh();
        // Written by hand, one drone per line, so the file reads well in a diff.
        var text = new System.Text.StringBuilder("{\n");
        var formations = new List<FormationType>();
        foreach (var (type, _) in _layouts!.Keys)
            if (!formations.Contains(type)) formations.Add(type);
        formations.Sort();
        for (var f = 0; f < formations.Count; f++)
        {
            text.Append($"\t\"{formations[f]}\": {{\n");
            var counts = _layouts.Keys.Where(key => key.Item1 == formations[f]).Select(key => key.Item2).Order().ToList();
            for (var c = 0; c < counts.Count; c++)
            {
                text.Append($"\t\t\"{counts[c]}\": [\n");
                var places = _layouts[(formations[f], counts[c])];
                for (var i = 0; i < places.Length; i++)
                    text.Append($"\t\t\t[{Number(places[i].X)}, {Number(places[i].Y)}]{(i < places.Length - 1 ? "," : "")}\n");
                text.Append($"\t\t]{(c < counts.Count - 1 ? "," : "")}\n");
            }
            text.Append($"\t}}{(f < formations.Count - 1 ? "," : "")}\n");
        }
        text.Append("}\n");
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(Path.GetBaseDir()));
        using var file = FileAccess.Open(ProjectSettings.GlobalizePath(Path), FileAccess.ModeFlags.Write);
        if (file is null) return FileAccess.GetOpenError();
        file.StoreString(text.ToString());
        file.Close();
        _modified = FileAccess.GetModifiedTime(Path);
        return Error.Ok;
    }

    private static string Number(float value) =>
        System.Math.Round((double)value, 3).ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>Reads the file the first time, and again in debug builds when it changed on disk.</summary>
    private static void Refresh()
    {
        if (_layouts is not null)
        {
            var now = Time.GetTicksMsec();
            if (!OS.IsDebugBuild() || now - _checkedAtMs < CheckEveryMs) return;
            _checkedAtMs = now;
            if (!FileAccess.FileExists(Path) || FileAccess.GetModifiedTime(Path) == _modified) return;
        }
        _layouts = Read();
        _version++;
    }

    private static Dictionary<(FormationType, int), Vector2[]> Read()
    {
        var layouts = new Dictionary<(FormationType, int), Vector2[]>();
        if (!FileAccess.FileExists(Path)) return layouts;
        _modified = FileAccess.GetModifiedTime(Path);
        var parsed = Json.ParseString(FileAccess.GetFileAsString(Path));
        if (parsed.VariantType != Variant.Type.Dictionary)
        {
            GD.PushWarning($"[Formations] {Path} could not be read.");
            return layouts;
        }
        foreach (var (key, value) in parsed.AsGodotDictionary())
        {
            if (!Enum.TryParse<FormationType>(key.AsString(), out var type) || value.VariantType != Variant.Type.Dictionary)
                continue;
            foreach (var (countKey, list) in value.AsGodotDictionary())
            {
                if (!int.TryParse(countKey.AsString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var count)) continue;
                var points = list.AsGodotArray();
                if (points.Count != count) continue; // one place per drone, or it is not used
                var places = new Vector2[count];
                for (var i = 0; i < count; i++)
                {
                    var point = points[i].AsGodotArray();
                    places[i] = new Vector2((float)point[0].AsDouble(), (float)point[1].AsDouble());
                }
                layouts[(type, count)] = places;
            }
        }
        return layouts;
    }
}
