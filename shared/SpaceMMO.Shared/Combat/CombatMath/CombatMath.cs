namespace SpaceMMO.Shared.Combat;

/// <summary>Combat rules shared by server (which decides) and client (which displays and predicts).</summary>
public static class CombatMath
{
    /// <summary>
    /// Share of each hit the shield takes while it has points left (the rest goes to the hull) for NPCs; a player's
    /// is the same.
    /// </summary>
    public const float DefaultShieldAbsorb = 0.8f;

    /// <summary>Regeneration starts this long after the last damage taken...</summary>
    public const int ShieldRegenDelayMs = 5000;
    public const int HullRegenDelayMs = 10_000;

    /// <summary>...and restores this share of the maximum per second.</summary>
    public const float ShieldRegenPerSecond = 0.10f;
    public const float HullRegenPerSecond = 0.02f;

    /// <summary>A pilot's rocket's chance to hit.</summary>
    public const float RocketHitChance = 0.85f;

    /// <summary>Rocket launchers fire at targets this close (m).</summary>
    public const float RocketRange = 60f;
    /// <summary>Rockets fly at this speed (m/s), turning towards the target where it is now (guided, <see cref="RocketFlight"/>).</summary>
    public const float RocketSpeed = 70f;
    /// <summary>A rocket that has not reached its target by then burns out.</summary>
    public const int RocketLifetimeMs = 5000;
    /// <summary>A rocket this close to its target (m) hits it.</summary>
    public const float RocketHitDistance = 2f;

    public static bool RollHit(Random random, float hitChance) => random.NextDouble() < hitChance;

    public static int RollDamage(Random random, int min, int max) => random.Next(min, max + 1);

    public static DamageResult Apply(int hull, int shield, int damage, float absorb = DefaultShieldAbsorb)
    {
        var toShield = Math.Min(shield, (int)MathF.Round(damage * absorb));
        var toHull = Math.Min(hull, damage - toShield);
        return new DamageResult(hull - toHull, shield - toShield, toShield, toHull);
    }

    /// <summary>Amount restored per regeneration step (one second), at least 1 so small pools still fill up.</summary>
    public static int RegenAmount(int max, float perSecond) => Math.Max(1, (int)MathF.Round(max * perSecond));
}
