using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Industry;

namespace SpaceMMO.Shared.Progression;

/// <summary>
/// What everything in the game asks of the pilot's skills, in one table: to buy it and to use it (fit an item, fly a
/// ship, choose ammunition or a pet module). The other way round, <see cref="Unlocks"/> tells what a level opens. A
/// line that is still closed (<see cref="SkillLine"/>) asks for its skill at level 0, which is met only once it opens.
/// </summary>
public static class Requirements
{
    private static readonly IReadOnlyList<Requirement> None = [];

    private static readonly Dictionary<ItemType, Requirement[]> Items = new()
    {
        [ItemType.Laser1] = [new(SkillType.Laser, 0)],
        [ItemType.Laser2] = [new(SkillType.Laser, 1)],
        [ItemType.Laser3] = [new(SkillType.Laser, 2)],
        [ItemType.Laser5] = [new(SkillType.Laser, 3)],
        [ItemType.Laser6] = [new(SkillType.Laser, 4)],
        [ItemType.Laser4] = [new(SkillType.Laser, 5)],
        [ItemType.RocketLauncher1] = [new(SkillType.Launcher, 0)],
        [ItemType.RocketLauncher2] = [new(SkillType.Launcher, 1)],
        [ItemType.RocketLauncher4] = [new(SkillType.Launcher, 3)],
        [ItemType.RocketLauncher5] = [new(SkillType.Launcher, 4)],
        [ItemType.RocketLauncher3] = [new(SkillType.Launcher, 5)],
        [ItemType.MiningLaser1] = [new(SkillType.Mining, 0)],
        [ItemType.MiningLaser2] = [new(SkillType.Mining, 1)],
        [ItemType.MiningLaser3] = [new(SkillType.Mining, 3)],
        [ItemType.MiningLaser4] = [new(SkillType.Mining, 5)],
        [ItemType.CrystalCutter1] = [new(SkillType.Mining, 2)],
        [ItemType.CrystalCutter2] = [new(SkillType.Mining, 4)],
        [ItemType.CrystalCutter3] = [new(SkillType.CrystalCutting, 4)],
    };

    private static readonly Dictionary<AmmoType, Requirement[]> Ammo = new()
    {
        [AmmoType.Standard] = [new(SkillType.Laser, 0)],
        [AmmoType.Dense] = [new(SkillType.Laser, 2)],
        [AmmoType.Plasma] = [new(SkillType.Laser, 4)],
        [AmmoType.Rocket1] = [new(SkillType.Launcher, 0)],
        [AmmoType.Rocket2] = [new(SkillType.Launcher, 2)],
        [AmmoType.Rocket3] = [new(SkillType.Launcher, 4)],
    };

    private static readonly Dictionary<ShipType, Requirement[]> Ships = new()
    {
        [ShipType.Starter] = [],
        [ShipType.Lancer] = [new(SkillType.ShipStarter, 2)],
        [ShipType.Bastion] = [new(SkillType.ShipLancer, 3)],
        [ShipType.Falcon] = [new(SkillType.ShipBastion, 3)],
        [ShipType.Titan] = [new(SkillType.ShipFalcon, 4)],
        [ShipType.Admiral] = [new(SkillType.ShipTitan, 4)],
        [ShipType.Mole] = [new(SkillType.ShipStarter, 2), new(SkillType.Mining, 1)],
        [ShipType.Mule] = [new(SkillType.ShipMole, 3), new(SkillType.Mining, 2)],
        [ShipType.Mammoth] = [new(SkillType.ShipMule, 4), new(SkillType.Mining, 4)],
    };

    private static readonly Dictionary<DroneType, Requirement[]> Drones = new()
    {
        [DroneType.Spark] = [new(SkillType.DroneControl, 0)],
        [DroneType.Sentinel] = [new(SkillType.DroneSpark, 3)],
        [DroneType.Guardian] = [new(SkillType.DroneSentinel, 4), new(SkillType.DroneControl, 3)],
    };

    private static readonly Dictionary<PetModule, Requirement[]> Modules = new()
    {
        [PetModule.Defense] = [new(SkillType.PetControl, 0)],
        [PetModule.Collect] = [new(SkillType.PetControl, 2)],
        [PetModule.Kamikaze] = [new(SkillType.PetControl, 4)],
    };

    private static readonly Dictionary<FormationType, Requirement[]> Formations = new()
    {
        [FormationType.Ring] = [new(SkillType.DroneControl, 1)],
        [FormationType.Arrow] = [new(SkillType.DroneControl, 1)],
        [FormationType.Wedge] = [new(SkillType.DroneControl, 2)],
        [FormationType.Lance] = [new(SkillType.DroneControl, 2)],
        [FormationType.DoubleArrow] = [new(SkillType.DroneControl, 2)],
        [FormationType.Diamond] = [new(SkillType.DroneControl, 3)],
        [FormationType.Star] = [new(SkillType.DroneControl, 3)],
        [FormationType.Pincer] = [new(SkillType.DroneControl, 3)],
        [FormationType.Crab] = [new(SkillType.DroneControl, 4)],
        [FormationType.Moth] = [new(SkillType.DroneControl, 4)],
        [FormationType.Heart] = [new(SkillType.DroneControl, 5)],
        [FormationType.Wall] = [new(SkillType.DroneControl, 5)],
    };

    /// <summary>What support skills wait for before they learn.</summary>
    private static readonly Dictionary<SkillType, Requirement[]> Supports = new()
    {
        [SkillType.FireControl] = [new(SkillType.Laser, 1)],
        [SkillType.Marksman] = [new(SkillType.Laser, 2)],
        [SkillType.Guidance] = [new(SkillType.Launcher, 1)],
        [SkillType.QuickLoading] = [new(SkillType.Launcher, 2)],
        [SkillType.HullStrength] = [new(SkillType.Shield, 1)],
        [SkillType.RockMining] = [new(SkillType.Mining, 1)],
        [SkillType.CrystalCutting] = [new(SkillType.Mining, 2)],
        [SkillType.ShieldManagement] = [new(SkillType.Shield, 2)],
        [SkillType.Refining] = [new(SkillType.Production, 1)],
        [SkillType.MassProduction] = [new(SkillType.Production, 1)],
        [SkillType.Research] = [new(SkillType.Production, 2)],
    };

    /// <summary>Drones that fly at each level of drone control.</summary>
    private static readonly int[] DroneLimits = [2, 3, 4, 6, 8, 10];

    public static IReadOnlyList<Requirement> For(ItemType type) => Items.GetValueOrDefault(type) ?? None;
    public static IReadOnlyList<Requirement> For(AmmoType type) => Ammo.GetValueOrDefault(type) ?? None;
    public static IReadOnlyList<Requirement> For(ShipType type) => Ships.GetValueOrDefault(type) ?? None;
    public static IReadOnlyList<Requirement> For(DroneType type) => Drones.GetValueOrDefault(type) ?? None;
    public static IReadOnlyList<Requirement> For(PetModule type) => Modules.GetValueOrDefault(type) ?? None;
    public static IReadOnlyList<Requirement> For(FormationType type) => Formations.GetValueOrDefault(type) ?? None;

    /// <summary>
    /// What a skill waits for before it learns: a support skill for its main skill, a ship's or drone model's for the
    /// model itself (so XP cannot be put into a ship before its turn).
    /// </summary>
    public static IReadOnlyList<Requirement> For(SkillType skill) =>
        SkillCatalog.ShipOf(skill) is { } ship ? For(ship)
        : SkillCatalog.DroneOf(skill) is { } drone ? For(drone)
        : Supports.GetValueOrDefault(skill) ?? None;

    /// <summary>What the pet itself asks for.</summary>
    public static readonly IReadOnlyList<Requirement> Pet = [new(SkillType.PetControl, 0)];

    /// <summary>How many drones fly at once (the rest wait in the hangar); none while the drones are closed.</summary>
    public static int DroneLimit(SkillState skills) =>
        skills.IsOpen(SkillLine.Drones) ? DroneLimits[skills.Level(SkillType.DroneControl)] : 0;

    public static bool Meets(SkillState skills, Requirement need) =>
        skills.IsOpen(SkillCatalog.Get(need.Skill).Line) && skills.Level(need.Skill) >= need.Level;

    public static bool Meets(SkillState skills, IReadOnlyList<Requirement> needs)
    {
        foreach (var need in needs)
            if (!Meets(skills, need)) return false;
        return true;
    }

    /// <summary>The first of <paramref name="needs"/> not met (null: all are).</summary>
    public static Requirement? Missing(SkillState skills, IReadOnlyList<Requirement> needs)
    {
        foreach (var need in needs)
            if (!Meets(skills, need)) return need;
        return null;
    }

    /// <summary>Whether a skill can learn: its line is open and what it waits for is there (<see cref="For(SkillType)"/>).</summary>
    public static bool CanLearn(SkillState skills, SkillType skill) =>
        skills.IsOpen(SkillCatalog.Get(skill).Line) && Meets(skills, For(skill));

    /// <summary>A requirement in words ("Lazer 3 gerekir").</summary>
    public static string Text(SkillState skills, Requirement need)
    {
        var skill = SkillCatalog.Get(need.Skill);
        return skills.IsOpen(skill.Line) ? $"{skill.Name} {need.Level} gerekir" : $"{LineName(skill.Line)} henüz açılmadı";
    }

    public static string LineName(SkillLine line) => line switch
    {
        SkillLine.Launchers => "Roketatarlar",
        SkillLine.Drones => "Dronlar",
        SkillLine.Pet => "Pet",
        SkillLine.Mining => "Madencilik",
        _ => "",
    };

    /// <summary>The names of what <paramref name="level"/> of <paramref name="skill"/> opens (empty: nothing).</summary>
    public static IReadOnlyList<string> Unlocks(SkillType skill, int level)
    {
        var need = new Requirement(skill, level);
        var names = new List<string>();
        names.AddRange(Items.Where(pair => pair.Value.Contains(need)).Select(pair => ItemCatalog.Get(pair.Key).Name));
        names.AddRange(Ammo.Where(pair => pair.Value.Contains(need)).Select(pair => AmmoName(pair.Key)));
        names.AddRange(Ships.Where(pair => pair.Value.Contains(need)).Select(pair => ShipCatalog.Get(pair.Key).Name));
        names.AddRange(Drones.Where(pair => pair.Value.Contains(need)).Select(pair => $"{DroneCatalog.Get(pair.Key).Name} dronu"));
        names.AddRange(Modules.Where(pair => pair.Value.Contains(need)).Select(pair => PetCatalog.ModuleName(pair.Key)));
        names.AddRange(Formations.Where(pair => pair.Value.Contains(need)).Select(pair => $"{FormationCatalog.Get(pair.Key).Name} formasyonu"));
        names.AddRange(Supports.Where(pair => pair.Value.Contains(need)).Select(pair => $"{SkillCatalog.Get(pair.Key).Name} yeteneği"));
        if (skill == SkillType.Production)
            names.AddRange(BlueprintCatalog.All.Where(product => BlueprintCatalog.Get(product).Tier == level)
                .Select(product => $"{BlueprintCatalog.Name(product)} üretimi"));
        if (skill == SkillType.DroneControl) names.Add($"{DroneLimits[Math.Clamp(level, 0, SkillCatalog.MaxLevel)]} dron uçar");
        if (skill == SkillType.PetControl && level > 0)
        {
            int now = PetCatalog.LevelsPerSkill * level, before = now - PetCatalog.LevelsPerSkill;
            if (PetCatalog.LaserSlots(now) > PetCatalog.LaserSlots(before)) names.Add($"petin {PetCatalog.LaserSlots(now)}. lazer slotu");
            if (PetCatalog.ModuleSlots(now) > PetCatalog.ModuleSlots(before)) names.Add($"petin {PetCatalog.ModuleSlots(now)}. modül slotu");
        }
        return names;
    }

    private static string AmmoName(AmmoType type)
    {
        var ammo = AmmoCatalog.Get(type);
        return ammo.IsLaser ? $"{ammo.Name} cephane" : ammo.Name;
    }
}
