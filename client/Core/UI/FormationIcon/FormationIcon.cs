using System.Collections.Generic;
using Godot;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The icon of a drone formation, drawn from its places: the ship as a small triangle in the middle (nose up) and a
/// dot for each of ten drones. White, so a slot or a card tints it. Made once per formation.
/// </summary>
public static class FormationIcon
{
    private const int Size = 64;
    /// <summary>Metres from the ship to the icon's edge.</summary>
    private const float Reach = 13f;
    private const float DotRadius = 3.8f;

    private static readonly Dictionary<FormationType, Texture2D> Cache = new();
    private static int _cacheVersion = -1;

    public static Texture2D Of(FormationType type)
    {
        if (_cacheVersion != FormationLayouts.Version) // hand-made layouts changed: draw again
        {
            Cache.Clear();
            _cacheVersion = FormationLayouts.Version;
        }
        if (Cache.TryGetValue(type, out var cached)) return cached;
        var dots = new List<Vector2>(DroneFormation.Layout(type, HangarRules.MaxDronesPerShip));

        var image = Image.CreateEmpty(Size, Size, false, Image.Format.Rgba8);
        var scale = (Size / 2f - DotRadius - 1f) / Reach;
        var centre = new Vector2(Size / 2f, Size / 2f);
        // Screen y grows downwards: forward (+y) is up.
        var points = dots.ConvertAll(d => centre + new Vector2(d.X, -d.Y) * scale);
        Vector2 nose = centre + new Vector2(0, -6.5f), left = centre + new Vector2(-4.5f, 5f), right = centre + new Vector2(4.5f, 5f);
        for (var py = 0; py < Size; py++)
            for (var px = 0; px < Size; px++)
            {
                var p = new Vector2(px + 0.5f, py + 0.5f);
                var alpha = 0f;
                foreach (var dot in points) alpha = Mathf.Max(alpha, Mathf.Clamp(DotRadius + 0.5f - p.DistanceTo(dot), 0f, 1f));
                alpha = Mathf.Max(alpha, 0.75f * Mathf.Clamp(0.5f - TriangleDistance(p, nose, left, right), 0f, 1f));
                if (alpha > 0) image.SetPixel(px, py, new Color(1, 1, 1, alpha));
            }
        return Cache[type] = ImageTexture.CreateFromImage(image);
    }

    /// <summary>Signed distance from <paramref name="p"/> to the triangle's edges: negative inside (clockwise or not).</summary>
    private static float TriangleDistance(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        var outside = float.MinValue;
        foreach (var (from, to) in new[] { (a, b), (b, c), (c, a) })
        {
            var edge = (to - from).Normalized();
            var normal = new Vector2(edge.Y, -edge.X);
            if (normal.Dot((a + b + c) / 3f - from) > 0) normal = -normal; // point outwards
            outside = Mathf.Max(outside, normal.Dot(p - from));
        }
        return outside;
    }
}
