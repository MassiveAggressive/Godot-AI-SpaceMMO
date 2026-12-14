using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace SpaceMMO.Client.Dev;

/// <summary>
/// Draft formations made in the formation editor: a name and, per drone count, where each drone sits (metres, X to
/// the right, Y forward). Kept in <see cref="Path"/>, which the game never reads: a draft becomes a real formation
/// only when it is added to the code (<c>FormationType</c>, <c>FormationCatalog</c>) by hand.
/// </summary>
public static class FormationDrafts
{
    public const string Path = "res://Assets/Formations/DraftFormations.json";

    private static List<(string Name, Dictionary<int, Vector2[]> Layouts)>? _drafts;

    private static List<(string Name, Dictionary<int, Vector2[]> Layouts)> Drafts => _drafts ??= Read();

    public static IReadOnlyList<string> Names => Drafts.Select(d => d.Name).ToList();

    public static bool Exists(string name) => Drafts.Any(d => d.Name == name);

    /// <summary>The layout of <paramref name="count"/> drones in draft <paramref name="name"/>, if it has one.</summary>
    public static Vector2[]? Get(string name, int count) =>
        Find(name) is { } layouts && layouts.TryGetValue(count, out var places) ? places : null;

    /// <summary>Sets (or with null removes) one count's layout of a draft in memory; <see cref="Save"/> writes them.</summary>
    public static void Set(string name, int count, Vector2[]? places)
    {
        if (Find(name) is not { } layouts) return;
        if (places is null) layouts.Remove(count);
        else layouts[count] = (Vector2[])places.Clone();
    }

    public static void Add(string name, Dictionary<int, Vector2[]> layouts) =>
        Drafts.Add((name, layouts.ToDictionary(pair => pair.Key, pair => (Vector2[])pair.Value.Clone())));

    public static void Remove(string name) => Drafts.RemoveAll(d => d.Name == name);

    public static void Rename(string name, string newName)
    {
        var index = Drafts.FindIndex(d => d.Name == name);
        if (index >= 0) Drafts[index] = (newName, Drafts[index].Layouts);
    }

    /// <summary>Writes every draft to <see cref="Path"/>, one drone per line so the file reads well in a diff.</summary>
    public static Error Save()
    {
        var text = new System.Text.StringBuilder("{\n");
        for (var d = 0; d < Drafts.Count; d++)
        {
            var (name, layouts) = Drafts[d];
            text.Append($"\t{Json.Stringify(name)}: {{\n");
            var counts = layouts.Keys.Order().ToList();
            for (var c = 0; c < counts.Count; c++)
            {
                text.Append($"\t\t\"{counts[c]}\": [\n");
                var places = layouts[counts[c]];
                for (var i = 0; i < places.Length; i++)
                    text.Append($"\t\t\t[{Number(places[i].X)}, {Number(places[i].Y)}]{(i < places.Length - 1 ? "," : "")}\n");
                text.Append($"\t\t]{(c < counts.Count - 1 ? "," : "")}\n");
            }
            text.Append($"\t}}{(d < Drafts.Count - 1 ? "," : "")}\n");
        }
        text.Append("}\n");
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(Path.GetBaseDir()));
        using var file = FileAccess.Open(ProjectSettings.GlobalizePath(Path), FileAccess.ModeFlags.Write);
        if (file is null) return FileAccess.GetOpenError();
        file.StoreString(text.ToString());
        return Error.Ok;
    }

    private static Dictionary<int, Vector2[]>? Find(string name) =>
        Drafts.FirstOrDefault(d => d.Name == name).Layouts;

    private static string Number(float value) =>
        System.Math.Round((double)value, 3).ToString("0.###", CultureInfo.InvariantCulture);

    private static List<(string, Dictionary<int, Vector2[]>)> Read()
    {
        var drafts = new List<(string, Dictionary<int, Vector2[]>)>();
        if (!FileAccess.FileExists(Path)) return drafts;
        var parsed = Json.ParseString(FileAccess.GetFileAsString(Path));
        if (parsed.VariantType != Variant.Type.Dictionary)
        {
            GD.PushWarning($"[Formations] {Path} could not be read.");
            return drafts;
        }
        foreach (var (key, value) in parsed.AsGodotDictionary())
        {
            if (value.VariantType != Variant.Type.Dictionary) continue;
            var layouts = new Dictionary<int, Vector2[]>();
            foreach (var (countKey, list) in value.AsGodotDictionary())
            {
                if (!int.TryParse(countKey.AsString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var count)) continue;
                var points = list.AsGodotArray();
                if (points.Count != count) continue;
                var places = new Vector2[count];
                for (var i = 0; i < count; i++)
                {
                    var point = points[i].AsGodotArray();
                    places[i] = new Vector2((float)point[0].AsDouble(), (float)point[1].AsDouble());
                }
                layouts[count] = places;
            }
            drafts.Add((key.AsString(), layouts));
        }
        return drafts;
    }
}
