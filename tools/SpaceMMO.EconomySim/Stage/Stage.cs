using LiteNetLib.Utils;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.EconomySim;

/// <summary>
/// A pilot at one level of progress: the ship, what is in its weapon slots, its drones with their lasers, and the level of
/// the skills it uses. <see cref="Maps"/> are those it is tried on; the best one counts.
/// </summary>
internal sealed record Stage(int Level, bool Miner, ShipType Ship, ItemType Weapon, DroneType Drone, int Drones, ItemType DroneLaser,
    AmmoType Ammo, int[] Maps)
{
    public string Name => $"{ShipCatalog.Get(Ship).Name}, {ShipCatalog.Get(Ship).WeaponSlots} × {Short(Weapon)}"
        + (Drones == 0 ? "" : $", {Drones} {DroneCatalog.Get(Drone).Name} ({Drones * DroneCatalog.Get(Drone).Slots} × {Short(DroneLaser)})");

    private static string Short(ItemType type) => ItemCatalog.Get(type).Name.Split(' ')[0];

    /// <summary>The hangar of such a pilot, all of it bought and fitted by the game's own rules.</summary>
    public HangarState Build()
    {
        var state = HangarState.CreateStarter(0);
        state.Items.Clear();
        state.Credits = 1_000_000_000;
        state.Eter = 1_000_000;
        state.Skills.Lines = Enum.GetValues<SkillLine>().Where(line => line != SkillLine.Open).ToList();
        foreach (var skill in new[] { SkillType.Laser, SkillType.Shield, SkillType.DroneControl }) Raise(state, skill, Level);
        if (Miner) Raise(state, SkillType.Mining, Level);
        foreach (var skill in Miner
                     ? new[] { SkillType.RockMining, SkillType.HullStrength }
                     : [SkillType.FireControl, SkillType.Marksman, SkillType.HullStrength, SkillType.ShieldManagement])
            Raise(state, skill, Level - 1);
        if (Enum.TryParse<SkillType>($"Ship{Ship}", out var ship)) Raise(state, ship, Math.Min(3, Level));
        Need(state, Requirements.For(Ship));
        Need(state, Requirements.For(Weapon));
        Need(state, Requirements.For(Ammo));
        if (Drones > 0) Need(state, Requirements.For(Drone));

        if (Ship != ShipType.Starter)
        {
            Check(HangarRules.BuyShip(state, Ship));
            Check(HangarRules.ActivateShip(state, Ship));
        }
        var slots = ShipCatalog.Get(Ship).WeaponSlots;
        Check(HangarRules.BuyItem(state, Weapon, slots));
        foreach (var item in state.Items.ToList()) Check(HangarRules.Equip(state, item.Id));
        if (Fitting.Of(state, state.ActiveShip).AnyOffline) throw new InvalidOperationException($"{Name}: the ship cannot feed them all");
        if (Drones > 0)
        {
            Check(HangarRules.BuyDrone(state, Drone, Drones));
            foreach (var drone in state.Drones.ToList())
            {
                Check(HangarRules.SetShipDrone(state, drone.Id, true));
                for (var i = 0; i < DroneCatalog.Get(Drone).Slots; i++)
                {
                    Check(HangarRules.BuyItem(state, DroneLaser));
                    Check(HangarRules.EquipDrone(state, state.Items[^1].Id, drone.Id));
                }
            }
        }
        state.Ammo.Clear();
        state.Ammo[Ammo] = AmmoRules.DefaultRounds; // filled up again as it goes (PilotSim)
        state.SelectedAmmo = Ammo;
        return state;
    }

    public static HangarState Copy(HangarState state)
    {
        var writer = new NetDataWriter();
        state.Serialize(writer);
        return HangarState.Read(new NetDataReader(writer));
    }

    private static void Raise(HangarState state, SkillType skill, int level)
    {
        if (level > state.Skills.Level(skill)) state.Skills.Xp[skill] = SkillCatalog.XpFor(skill, level);
    }

    private static void Need(HangarState state, IReadOnlyList<Requirement> needs)
    {
        foreach (var need in needs)
        {
            Raise(state, need.Skill, need.Level);
            // A ship's or drone's own skill is learnt on it, which needs what that one needs.
            if (Enum.TryParse<ShipType>(need.Skill.ToString().Replace("Ship", ""), out var ship)) Need(state, Requirements.For(ship));
            if (Enum.TryParse<DroneType>(need.Skill.ToString().Replace("Drone", ""), out var drone)) Need(state, Requirements.For(drone));
        }
    }

    private static void Check(HangarResult result)
    {
        if (!result.Ok) throw new InvalidOperationException($"Not possible in the game: {result.Error}");
    }
}
