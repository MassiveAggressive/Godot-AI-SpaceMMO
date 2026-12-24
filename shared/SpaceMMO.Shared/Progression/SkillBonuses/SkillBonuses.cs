using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Progression;

/// <summary>
/// What each level of a skill improves, in one table (to be balanced here): client and server compute with it and the
/// skill window tells it. Bonuses of the same kind add up. A ship skill counts only while that ship is flown, a drone
/// skill only for the lasers on drones of that model.
/// </summary>
public static class SkillBonuses
{
    private static readonly Dictionary<SkillType, SkillBonus[]> Table = new()
    {
        [SkillType.Laser] = [new(BonusKind.LaserDamage, 2)],
        [SkillType.FireControl] = [new(BonusKind.LaserMisses, 20)],
        [SkillType.Marksman] = [new(BonusKind.LaserRange, 3)],
        [SkillType.Launcher] = [new(BonusKind.RocketDamage, 3)],
        [SkillType.Guidance] = [new(BonusKind.RocketMisses, 20)],
        [SkillType.QuickLoading] = [new(BonusKind.LoadSpeed, 3)],
        [SkillType.Shield] = [new(BonusKind.Shield, 3)],
        [SkillType.ShieldManagement] = [new(BonusKind.ShieldRegen, 5), new(BonusKind.RegenStart, 5)],
        [SkillType.HullStrength] = [new(BonusKind.Hull, 2)],
        [SkillType.Looting] = [new(BonusKind.Loot, 10)],
        [SkillType.Mining] = [new(BonusKind.MiningSpeed, 3)],
        [SkillType.RockMining] = [new(BonusKind.RockYield, 5)],
        [SkillType.CrystalCutting] = [new(BonusKind.CrystalYield, 5)],
        [SkillType.Production] = [new(BonusKind.ProductionTime, 4)],
        [SkillType.Refining] = [new(BonusKind.RefineYield, 4)],
        [SkillType.MassProduction] = [new(BonusKind.JobSlots, 1)],
        [SkillType.Research] = [new(BonusKind.ResearchTime, 5)],
        [SkillType.ShipStarter] = [new(BonusKind.LaserDamage, 2), new(BonusKind.Speed, 2)],
        [SkillType.ShipLancer] = [new(BonusKind.LaserDamage, 2), new(BonusKind.Speed, 2)],
        [SkillType.ShipBastion] = [new(BonusKind.Shield, 3), new(BonusKind.Hull, 3)],
        [SkillType.ShipFalcon] = [new(BonusKind.LaserDamage, 3), new(BonusKind.RocketDamage, 3)],
        [SkillType.ShipTitan] = [new(BonusKind.Shield, 3), new(BonusKind.Hull, 3)],
        [SkillType.ShipAdmiral] = [new(BonusKind.LaserDamage, 3), new(BonusKind.RocketDamage, 3)],
        [SkillType.ShipMole] = [new(BonusKind.MiningYield, 3), new(BonusKind.Hull, 2)],
        [SkillType.ShipMule] = [new(BonusKind.MiningYield, 4), new(BonusKind.Hull, 2)],
        [SkillType.ShipMammoth] = [new(BonusKind.MiningYield, 5), new(BonusKind.Hull, 3)],
        [SkillType.DroneSpark] = [new(BonusKind.DroneDamage, 2)],
        [SkillType.DroneSentinel] = [new(BonusKind.DroneDamage, 2)],
        [SkillType.DroneGuardian] = [new(BonusKind.DroneDamage, 2)],
    };

    /// <summary>What each level of <paramref name="skill"/> improves (empty: it only opens things).</summary>
    public static IReadOnlyList<SkillBonus> Of(SkillType skill) => Table.GetValueOrDefault(skill) ?? [];

    /// <summary>
    /// All the pilot's bonuses of one kind while flying <paramref name="ship"/>, as a share (0.1: ten percent more).
    /// The pet has none of the ships'.
    /// </summary>
    public static float Total(SkillState skills, BonusKind kind, ShipType ship)
    {
        var percent = 0;
        foreach (var (skill, bonuses) in Table)
            foreach (var bonus in bonuses)
            {
                if (bonus.Kind != kind) continue;
                if (SkillCatalog.Get(skill).Kind == SkillKind.Ship && SkillCatalog.ShipOf(skill) != ship) continue;
                percent += bonus.Percent * skills.Level(skill);
            }
        return percent / 100f;
    }

    /// <summary>How much stronger a laser on a drone of this model is, as a share.</summary>
    public static float OnDrone(SkillState skills, DroneType drone)
    {
        var skill = SkillCatalog.Of(drone);
        return Of(skill).Where(bonus => bonus.Kind == BonusKind.DroneDamage).Sum(bonus => bonus.Percent) * skills.Level(skill) / 100f;
    }

    /// <summary>A chance to hit after <paramref name="misses"/> (a share) of its misses became hits.</summary>
    public static float HitChance(float chance, float misses) => 1f - (1f - chance) * (1f - Math.Clamp(misses, 0f, 1f));

    /// <summary>What <paramref name="levels"/> levels of a skill improve, in words ("+%4 lazer hasarı, +%4 hız"; empty: nothing).</summary>
    public static string Text(SkillType skill, int levels = 1) =>
        string.Join(", ", Of(skill).Select(bonus => Text(bonus.Kind, bonus.Percent * levels)));

    private static string Text(BonusKind kind, int percent) => kind switch
    {
        BonusKind.LaserDamage => $"+%{percent} lazer hasarı",
        BonusKind.LaserMisses => $"%{percent} daha az lazer ıskası",
        BonusKind.LaserRange => $"+%{percent} lazer menzili",
        BonusKind.RocketDamage => $"+%{percent} roket hasarı",
        BonusKind.RocketMisses => $"%{percent} daha az roket ıskası",
        BonusKind.LoadSpeed => $"roketatarlar %{percent} hızlı dolar",
        BonusKind.Shield => $"+%{percent} kalkan",
        BonusKind.ShieldRegen => $"kalkan %{percent} hızlı yenilenir",
        BonusKind.RegenStart => $"yenilenme %{percent} erken başlar",
        BonusKind.Hull => $"+%{percent} gövde",
        BonusKind.Speed => $"+%{percent} hız",
        BonusKind.Loot => $"kutularda %{percent} fazla hammadde",
        BonusKind.DroneDamage => $"bu dronlardaki lazerlere +%{percent} hasar",
        BonusKind.MiningSpeed => $"maden araçları %{percent} hızlı çalışır",
        BonusKind.MiningYield => $"madenlerden ve kristallerden +%{percent} birim",
        BonusKind.RockYield => $"madenlerden +%{percent} birim",
        BonusKind.CrystalYield => $"kristallerden +%{percent} birim",
        BonusKind.ProductionTime => $"üretim %{percent} kısa sürer",
        BonusKind.RefineYield => $"rafineri verimi +%{percent}",
        BonusKind.JobSlots => $"aynı anda {percent} üretim daha",
        BonusKind.ResearchTime => $"araştırma ve kopyalama %{percent} kısa sürer",
        _ => "",
    };
}
