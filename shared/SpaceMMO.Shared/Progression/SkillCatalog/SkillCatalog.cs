using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Shared.Progression;

/// <summary>
/// Skills: a rough first draft, to be balanced. Each branch (<see cref="SkillTree"/>) has its own points, earned by its
/// own deeds (<see cref="ProgressPerPoint"/>): fighting (an NPC killed: 1, a boss 4, an uber 8), mining (a unit of
/// material collected: 1) and engineering (an upgrade: 1); quests give points too. A skill has
/// <see cref="MaxLevel"/> levels; level n costs n points of its branch.
/// <list type="bullet">
/// <item>Combat: laser and rocket accuracy: each level takes a fifth of the misses away; at the top they never
/// miss.</item>
/// <item>Mining: crystal and loot yield: each level 10% more units from what is collected.</item>
/// <item>Engineering: item and ship engineering: each level makes upgrades 8% cheaper.</item>
/// </list>
/// </summary>
public static class SkillCatalog
{
    public const int MaxLevel = 5;
    /// <summary>A rocket's chance to hit without the skill (pilots' rockets only).</summary>
    public const float RocketHitChance = 0.85f;
    public const float YieldPerLevel = 0.1f;
    public const float DiscountPerLevel = 0.08f;

    private static readonly Dictionary<SkillType, SkillStats> Skills = new()
    {
        [SkillType.LaserAccuracy] = new("Lazer Hassasiyeti", SkillTree.Combat,
            "Her seviyede lazerlerin ıskalarının beşte biri gider; en üst seviyede lazer hiç ıskalamaz."),
        [SkillType.RocketAccuracy] = new("Roket Hassasiyeti", SkillTree.Combat,
            "Her seviyede roketlerin ıskalarının beşte biri gider; en üst seviyede roket hiç ıskalamaz."),
        [SkillType.CrystalYield] = new("Kristal Madenciliği", SkillTree.Mining,
            "Her seviyede toplanan kristallerden %10 fazla birim."),
        [SkillType.LootYield] = new("Ganimet Toplama", SkillTree.Mining,
            "Her seviyede yaratıkların bıraktığı kutulardan %10 fazla hammadde."),
        [SkillType.ItemEngineering] = new("Eşya Mühendisliği", SkillTree.Engineering,
            "Her seviyede eşya, dron ve pet yükseltmeleri %8 ucuz."),
        [SkillType.ShipEngineering] = new("Gemi Mühendisliği", SkillTree.Engineering,
            "Her seviyede gemi yükseltmeleri %8 ucuz."),
    };

    public static readonly IReadOnlyList<SkillType> All = Skills.Keys.ToList();
    public static readonly IReadOnlyList<SkillTree> Trees = [SkillTree.Combat, SkillTree.Mining, SkillTree.Engineering];

    public static bool IsKnown(SkillType skill) => Skills.ContainsKey(skill);

    public static SkillStats Get(SkillType skill) =>
        Skills.TryGetValue(skill, out var stats) ? stats : throw new ArgumentOutOfRangeException(nameof(skill), skill, "Unknown skill.");

    public static IEnumerable<SkillType> In(SkillTree tree) => All.Where(skill => Get(skill).Tree == tree);

    public static string TreeName(SkillTree tree) => tree switch
    {
        SkillTree.Combat => "Savaş",
        SkillTree.Mining => "Madencilik",
        _ => "Mühendislik",
    };

    /// <summary>How much progress in a branch earns one of its points.</summary>
    public static int ProgressPerPoint(SkillTree tree) => tree switch
    {
        SkillTree.Combat => 25,
        SkillTree.Mining => 100,
        _ => 3,
    };

    /// <summary>Points the next level of a skill costs (level n: n points).</summary>
    public static int Cost(int nextLevel) => nextLevel;

    /// <summary>A hit chance with an accuracy skill: each level takes a fifth of the misses away.</summary>
    public static float HitChance(float baseChance, int level) =>
        Math.Clamp(baseChance + (1f - baseChance) * Math.Clamp(level, 0, MaxLevel) / MaxLevel, 0f, 1f);

    /// <summary>
    /// The units actually taken when <paramref name="units"/> are collected with a yield skill at
    /// <paramref name="level"/>: 10% more a level; a fraction left over is one more unit by chance.
    /// </summary>
    public static int Yield(int units, int level, Random random)
    {
        var bonus = units * YieldPerLevel * Math.Clamp(level, 0, MaxLevel);
        var whole = (int)bonus;
        return units + whole + (random.NextDouble() < bonus - whole ? 1 : 0);
    }

    /// <summary>An upgrade's cost with an engineering skill at <paramref name="level"/>.</summary>
    public static long Discounted(long cost, int level) =>
        (long)Math.Round(cost * (1f - DiscountPerLevel * Math.Clamp(level, 0, MaxLevel)));
}
