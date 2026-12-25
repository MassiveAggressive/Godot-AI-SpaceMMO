using System;
using Godot;

namespace SpaceMMO.Client.UI;

/// <summary>A place on the star chart in layout units. In doubles: a moon close up is a hundred thousand times smaller
/// than its system, too fine for a <see cref="Vector2"/>.</summary>
public readonly record struct ChartPoint(double X, double Y)
{
    public static implicit operator ChartPoint(Vector2 point) => new(point.X, point.Y);

    public static ChartPoint operator +(ChartPoint a, ChartPoint b) => new(a.X + b.X, a.Y + b.Y);
    public static ChartPoint operator -(ChartPoint a, ChartPoint b) => new(a.X - b.X, a.Y - b.Y);
    public static ChartPoint operator *(ChartPoint a, double factor) => new(a.X * factor, a.Y * factor);
    public static ChartPoint operator /(ChartPoint a, double factor) => new(a.X / factor, a.Y / factor);

    public double Length => Math.Sqrt(X * X + Y * Y);

    public ChartPoint Lerp(ChartPoint to, double way) => this + (to - this) * way;

    public ChartPoint Rotated(double angle)
    {
        var (sin, cos) = Math.SinCos(angle);
        return new ChartPoint(X * cos - Y * sin, X * sin + Y * cos);
    }

    /// <summary>For the screen, or where fineness does not matter.</summary>
    public Vector2 ToVector() => new((float)X, (float)Y);
}
