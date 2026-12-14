using System.Collections.Generic;
using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The whole star system on one drawing (in the <see cref="StarSystemWindow"/>): every map of
/// <see cref="MapCatalog"/> as a circle with its code, a line for every pair of linked maps. The shared 4-1 sits in
/// the middle; each faction's maps branch off it (Helion left, Kestrel up, Vanta right), f-1..f-4 on one side and
/// f-5..f-8 on the other; 4-2 and 4-3 lead down. Bases have a ring, the current map is lit, and hovering a map tells
/// what it is.
/// </summary>
[GlobalClass]
public partial class StarSystemMap : Control
{
    /// <summary>Width over height of the drawing, which the window keeps.</summary>
    public static float Aspect => Bounds.Size.X / Bounds.Size.Y;

    private const float NodeRadius = 0.052f; // in layout units
    private static readonly Color LineColor = new(0.45f, 0.58f, 0.75f, 0.55f);
    private static readonly Color SharedColor = new(0.72f, 0.74f, 0.8f);
    private static readonly Color UberColor = new(1f, 0.35f, 0.85f);
    private static readonly Color HereColor = new(0.4f, 1f, 0.55f);

    /// <summary>Where each map sits, in layout units (x right, y up), around 4-1 at the origin.</summary>
    private static readonly Dictionary<int, Vector2> Places = Layout();

    // The layout's extent, with room for the circles.
    private static readonly Rect2 Bounds = Extent();

    private int _hovered;
    private int _shownMap;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Pass;
        ClipContents = true;
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        var here = NetworkClient.Instance.CurrentMap?.Id ?? 0;
        if (here == _shownMap) return;
        _shownMap = here;
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is not InputEventMouseMotion motion) return;
        var hovered = MapAt(motion.Position);
        if (hovered == _hovered) return;
        _hovered = hovered;
        TooltipText = hovered == 0 ? "" : Describe(MapCatalog.Get(hovered));
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), UiStyle.Inset with { A = 0.6f });
        var font = GetThemeDefaultFont();
        var radius = Radius();

        var drawn = new HashSet<(int, int)>();
        foreach (var map in MapCatalog.All)
        foreach (var gate in map.Gates)
        {
            var pair = map.Id < gate.TargetMapId ? (map.Id, gate.TargetMapId) : (gate.TargetMapId, map.Id);
            if (!drawn.Add(pair)) continue;
            DrawLine(ToScreen(Places[pair.Item1]), ToScreen(Places[pair.Item2]), LineColor, 2f, true);
        }

        foreach (var map in MapCatalog.All)
        {
            var center = ToScreen(Places[map.Id]);
            var color = ColorOf(map);
            var here = map.Id == _shownMap;
            DrawCircle(center, radius, (here ? HereColor : color) with { A = here ? 0.45f : 0.22f });
            DrawArc(center, radius, 0, Mathf.Tau, 32, here ? HereColor : color, here ? 2.5f : 1.5f, true);
            if (map.HasStation) DrawArc(center, radius + 4f, 0, Mathf.Tau, 32, color with { A = 0.7f }, 1f, true);
            if (map.Id == _hovered) DrawArc(center, radius + 2f, 0, Mathf.Tau, 32, Colors.White, 1.5f, true);
            var size = Mathf.Clamp((int)(radius * 0.75f), 9, 16);
            var width = font.GetStringSize(map.Name, HorizontalAlignment.Left, -1, size).X;
            DrawString(font, center + new Vector2(-width / 2f, size * 0.36f), map.Name, HorizontalAlignment.Left, -1,
                size, here ? Colors.White : UiStyle.Text);
        }
    }

    /// <summary>The map whose circle is under <paramref name="point"/>, or 0.</summary>
    private int MapAt(Vector2 point)
    {
        var radius = Radius() + 3f;
        foreach (var (id, place) in Places)
            if (ToScreen(place).DistanceTo(point) <= radius) return id;
        return 0;
    }

    private float Scale() => Mathf.Min(Size.X / Bounds.Size.X, Size.Y / Bounds.Size.Y);

    private float Radius() => NodeRadius * Scale();

    /// <summary>Layout units to the control's pixels: fitted and centred, y turned downwards.</summary>
    private Vector2 ToScreen(Vector2 place)
    {
        var scale = Scale();
        var offset = (Size - Bounds.Size * scale) / 2f;
        return offset + new Vector2(place.X - Bounds.Position.X, Bounds.End.Y - place.Y) * scale;
    }

    private static Color ColorOf(MapDefinition map) => map.Owner switch
    {
        Faction.Helion => new Color(1f, 0.78f, 0.3f),
        Faction.Vanta => new Color(0.75f, 0.5f, 1f),
        Faction.Kestrel => new Color(0.35f, 0.9f, 0.85f),
        _ => map.Id == MapCatalog.UberMap ? UberColor : SharedColor,
    };

    /// <summary>What the tooltip says about a map.</summary>
    private static string Describe(MapDefinition map)
    {
        var lines = new List<string> { map.Name };
        if (map.Owner is { } owner) lines.Add(Factions.Name(owner));
        else lines.Add("Ortak bölge");
        if (map.HomeOf is not null) lines.Add("Ana üs: yeni pilotlar burada başlar");
        else if (map.HasStation) lines.Add("Üs: istasyon, hangar ve güvenli bölge");
        if (map.Id == MapCatalog.UberMap) lines.Add("Bütün uber yaratıklar yalnızca burada");
        else if (map.Id == MapCatalog.DeepMap) lines.Add("En güçlü bosslar");
        lines.Add($"Kademe {map.Tier}");
        if (map.Id == NetworkClient.Instance.CurrentMap?.Id) lines.Add("Buradasın");
        return string.Join("\n", lines);
    }

    private static Dictionary<int, Vector2> Layout()
    {
        var places = new Dictionary<int, Vector2>
        {
            [MapCatalog.Crossing] = Vector2.Zero,
            [MapCatalog.UberMap] = new(0f, -0.36f),
            [MapCatalog.DeepMap] = new(0f, -0.64f),
        };
        // Along the faction's branch (d) and across it (p): f-1..f-4 on one side, f-5..f-8 on the other, each laid
        // out the way their gates face.
        var early = new Dictionary<int, Vector2>
        {
            [4] = new(0.30f, 0.09f), [3] = new(0.42f, 0.25f), [2] = new(0.57f, 0.11f), [1] = new(0.80f, 0.13f),
        };
        var late = new Dictionary<int, Vector2>
        {
            [5] = new(0.30f, 0.08f), [6] = new(0.34f, 0.31f), [8] = new(0.57f, 0.08f), [7] = new(0.61f, 0.31f),
        };
        foreach (var faction in Factions.All)
        {
            var (along, across) = faction switch
            {
                Faction.Helion => (new Vector2(-1, 0), new Vector2(0, -1)),
                Faction.Vanta => (new Vector2(1, 0), new Vector2(0, 1)),
                _ => (new Vector2(0, 1), new Vector2(-1, 0)),
            };
            var region = MapCatalog.RegionOf(faction);
            foreach (var (number, at) in early)
                places[MapCatalog.IdOf(region, number)] = along * at.X - across * at.Y;
            foreach (var (number, at) in late)
                places[MapCatalog.IdOf(region, number)] = along * at.X + across * at.Y;
        }
        return places;
    }

    private static Rect2 Extent()
    {
        var rect = new Rect2(Vector2.Zero, Vector2.Zero);
        foreach (var place in Places.Values) rect = rect.Expand(place);
        return rect.Grow(NodeRadius + 0.04f);
    }
}
