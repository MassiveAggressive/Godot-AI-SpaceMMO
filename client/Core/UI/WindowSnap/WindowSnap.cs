using System.Collections.Generic;
using Godot;

namespace SpaceMMO.Client.UI;

/// <summary>
/// Where windows catch when they are let go after a drag or a resize: the edges of the area they live in and the edges of the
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

    /// <summary>
    /// A small open arrowhead that shows a line an edge would catch: its tip is at <paramref name="Tip"/>, just short of
    /// the line, and points <paramref name="Way"/>.
    /// </summary>
    public readonly record struct Mark(Vector2 Tip, Vector2 Way)
    {
        /// <summary>How far (px) the arms go back from the tip, and to each side.</summary>
        private const float Back = 5f, Aside = 5f;

        public Vector2[] Points => [Tip - Way * Back + Way.Orthogonal() * Aside, Tip, Tip - Way * Back - Way.Orthogonal() * Aside];
    }

    /// <summary>The marks' tips stay this far (px) from the line, so that two that meet can be told apart.</summary>
    private const float MarkGap = 3f;

    /// <summary>How far <paramref name="rect"/> has to go for its edges to catch what is near them (0: nothing near).</summary>
    public static Vector2 Move(Rect2 rect, IReadOnlyList<Rect2> others, Vector2 area, List<Mark> marks)
    {
        var offset = Vector2.Zero;
        for (var axis = 0; axis < 2; axis++)
        {
            var near = Nearest(-1, axis, rect, others, area);
            var far = Nearest(1, axis, rect, others, area);
            var best = near is { } n && (far is not { } f || Mathf.Abs(n.Offset) <= Mathf.Abs(f.Offset)) ? near : far;
            if (best is not { } caught) continue;
            offset[axis] = caught.Offset;
            marks.AddRange(caught.Marks);
        }
        return offset;
    }

    /// <summary>
    /// How far one edge of <paramref name="rect"/> has to go to catch a line (0: none near): along
    /// <paramref name="axis"/>, the left or upper one (<paramref name="side"/> -1) or the right or lower one (1).
    /// </summary>
    public static float Edge(int side, int axis, Rect2 rect, IReadOnlyList<Rect2> others, Vector2 area, List<Mark> marks)
    {
        if (Nearest(side, axis, rect, others, area) is not { } caught) return 0f;
        marks.AddRange(caught.Marks);
        return caught.Offset;
    }

    private static (float Offset, Mark[] Marks)? Nearest(int side, int axis, Rect2 rect, IReadOnlyList<Rect2> others, Vector2 area)
    {
        var edge = side < 0 ? rect.Position[axis] : rect.End[axis];
        var across = 1 - axis;
        (float Offset, Mark[] Marks)? best = null;
        Try(0f, null, 0);
        Try(area[axis], null, 0);
        foreach (var other in others)
        {
            // Only windows beside this one: a line far away would catch it for no visible reason.
            if (rect.Position[across] > other.End[across] + Distance || rect.End[across] < other.Position[across] - Distance) continue;
            Try(other.Position[axis], other, -1);
            Try(other.End[axis], other, 1);
        }
        return best;

        void Try(float line, Rect2? other, int otherSide)
        {
            var offset = line - edge;
            if (Mathf.Abs(offset) > Distance || (best is { } b && Mathf.Abs(b.Offset) <= Mathf.Abs(offset))) return;
            if (other is not { } beside)
            {
                best = (offset, [At(line, rect.GetCenter()[across], side)]);
                return;
            }
            // Side by side the two marks meet; windows only level with each other have one each.
            var from = Mathf.Max(rect.Position[across], beside.Position[across]);
            var to = Mathf.Min(rect.End[across], beside.End[across]);
            var shared = to - from > Distance * 2;
            best = (offset,
            [
                At(line, shared ? (from + to) / 2 : rect.GetCenter()[across], side),
                At(line, shared ? (from + to) / 2 : beside.GetCenter()[across], otherSide),
            ]);
        }

        Mark At(float line, float along, int way) => axis == 0
            ? new Mark(new Vector2(line - way * MarkGap, along), new Vector2(way, 0))
            : new Mark(new Vector2(along, line - way * MarkGap), new Vector2(0, way));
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
