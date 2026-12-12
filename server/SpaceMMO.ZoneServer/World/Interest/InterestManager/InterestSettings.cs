namespace SpaceMMO.ZoneServer;

/// <summary>
/// How far and how much an observer sees. Distances in meters.
/// </summary>
/// <param name="ViewRadius">A ship comes into view inside this distance.</param>
/// <param name="ExitRadius">
/// A visible ship goes out of view only beyond this (larger) distance, so ships near the edge do not flicker
/// in and out. The client camera must not show farther than <see cref="ViewRadius"/>.
/// </param>
/// <param name="MaxVisible">At most this many other ships are shown; the nearest win (crowds).</param>
/// <param name="VisibleBonus">Ships already shown rank as this much closer, so the cap does not flicker either.</param>
/// <param name="RefreshSlices">Each observer is refreshed every this many ticks (a share of them each tick).</param>
public sealed record InterestSettings(
    float ViewRadius = 260f,
    float ExitRadius = 320f,
    int MaxVisible = 150,
    float VisibleBonus = 40f,
    int RefreshSlices = 10);
