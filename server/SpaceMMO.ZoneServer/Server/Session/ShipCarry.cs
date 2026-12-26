using System.Text.Json;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// What a pilot takes along to its next map that lives only in the server's memory, not in the database: damage,
/// cooldowns, the time since the last hit (for regeneration),
/// the pet's damage, the unlocked sell lock, the hourly XP limits and what regenerating the shield is still worth. The database (the saved
/// hangar) carries everything else. The same carry is used for a map of this process (<see cref="Session.Carry"/>)
/// and for one of another process (inside the handover ticket, <see cref="Serialize"/>), so a new piece of such state
/// added here goes along both ways.
/// <para>
/// Times are kept as how long is left (or how long ago) when the carry was taken, at <see cref="TakenUtcMs"/>
/// (wall clock): two processes' server clocks differ, and the time on the way counts too (<see cref="ApplyTo"/>
/// takes it off). A stored time of 0 means "none" and stays 0.
/// </para>
/// </summary>
public sealed record ShipCarry
{
    /// <summary>Hull and shield (the new ship spawns with them, <see cref="Health"/>); null: fully repaired (a respawn).</summary>
    public int? Hull { get; init; }
    public int? Shield { get; init; }

    public long RocketReadyIn { get; init; }
    public AmmoType? LoadedRocket { get; init; }

    /// <summary>How long ago the ship was last hit (regeneration waits for it); capped.</summary>
    public long SinceDamageMs { get; init; } = long.MaxValue / 4;

    public bool SellUnlocked { get; init; }

    /// <summary>
    /// What skills already earned within the hour from sources that count only so much (<see cref="ZoneServer.XpLimits"/>;
    /// <see cref="XpLimit.EndsMs"/>: how long is left). At most <see cref="MostXpLimits"/>, the longest running.
    /// </summary>
    public Dictionary<string, XpLimit> XpLimits { get; init; } = new();
    /// <summary>Keeps the handover ticket small.</summary>
    private const int MostXpLimits = 24;

    /// <summary>What the lost shield is worth to shield management once it comes back (<see cref="ShipEntity.ShieldRepairXp"/>).</summary>
    public double ShieldRepairXp { get; init; }

    /// <summary>The pet's hull and shield, if it was out (null: it comes out repaired).</summary>
    public int? PetHull { get; init; }
    public int? PetShield { get; init; }

    /// <summary>The ship comes by a warp or a portal, which shows where it comes out (<see cref="ShipEntity.ArrivedMs"/>).</summary>
    public bool Warped { get; init; }

    /// <summary>When the carry was taken (Unix milliseconds).</summary>
    public long TakenUtcMs { get; init; }

    public (int Hull, int Shield)? Health => Hull is { } hull && Shield is { } shield ? (hull, shield) : null;

    /// <summary>Longer ago than this is "long ago": kept that way so nothing overflows.</summary>
    private const long LongAgoMs = 24L * 3600 * 1000;

    /// <summary>
    /// Takes the carry from the pilot's ship as it leaves its map at <paramref name="nowMs"/> (this process's clock).
    /// Without <paramref name="keepHealth"/> (a respawn) the ship arrives fully repaired.
    /// </summary>
    public static ShipCarry Take(ICarrySession session, ShipEntity ship, Map map, long nowMs, bool keepHealth, long utcNowMs)
    {
        var pet = map.PetOf(ship);
        return new ShipCarry
        {
            Hull = keepHealth ? ship.Hull : null,
            Shield = keepHealth ? ship.Shield : null,
            RocketReadyIn = Left(ship.NextRocketMs, nowMs),
            LoadedRocket = ship.LoadedRocket,
            SinceDamageMs = keepHealth ? Ago(ship.LastDamagedMs, nowMs) : LongAgoMs,
            SellUnlocked = session.SellUnlocked,
            XpLimits = ship.XpLimits.Running(nowMs).OrderByDescending(entry => entry.Limit.EndsMs).Take(MostXpLimits)
                .ToDictionary(entry => entry.Source, entry => entry.Limit with { EndsMs = Left(entry.Limit.EndsMs, nowMs) }),
            ShieldRepairXp = keepHealth ? Math.Round(ship.ShieldRepairXp, 4) : 0,
            PetHull = keepHealth ? pet?.Hull : null,
            PetShield = keepHealth ? pet?.Shield : null,
            TakenUtcMs = utcNowMs,
        };
    }

    /// <summary>
    /// Gives the pilot's new ship (just spawned at <paramref name="nowMs"/> with <see cref="Hull"/> and
    /// <see cref="Shield"/>) what else it carried, less the time the move took (<paramref name="utcNowMs"/> -
    /// <see cref="TakenUtcMs"/>). Raises no map events: the caller tells the client (after its Welcome).
    /// </summary>
    public void ApplyTo(ICarrySession session, ShipEntity ship, Map map, long nowMs, long utcNowMs)
    {
        var gone = Math.Clamp(utcNowMs - TakenUtcMs, 0, LongAgoMs);
        long At(long left) => left == 0 ? 0 : Math.Max(1, nowMs + left - gone);

        ship.NextRocketMs = At(RocketReadyIn);
        ship.LoadedRocket = LoadedRocket;
        ship.LastDamagedMs = nowMs - Math.Min(LongAgoMs, SinceDamageMs + gone);
        session.SellUnlocked = SellUnlocked;
        ship.ShieldRepairXp = ShieldRepairXp;
        if (Warped) ship.ArrivedMs = nowMs;
        foreach (var (source, limit) in XpLimits) ship.XpLimits.Set(source, limit with { EndsMs = At(limit.EndsMs) });
        if (map.PetOf(ship) is { } pet && PetHull is { } petHull)
        {
            pet.Hull = Math.Clamp(petHull, 1, pet.Stats.MaxHull);
            pet.Shield = Math.Clamp(PetShield ?? pet.Stats.MaxShield, 0, pet.Stats.MaxShield);
            pet.HealthDirty = true; // reported at the end of the tick
        }
    }

    /// <summary>A short account for the log: damage and what is still waiting.</summary>
    public string Describe()
    {
        static string Seconds(long ms) => ms <= 0 ? "-" : $"{ms / 1000.0:0.0} sn";
        return $"gövde {Hull?.ToString() ?? "tam"}, kalkan {Shield?.ToString() ?? "tam"}, roket {Seconds(RocketReadyIn)}, " +
               $"son hasar {Seconds(Math.Min(SinceDamageMs, 99_000))} önce, " +
               $"satış {(SellUnlocked ? "açık" : "kilitli")}" + (PetHull is { } pet ? $", pet gövdesi {pet}" : "");
    }

    /// <summary>For the handover ticket.</summary>
    public string Serialize() => JsonSerializer.Serialize(this);

    /// <summary>The carry in a handover ticket; null if there is none or it does not read.</summary>
    public static ShipCarry? Deserialize(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        try
        {
            return JsonSerializer.Deserialize<ShipCarry>(text);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static long Left(long atMs, long nowMs) => atMs == 0 ? 0 : Math.Max(1, atMs - nowMs);

    private static long Ago(long atMs, long nowMs) => Math.Clamp(nowMs - atMs, 0, LongAgoMs);
}
