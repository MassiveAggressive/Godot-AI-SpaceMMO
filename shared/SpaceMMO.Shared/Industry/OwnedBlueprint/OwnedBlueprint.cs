using System.Text.Json.Serialization;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Shared.Industry;

/// <summary>
/// A blueprint the pilot has. An original is never used up and can be researched and copied; a copy is good for a number
/// of runs, keeps the levels it was made with, and goes with its last one. One job at a time runs with it. It is kept at a station or in a ship's hold as any other thing is, and lost with
/// that ship.
/// </summary>
public sealed class OwnedBlueprint
{
    public int Id { get; set; }
    public Product Product { get; set; }
    /// <summary>Where it is kept; while a job runs with it, the job's station.</summary>
    public Place At { get; set; }
    /// <summary>The room it takes in a hold.</summary>
    public const int Volume = 1;
    /// <summary>The runs a copy is still good for (0: its last ones are being built); null: an original.</summary>
    public int? RunsLeft { get; set; }
    /// <summary>Research, 0..<see cref="ResearchCatalog.MaxLevel"/>: fewer parts, and less time.</summary>
    public int MaterialLevel { get; set; }
    public int TimeLevel { get; set; }

    [JsonIgnore]
    public bool IsCopy => RunsLeft is not null;

    public int LevelOf(JobKind research) => research == JobKind.ResearchTime ? TimeLevel : MaterialLevel;
}
