using System.Diagnostics;
using System.Globalization;
using SpaceMMO.EconomySim;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.World;

// How much a pilot earns in an hour, fighting or mining, played on the server's own maps without a network.
// --hours N (simulated, per run), --runs N (each with other random numbers), --out file.csv
// --careers folder: instead, pilots from their first minute on (Career), --hours long; what happened when goes into events.csv,
// their progress hour by hour into hours.csv, what building things costs into industry.csv. --plan name: only that one (CareerPlan).
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
string? Arg(string name) => Array.IndexOf(args, name) is >= 0 and var i && i + 1 < args.Length ? args[i + 1] : null;
var hours = double.Parse(Arg("--hours") ?? "1");
var runs = int.Parse(Arg("--runs") ?? "3");

var clock = Stopwatch.StartNew();
if (Arg("--careers") is { } folder)
{
    var careers = CareerPlan.All.Where(plan => Arg("--plan") is not { } only || plan.Name == only)
        .SelectMany(plan => Enumerable.Range(1, runs), (plan, seed) => (plan, seed)).AsParallel().AsOrdered()
        .WithDegreeOfParallelism(Environment.ProcessorCount).WithMergeOptions(ParallelMergeOptions.NotBuffered)
        .Select(run => Career.Run(run.plan, run.seed, hours)).ToList();
    Directory.CreateDirectory(folder);
    File.WriteAllLines(Path.Combine(folder, "events.csv"), careers.SelectMany(career => career.Events).Prepend(Career.EventsHeader));
    File.WriteAllLines(Path.Combine(folder, "hours.csv"), careers.SelectMany(career => career.Hours).Prepend(Career.HoursHeader));
    File.WriteAllLines(Path.Combine(folder, "industry.csv"), IndustryTable.Lines());
    Console.Error.WriteLine($"{careers.Count} careers of {hours} h in {clock.Elapsed.TotalSeconds:0} s");
    return;
}
var jobs = Stages.All.SelectMany(stage => stage.Maps, (stage, map) => (stage, map)).ToList();
var results = jobs.SelectMany(job => Enumerable.Range(1, runs), (job, seed) => (job.stage, job.map, seed))
    .AsParallel().WithDegreeOfParallelism(Math.Max(1, Environment.ProcessorCount / 2))
    .Select(run => (run.stage, run.map, Result: PilotSim.Run(run.stage, run.map, run.seed, hours)))
    .ToList()
    .GroupBy(run => (run.stage, run.map))
    .Select(group => (group.Key.stage, group.Key.map, Hour: SimResult.PerHour(group.Select(run => run.Result).ToList()),
        Low: group.Min(run => run.Result.Net / run.Result.Hours), High: group.Max(run => run.Result.Net / run.Result.Hours)))
    .OrderBy(row => row.stage.Miner).ThenBy(row => row.stage.Level).ThenBy(row => row.map).ToList();

var lines = new List<string>
{
    "kind;level;ship;gear;gear_eter;map;net;low;high;bounty;loot;ore;ammo;losses;eter;losses_eter;kills;deaths;retreats;units;trips;away_min;best",
};
// What the ship and everything on it cost in the shop.
var worth = Stages.All.ToDictionary(stage => stage, stage => HangarRules.RebuyPrice(HangarRules.LossOf(stage.Build())));
foreach (var row in results)
{
    var hour = row.Hour;
    var best = results.Where(other => other.stage == row.stage).MaxBy(other => other.Hour.Net).map == row.map;
    lines.Add(string.Join(';', row.stage.Miner ? "mine" : "fight", row.stage.Level, row.stage.Name, N(worth[row.stage].Credits), N(worth[row.stage].Eter), MapCatalog.Get(row.map).Name,
        N(hour.Net), N(row.Low), N(row.High), N(hour.Bounty), N(hour.Loot), N(hour.Ore), N(hour.Ammo), N(hour.Losses), N(hour.Eter), N(hour.LossesEter),
        $"{hour.Kills:0.0}", $"{hour.Deaths:0.00}", $"{hour.Retreats:0.0}", N(hour.Units), $"{hour.Trips:0.0}", $"{hour.AwayMinutes:0.0}", best ? "*" : ""));
}
foreach (var line in lines) Console.WriteLine(line);
if (Arg("--out") is { } file) File.WriteAllLines(file, lines);

// How much ore a map grows in an hour, for everyone on it together: each region one asteroid every RockGrowMs and one
// small piece every GrowMs (the regular fields; without the rich ones and what lies there at first).
Console.WriteLine();
Console.WriteLine("map;ore_credits_per_hour_for_everyone");
foreach (var map in MapCatalog.All.Where(map => map.Owner == Faction.Helion || map is { Owner: null, Pirate: false }))
{
    var value = MapContents.OreRegions(map).Sum(region =>
    {
        double weights = region.Crystals.Sum(ore => ore.Weight);
        return region.Crystals.Sum(ore => ore.Weight / weights * MaterialCatalog.Get(ore.Type).SellPrice
            * (Middle(MaterialCatalog.RockAmountRange(ore.Type)) * 3_600_000 / OreRegion.RockGrowMs
               + Common(MaterialCatalog.OreAmountRange(ore.Type)) * 3_600_000 / region.GrowMs));
    });
    Console.WriteLine($"{map.Name};{N(value)}");
}
Console.Error.WriteLine($"{jobs.Count * runs} runs of {hours} h in {clock.Elapsed.TotalSeconds:0} s");

static string N(double value) => Math.Round(value).ToString(CultureInfo.InvariantCulture);

static double Middle((int Min, int Max) range) => (range.Min + range.Max) / 2.0;

// The mean of MaterialCatalog.RollOreAmount: big pieces are rarer.
static double Common((int Min, int Max) range)
{
    var amounts = Enumerable.Range(range.Min, range.Max - range.Min + 1).ToList();
    return amounts.Sum(n => Math.Pow(n, -0.5)) / amounts.Sum(n => Math.Pow(n, -1.5));
}
