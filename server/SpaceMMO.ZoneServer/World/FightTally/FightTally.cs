namespace SpaceMMO.ZoneServer;

/// <summary>
/// What a pilot did in fights since the last report, for balancing (<see cref="SkillMeter"/> writes it to the server's
/// log). Only a measurement: it follows the pilot's session, not its ship, and does not go along to another process.
/// </summary>
internal sealed class FightTally
{
    public int Shots { get; set; }
    public int ShotHits { get; set; }
    public int Rockets { get; set; }
    public int RocketHits { get; set; }
    /// <summary>Damage done and taken, the pet's own not counted among the taken.</summary>
    public long Dealt { get; set; }
    public long Taken { get; set; }
    public int Kills { get; set; }
    public int Deaths { get; set; }

    public void Clear() => (Shots, ShotHits, Rockets, RocketHits, Dealt, Taken, Kills, Deaths) = (0, 0, 0, 0, 0, 0, 0, 0);

    /// <summary>Per hour, over <paramref name="hours"/> (null: there was no fight).</summary>
    public string? Describe(double hours)
    {
        if (Shots + Rockets + Taken + Kills == 0) return null;
        static string Share(int hits, int all) => all == 0 ? "-" : $"{100.0 * hits / all:0}%";
        return $"{Kills / hours:0.#} kills, {Deaths / hours:0.#} deaths, {Dealt / hours:0} damage done, {Taken / hours:0} taken " +
               $"(lasers hit {Share(ShotHits, Shots)}, rockets {Share(RocketHits, Rockets)})";
    }
}
