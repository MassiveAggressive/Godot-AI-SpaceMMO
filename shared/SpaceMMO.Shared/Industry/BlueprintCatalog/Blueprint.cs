namespace SpaceMMO.Shared.Industry;

/// <summary>
/// How a product is built: the level of the production skill it takes, the minutes and the parts for one run, and how
/// much a run makes (<see cref="Batch"/>: ammunition is built by the hundred or thousand).
/// </summary>
public sealed record Blueprint(int Tier, double Minutes, int Batch, params (PartType Part, int Count)[] Parts);
