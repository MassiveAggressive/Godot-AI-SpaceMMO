using System;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The way of the star chart's view from one place to another when both are seen from very near: it draws back until both
/// would fit, crosses over and goes in again, all at an even pace for the eye (after van Wijk and Nuij, "Smooth and
/// efficient zooming and panning").
/// </summary>
public sealed class ChartFlight
{
    /// <summary>How readily it draws back rather than slide across.</summary>
    private const double Rho = 1.3;

    private readonly ChartPoint _from, _to;
    private readonly double _fromWidth, _toWidth, _distance;

    /// <param name="fromWidth">The width of the view in layout units at the start.</param>
    public ChartFlight(ChartPoint from, double fromWidth, ChartPoint to, double toWidth)
    {
        (_from, _fromWidth, _to, _toWidth) = (from, fromWidth, to, toWidth);
        _distance = (to - from).Length;
        Length = Straight ? Math.Abs(Math.Log(toWidth / fromWidth)) / Rho : (Turn(toWidth, fromWidth, -1) - Turn(fromWidth, toWidth, 1)) / Rho;
    }

    /// <summary>How long the way seems; the time it takes should go with it.</summary>
    public double Length { get; }

    /// <summary>Nothing to cross over: only in or out.</summary>
    private bool Straight => _distance < 1e-6 * Math.Min(_fromWidth, _toWidth);

    /// <summary>The view at <paramref name="way"/> (0..1).</summary>
    public (ChartPoint Center, double Width) At(double way)
    {
        if (way <= 0) return (_from, _fromWidth);
        if (way >= 1) return (_to, _toWidth);
        if (Straight) return (_from.Lerp(_to, way), _fromWidth * Math.Pow(_toWidth / _fromWidth, way));
        // Each half is reckoned from its own end: from the other one the digits would run out before it gets there.
        var back = way > 0.5;
        var (near, far, width, other) = back ? (_to, _from, _toWidth, _fromWidth) : (_from, _to, _fromWidth, _toWidth);
        var start = Turn(width, other, 1);
        var now = Rho * Length * (back ? 1 - way : way) + start;
        var gone = width / (Rho * Rho) * (Math.Cosh(start) * Math.Tanh(now) - Math.Sinh(start));
        return (near.Lerp(far, gone / _distance), width * Math.Cosh(start) / Math.Cosh(now));
    }

    private double Turn(double width, double other, int direction)
    {
        var across = Rho * Rho * _distance;
        return -direction * Math.Asinh((other * other - width * width + across * across) / (2 * width * across));
    }
}
