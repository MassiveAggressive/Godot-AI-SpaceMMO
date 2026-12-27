using System.Collections.Generic;
using Godot;

namespace SpaceMMO.Client.UI;

/// <summary>
/// Where windows catch while they are dragged or resized: the edges of the area they live in and the edges of the
/// windows beside them (edge to edge, or level with each other). Also how a window's place is carried over when the
/// area changes size. Geometry only, it knows nothing of the windows themselves.
/// </summary>
public static class WindowSnap
{
    /// <summary>An edge catches a line this near (px).</summary>
    public const float Distance = 10f;
    /// <summary>Windows this near to each other (px) are touching (they move together with Shift).</summary>
    private const float TouchDistance = 1.5f;
    /// <summary>A window no farther than this from an edge of the area keeps its distance to it when the area changes.</summary>
    private const float KeepsEdge = 120f;

    /// <summary>A line an edge caught, to be shown: from one point to the other.</summary>
    public readonly record struct Guide(Vector2 From, Vector2 To);

    /// <summary>The position of <paramref name="rect"/> once its edges have caught what is near them.</summary>
    public static Vector2 Move(Rect2 rect, IReadOnlyList<Rect2> others, Vector2 area, List<Guide> guides)
    {
        var position = rect.Position;
        for (var axis = 0; axis < 2; axis++)
        {
            var near = Nearest(rect.Position[axis], axis, rect, others, area);
            var far = Nearest(rect.End[axis], axis, rect, others, area);
            var best = near is { } n && (far is not { } f || Mathf.Abs(n.Offset) <= Mathf.Abs(f.Offset)) ? near : far;
            if (best is not { } caught) continue;
            position[axis] += caught.Offset;
            guides.Add(caught.Guide);
        }
        return position;
    }

    /// <summary>How far the edge of <paramref name="rect"/> at <paramref name="edge"/> has to go to catch a line (0: none near).</summary>
    public static float Edge(float edge, int axis, Rect2 rect, IReadOnlyList<Rect2> others, Vector2 area, List<Guide> guides)
    {
        if (Nearest(edge, axis, rect, others, area) is not { } caught) return 0f;
        guides.Add(caught.Guide);
        return caught.Offset;
    }

    private static (float Offset, Guide Guide)? Nearest(float edge, int axis, Rect2 rect, IReadOnlyList<Rect2> others, Vector2 area)
    {
        (float Offset, Guide Guide)? best = null;
        var across = 1 - axis;
        Try(0f, 0f, area[across]);
        Try(area[axis], 0f, area[across]);
        foreach (var other in others)
        {
            // Only windows beside this one: a line far away would catch it for no visible reason.
            if (rect.Position[across] > other.End[across] + Distance || rect.End[across] < other.Position[across] - Distance) continue;
            var from = Mathf.Min(rect.Position[across], other.Position[across]);
            var to = Mathf.Max(rect.End[across], other.End[across]);
            Try(other.Position[axis], from, to);
            Try(other.End[axis], from, to);
        }
        return best;

        void Try(float line, float from, float to)
        {
            var offset = line - edge;
            if (Mathf.Abs(offset) > Distance || (best is { } b && Mathf.Abs(b.Offset) <= Mathf.Abs(offset))) return;
            best = (offset, axis == 0 ? new Guide(new Vector2(line, from), new Vector2(line, to)) : new Guide(new Vector2(from, line), new Vector2(to, line)));
        }
    }

    /// <summary>Whether two windows sit edge to edge (not one over the other).</summary>
    public static bool Touching(Rect2 a, Rect2 b) => a.Grow(TouchDistance).Intersects(b) && !a.Grow(-TouchDistance).Intersects(b);

    /// <summary><paramref name="rect"/> moved into the area; one larger than it starts at its top left corner.</summary>
    public static Vector2 Inside(Rect2 rect, Vector2 area) => new(
        Mathf.Clamp(rect.Position.X, 0, Mathf.Max(0, area.X - rect.Size.X)),
        Mathf.Clamp(rect.Position.Y, 0, Mathf.Max(0, area.Y - rect.Size.Y)));

    /// <summary>
    /// A place chosen when the area was <paramref name="from"/> big, now that it is <paramref name="to"/>: near an
    /// edge the window keeps its distance to that edge, reaching from edge to edge it still does (if it may be
    /// <paramref name="stretch"/>ed), otherwise it stays in proportion.
    /// </summary>
    public static Rect2 Adapt(Rect2 rect, Vector2 from, Vector2 to, bool stretch)
    {
        if (from == to || from.X < 1 || from.Y < 1) return rect;
        var (position, size) = (rect.Position, rect.Size);
        for (var axis = 0; axis < 2; axis++)
        {
            var near = rect.Position[axis];
            var far = from[axis] - rect.End[axis];
            if (stretch && near <= 1f && far <= 1f)
            {
                (position[axis], size[axis]) = (0f, to[axis]);
                continue;
            }
            if (near <= KeepsEdge && near <= far) continue;
            position[axis] = far <= KeepsEdge
                ? to[axis] - far - size[axis]
                : Mathf.Round((to[axis] - size[axis]) * near / Mathf.Max(1f, near + far));
        }
        return new Rect2(position, size);
    }
}
