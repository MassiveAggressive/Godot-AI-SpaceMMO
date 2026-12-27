using SpaceMMO.Shared.Economy;

namespace SpaceMMO.EconomySim;

/// <summary>What a pilot earned and spent in the time simulated; <see cref="PerHour"/> makes it an hour's.</summary>
internal sealed record SimResult
{
    public double Hours { get; set; }
    /// <summary>Credits for creatures destroyed.</summary>
    public double Bounty { get; set; }
    public double Eter { get; set; }
    /// <summary>The pilot's own experience (its level), not the skills'.</summary>
    public double PilotXp { get; set; }
    /// <summary>The units of each material the creatures destroyed left behind, taken or not (a full hold takes none).</summary>
    public Dictionary<MaterialType, double> Dropped { get; init; } = new();
    /// <summary>What the materials picked up from their boxes sell for.</summary>
    public double Loot { get; set; }
    /// <summary>What the ore mined sells for.</summary>
    public double Ore { get; set; }
    public double Units { get; set; }
    public double Ammo { get; set; }
    /// <summary>What ships lost cost beyond the insurance.</summary>
    public double Losses { get; set; }
    public double LossesEter { get; set; }
    public double Kills { get; set; }
    public double Deaths { get; set; }
    /// <summary>Times it fled to a warp tower to repair.</summary>
    public double Retreats { get; set; }
    /// <summary>Flights to a station to sell a full hold.</summary>
    public double Trips { get; set; }
    /// <summary>Minutes off the map: selling, repairing, coming back after a loss.</summary>
    public double AwayMinutes { get; set; }

    public double Net => Bounty + Loot + Ore - Ammo - Losses;
    public double NetEter => Eter - LossesEter;

    public static SimResult PerHour(IReadOnlyCollection<SimResult> runs)
    {
        var hours = runs.Sum(run => run.Hours);
        double Of(Func<SimResult, double> value) => runs.Sum(value) / hours;
        return new SimResult
        {
            Hours = 1, Bounty = Of(r => r.Bounty), Eter = Of(r => r.Eter), Loot = Of(r => r.Loot), Ore = Of(r => r.Ore), Units = Of(r => r.Units),
            Ammo = Of(r => r.Ammo), Losses = Of(r => r.Losses), LossesEter = Of(r => r.LossesEter), Kills = Of(r => r.Kills),
            Deaths = Of(r => r.Deaths), Retreats = Of(r => r.Retreats), Trips = Of(r => r.Trips), AwayMinutes = Of(r => r.AwayMinutes),
            PilotXp = Of(r => r.PilotXp),
            Dropped = runs.SelectMany(r => r.Dropped.Keys).Distinct().ToDictionary(type => type, type => Of(r => r.Dropped.GetValueOrDefault(type))),
        };
    }
}
