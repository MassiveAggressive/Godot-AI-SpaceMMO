using System.Text.Json;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// What a pilot takes along to its next map that lives only in the server's memory, not in the database: damage, the
/// shield of each configuration, cooldowns, a slowing mine's effect, the time since the last hit (for regeneration),
/// the boost count-down, a teleport under way, the pet's damage and the unlocked sell lock. The database (the saved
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
    /// <summary>The configuration <see cref="Shield"/> belongs to, and each configuration's kept shield (-1 full).</summary>
    public int ShieldConfig { get; init; }
    public int Config1Shield { get; init; } = -1;
    public int Config2Shield { get; init; } = -1;

    public long RocketReadyIn { get; init; }
    public long NextLoadIn { get; init; }
    public long MineReadyIn { get; init; }
    public long TeleportReadyIn { get; init; }
    public AmmoType? LoadedRocket { get; init; }
    /// <summary>A teleport under way (0 none) and how long until it goes.</summary>
    public int TeleportMapId { get; init; }
    public long TeleportIn { get; init; }

    public float SlowFactor { get; init; } = 1f;
    public long SlowLeftMs { get; init; }

    /// <summary>How long ago the ship was last hit (regeneration waits for it); capped.</summary>
    public long SinceDamageMs { get; init; } = long.MaxValue / 4;
    /// <summary>How long ago the pilot switched configuration (switching again waits for it); capped.</summary>
    public long SinceConfigSwitchMs { get; init; } = long.MaxValue / 4;
    /// <summary>Time not yet counted off the generator boosts.</summary>
    public long BoostPendingMs { get; init; }

    public bool SellUnlocked { get; init; }

    /// <summary>The pet's hull and shield, if it was out (null: it comes out repaired).</summary>
    public int? PetHull { get; init; }
    public int? PetShield { get; init; }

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
            ShieldConfig = ship.ShieldConfig,
            Config1Shield = keepHealth ? ship.ConfigShield[0] : -1,
            Config2Shield = keepHealth ? ship.ConfigShield[1] : -1,
            RocketReadyIn = Left(ship.NextRocketMs, nowMs),
            NextLoadIn = Left(ship.NextLoadMs, nowMs),
            MineReadyIn = Left(ship.NextMineMs, nowMs),
            TeleportReadyIn = Left(ship.NextTeleportMs, nowMs),
            LoadedRocket = ship.LoadedRocket,
            TeleportMapId = ship.TeleportMapId,
            TeleportIn = ship.TeleportMapId == 0 ? 0 : Left(ship.TeleportAtMs, nowMs),
            SlowFactor = ship.SlowUntilMs == 0 ? 1f : ship.SlowFactor,
            SlowLeftMs = ship.SlowUntilMs == 0 ? 0 : Left(ship.SlowUntilMs, nowMs),
            SinceDamageMs = keepHealth ? Ago(ship.LastDamagedMs, nowMs) : LongAgoMs,
            SinceConfigSwitchMs = Ago(session.LastConfigSwitchMs, nowMs),
            BoostPendingMs = Math.Clamp(nowMs - session.LastBoostTickMs, 0, LongAgoMs),
            SellUnlocked = session.SellUnlocked,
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

        if (ShieldConfig is 1 or 2 && ShieldConfig == ship.ShieldConfig)
        {
            ship.ConfigShield[0] = Config1Shield;
            ship.ConfigShield[1] = Config2Shield;
        }
        ship.NextRocketMs = At(RocketReadyIn);
        ship.NextLoadMs = At(NextLoadIn);
        ship.NextMineMs = At(MineReadyIn);
        ship.NextTeleportMs = At(TeleportReadyIn);
        ship.LoadedRocket = LoadedRocket;
        if (TeleportMapId != 0 && TeleportMapId != map.Definition.Id)
        {
            ship.TeleportMapId = TeleportMapId;
            ship.TeleportAtMs = Math.Max(1, nowMs + TeleportIn - gone);
        }
        if (SlowLeftMs - gone > 0 && SlowFactor < 1f) // the new ship stands still: no route to change
        {
            ship.SlowFactor = SlowFactor;
            ship.SlowUntilMs = nowMs + SlowLeftMs - gone;
        }
        ship.LastDamagedMs = nowMs - Math.Min(LongAgoMs, SinceDamageMs + gone);
        session.LastConfigSwitchMs = nowMs - Math.Min(LongAgoMs, SinceConfigSwitchMs + gone);
        session.LastBoostTickMs = nowMs - Math.Min(LongAgoMs, BoostPendingMs + gone);
        session.SellUnlocked = SellUnlocked;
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
               $"salvo {Seconds(NextLoadIn)}, mayın {Seconds(MineReadyIn)}, ışınlayıcı {Seconds(TeleportReadyIn)}, " +
               $"yavaşlama {Seconds(SlowLeftMs)}, son hasar {Seconds(Math.Min(SinceDamageMs, 99_000))} önce, " +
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
