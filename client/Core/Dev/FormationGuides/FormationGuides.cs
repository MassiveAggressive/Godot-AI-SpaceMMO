using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SpaceMMO.Client.Dev;

/// <summary>
/// Alignment helpers for the formation editor. Anchors are the other drones and the ship's centre; a drone lines up
/// with them when it has the same X, the same Y, or lies on the line through two of them. <see cref="Snap"/> pulls
/// a dragged drone onto such lines, <see cref="Find"/> lists the ones it is on (to draw them). Angles are compass
/// angles from a reference point: 0° straight ahead (the ship's nose), growing clockwise.
/// </summary>
public static class FormationGuides
{
    /// <summary>Within this many metres a drone counts as lined up (and the guide is drawn).</summary>
    public const float Exact = 0.02f;
    /// <summary>Two anchors closer than this make no slanted line (its direction would be noise).</summary>
    private const float ShortestLine = 0.5f;
    /// <summary>Slanted lines pull from closer than straight ones, so dragging among many drones stays calm.</summary>
    private const float SlantedPull = 0.6f;

    /// <summary>The compass angle (degrees, 0..360) of <paramref name="offset"/>: 0° forward, 90° right.</summary>
    public static float Compass(Vector2 offset) =>
        Mathf.PosMod(Mathf.RadToDeg(Mathf.Atan2(offset.X, offset.Y)), 360f);

    /// <summary>The unit vector pointing at compass angle <paramref name="degrees"/>.</summary>
    public static Vector2 Direction(float degrees)
    {
        var radians = Mathf.DegToRad(degrees);
        return new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
    }

    /// <summary><paramref name="offset"/> turned clockwise by <paramref name="degrees"/> (the way compass angles grow).</summary>
    public static Vector2 Turn(Vector2 offset, float degrees)
    {
        var radians = Mathf.DegToRad(degrees);
        var (sin, cos) = (Mathf.Sin(radians), Mathf.Cos(radians));
        return new Vector2(offset.X * cos + offset.Y * sin, -offset.X * sin + offset.Y * cos);
    }

    /// <summary>
    /// <paramref name="place"/> with its angle and distance from <paramref name="origin"/> rounded to the steps
    /// (0 leaves that one as it is).
    /// </summary>
    public static Vector2 Polar(Vector2 place, Vector2 origin, float angleStep, float distanceStep)
    {
        var offset = place - origin;
        var distance = offset.Length();
        if (distance < 0.001f) return place;
        var angle = Compass(offset);
        if (angleStep > 0) angle = Mathf.Snapped(angle, angleStep);
        if (distanceStep > 0) distance = Mathf.Max(distanceStep, Mathf.Snapped(distance, distanceStep));
        return origin + Direction(angle) * distance;
    }

    /// <summary>
    /// Pulls <paramref name="place"/> onto the nearest guides within <paramref name="reach"/> metres: an anchor's X
    /// and/or Y, or the line through two anchors (where it crosses an X or Y line when both are near). Tells which
    /// coordinates the guides fixed, so the caller snaps only the others to its grid.
    /// </summary>
    public static (Vector2 Place, bool LockedX, bool LockedY) Snap(Vector2 place, IReadOnlyList<Vector2> anchors, float reach)
    {
        var x = Nearest(place.X, anchors.Select(a => a.X), reach);
        var y = Nearest(place.Y, anchors.Select(a => a.Y), reach);
        if (x is { } bothX && y is { } bothY) return (new Vector2(bothX, bothY), true, true);
        var line = NearestLine(place, anchors, reach * SlantedPull);
        if (x is { } onX)
        {
            if (line is { } slanted && Mathf.Abs(slanted.Direction.X) > 0.05f)
            {
                var cross = slanted.Point + slanted.Direction * ((onX - slanted.Point.X) / slanted.Direction.X);
                if (cross.DistanceTo(place) < reach) return (cross, true, true);
            }
            return (new Vector2(onX, place.Y), true, false);
        }
        if (y is { } onY)
        {
            if (line is { } slanted && Mathf.Abs(slanted.Direction.Y) > 0.05f)
            {
                var cross = slanted.Point + slanted.Direction * ((onY - slanted.Point.Y) / slanted.Direction.Y);
                if (cross.DistanceTo(place) < reach) return (cross, true, true);
            }
            return (new Vector2(place.X, onY), false, true);
        }
        if (line is { } only)
            return (only.Point + only.Direction * (place - only.Point).Dot(only.Direction), true, true);
        return (place, false, false);
    }

    /// <summary>The guides <paramref name="place"/> is on: the same X, the same Y, and slanted lines through two anchors.</summary>
    public static List<FormationGuide> Find(Vector2 place, IReadOnlyList<Vector2> anchors)
    {
        var guides = new List<FormationGuide>();
        AddGuide(guides, place, anchors.Where(a => Mathf.Abs(a.X - place.X) < Exact).ToArray());
        AddGuide(guides, place, anchors.Where(a => Mathf.Abs(a.Y - place.Y) < Exact).ToArray());

        var covered = new HashSet<(int, int)>();
        for (var i = 0; i < anchors.Count; i++)
        for (var j = i + 1; j < anchors.Count; j++)
        {
            if (covered.Contains((i, j)) || Slanted(anchors[i], anchors[j]) is not { } direction) continue;
            if (Mathf.Abs(direction.Cross(place - anchors[i])) >= Exact) continue;
            var on = Enumerable.Range(0, anchors.Count)
                .Where(k => Mathf.Abs(direction.Cross(anchors[k] - anchors[i])) < Exact).ToArray();
            foreach (var a in on)
            foreach (var b in on)
                if (a < b) covered.Add((a, b));
            AddGuide(guides, place, on.Select(k => anchors[k]).ToArray());
        }
        return guides;
    }

    private static void AddGuide(List<FormationGuide> guides, Vector2 place, Vector2[] onLine)
    {
        if (onLine.Length == 0) return;
        var points = onLine.Append(place).ToArray();
        var direction = (onLine[0] - place).Normalized();
        if (direction == Vector2.Zero) direction = Vector2.Up;
        var sorted = points.OrderBy(p => p.Dot(direction)).ToArray();
        guides.Add(new FormationGuide(sorted[0], sorted[^1], onLine));
    }

    private static float? Nearest(float value, IEnumerable<float> candidates, float reach)
    {
        float? best = null;
        foreach (var candidate in candidates)
        {
            var gap = Mathf.Abs(candidate - value);
            if (gap >= reach) continue;
            reach = gap;
            best = candidate;
        }
        return best;
    }

    /// <summary>The slanted line through two anchors that passes nearest to <paramref name="place"/> within reach.</summary>
    private static (Vector2 Point, Vector2 Direction)? NearestLine(Vector2 place, IReadOnlyList<Vector2> anchors, float reach)
    {
        (Vector2, Vector2)? best = null;
        for (var i = 0; i < anchors.Count; i++)
        for (var j = i + 1; j < anchors.Count; j++)
        {
            if (Slanted(anchors[i], anchors[j]) is not { } direction) continue;
            // Only near the pair (up to one gap beyond either end), so far-off drones do not tug at random.
            var length = anchors[i].DistanceTo(anchors[j]);
            var along = (place - anchors[i]).Dot(direction);
            if (along < -length || along > 2f * length) continue;
            var gap = Mathf.Abs(direction.Cross(place - anchors[i]));
            if (gap >= reach) continue;
            reach = gap;
            best = (anchors[i], direction);
        }
        return best;
    }

    /// <summary>The direction from <paramref name="a"/> to <paramref name="b"/> if it is a slanted line (not along X or Y).</summary>
    private static Vector2? Slanted(Vector2 a, Vector2 b)
    {
        var offset = b - a;
        if (offset.Length() < ShortestLine) return null;
        var direction = offset.Normalized();
        return Mathf.Abs(direction.X) < 0.01f || Mathf.Abs(direction.Y) < 0.01f ? null : direction;
    }
}
