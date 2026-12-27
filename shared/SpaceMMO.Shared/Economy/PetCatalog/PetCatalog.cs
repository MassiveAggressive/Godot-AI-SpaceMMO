using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Pets: small ships of the pilot's, of which one flies with its ship; bought in the shop, as many as it likes. A pet carries lasers
/// (like drones) in its own slots, and modules that say what it does (<see cref="PetModule"/>). Its
/// level (0..<see cref="MaxLevel"/>) follows from pet control (<see cref="LevelOf"/>): it raises its hull and shield and opens more slots. It needs no fuel; destroyed (or after
/// a kamikaze run) it is repaired at once and can be launched again right away. Client and server read the same values.
/// </summary>
public static class PetCatalog
{
    public const string Name = "Pet";
    public const long Price = 50_000;
    /// <summary>The units of a ship's hold a pet with no ship takes (besides what its own hold carries), and a module in no pet.</summary>
    public const int Volume = 200;
    public const int ModuleVolume = 10;
    /// <summary>Pet levels for each level of pet control.</summary>
    public const int LevelsPerSkill = 2;
    public const int MaxLevel = LevelsPerSkill * SkillCatalog.MaxLevel;

    /// <summary>The level of a pilot's pet.</summary>
    public static int LevelOf(SkillState skills) => LevelsPerSkill * skills.Level(SkillType.PetControl);

    /// <summary>The pet flies this much faster than its pilot, so it keeps up.</summary>
    public const float SpeedFactor = 1.25f;
    /// <summary>A kamikaze run does this many times the pet's hull in damage.</summary>
    public const int KamikazeHullFactor = 3;

    /// <summary>Modules, in shop order.</summary>
    public static readonly IReadOnlyList<PetModule> Modules = [PetModule.Defense, PetModule.Collect, PetModule.Kamikaze];

    /// <summary>Collect groups the pilot can choose from, in list order.</summary>
    public static readonly IReadOnlyList<PetCollectGroup> CollectGroups = [PetCollectGroup.CreatureMaterials];

    /// <summary>The tabs the collect groups are sorted into, in order.</summary>
    public static readonly IReadOnlyList<string> CollectTabs = ["Hammaddeler"];

    /// <summary>The tab of <see cref="CollectTabs"/> a collect group is listed in.</summary>
    public static string TabOf(PetCollectGroup group) => group switch
    {
        _ => "Hammaddeler",
    };

    public static bool IsKnown(PetModule module) => module is PetModule.Defense or PetModule.Collect or PetModule.Kamikaze;

    public static int MaxHull(int level) => 3000 + 1500 * level;
    /// <summary>The pet's own hold (units of material) at a level: what it collects goes there.</summary>
    public static int Cargo(int level) => 300 + 70 * level;
    /// <summary>Materials pass between the ship and its pet only while the pet is this close (m).</summary>
    public const float TransferRange = 30f;

    public static int LaserSlots(int level) => 1 + level / 3;

    public static int MaxShield(int level) => 2000 + 700 * level;

    public static int ModuleSlots(int level) => 1 + level / 4;

    public static long ModulePrice(PetModule module) => module switch
    {
        PetModule.Defense => 20_000,
        PetModule.Collect => 15_000,
        PetModule.Kamikaze => 30_000,
        _ => 0,
    };

    public static string ModuleName(PetModule module) => module switch
    {
        PetModule.Defense => "Savunma modülü",
        PetModule.Collect => "Toplama modülü",
        PetModule.Kamikaze => "Kamikaze modülü",
        _ => "Modülsüz",
    };

    public static string ModuleText(PetModule module) => module switch
    {
        PetModule.Defense => "Seninle birlikte saldırır; sana saldırılınca seni korur. Önce senin hedefine ateş eder.",
        PetModule.Collect => "Yaratıkların bıraktığı hammaddeleri senin için toplar (madenleri kazmaz).",
        PetModule.Kamikaze => $"Hedefine uçar ve patlar: gövdesinin {KamikazeHullFactor} katı hasar verir. Sonra hemen yeniden çıkarılabilir.",
        _ => "Pet yalnızca seni izler.",
    };

    public static string GroupName(PetCollectGroup group) => group switch
    {
        PetCollectGroup.CreatureMaterials => "Yaratık hammaddeleri",
        _ => group.ToString(),
    };

    /// <summary>Whether an item of <paramref name="category"/> fits the pet, and which of its slots it takes.</summary>
    public static bool Carries(ItemCategory category) => category == ItemCategory.Laser;

    /// <summary>The pet's slots for items of <paramref name="category"/> at <paramref name="level"/>.</summary>
    public static int SlotsFor(ItemCategory category, int level) => category switch
    {
        ItemCategory.Laser => LaserSlots(level),
        _ => 0,
    };

    /// <summary>
    /// The pet's values: its own hull and shield and the damage of its lasers (on the active
    /// ship's layout), flying <see cref="SpeedFactor"/> times <paramref name="speed"/> (its pilot's).
    /// </summary>
    public static ShipStats Stats(HangarState state, float speed)
    {
        var level = state.PetLevel;
        var items = LoadoutMath.PetItems(state);
        var loadout = LoadoutMath.Compute(ShipType.Pet, items, state);
        return loadout with { MaxHull = MaxHull(level), MaxShield = MaxShield(level), Speed = speed * SpeedFactor };
    }
}
