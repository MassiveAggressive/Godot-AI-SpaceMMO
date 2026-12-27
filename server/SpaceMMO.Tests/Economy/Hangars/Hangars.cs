using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Tests;

/// <summary>Hangars tests start from.</summary>
internal static class Hangars
{
    /// <summary>
    /// The starter ship with two LZ-1 (a weapon slot free) of a pilot who may use everything: every line open, every
    /// skill at the top. It is at its first base, and its lasers were bought.
    /// </summary>
    public static HangarState Veteran(long credits = 0)
    {
        var state = HangarState.CreateStarter(credits);
        state.Items.RemoveAt(state.Items.Count - 1);
        state.NextItemId--;
        foreach (var item in state.Items) item.Free = false;
        state.Skills.Lines = Enum.GetValues<SkillLine>().Where(line => line != SkillLine.Open).ToList();
        foreach (var skill in SkillCatalog.All) state.Skills.Xp[skill] = SkillCatalog.XpFor(skill, SkillCatalog.MaxLevel);
        return state;
    }

    /// <summary><see cref="Veteran"/> flying a Bastion, the weakest warship that takes drones and a pet, with the starter's lasers on it.</summary>
    public static HangarState VeteranWithHelpers(long credits = 0) => Veteran(credits).FlyBastion();

    /// <summary>Gives the pilot a Bastion for free and moves what is on the ship flown over to it.</summary>
    public static HangarState FlyBastion(this HangarState state)
    {
        var order = 0;
        foreach (var item in state.ItemsOn(state.ActiveShip).ToList())
        {
            item.FitTo(ShipType.Bastion, order: ++order);
        }
        state.FindShip(state.ActiveShip)!.Station = HangarState.DefaultHome;
        state.Ships.Add(new OwnedShip { Id = ShipType.Bastion, Type = ShipType.Bastion });
        foreach (var (type, rounds) in state.Ammo) state.Ships[^1].Hold.Add(type, rounds);
        state.Ammo.Clear();
        state.ActiveShip = ShipType.Bastion;
        return state;
    }

    /// <summary>The station <see cref="HangarState.CreateStarter"/> begins at.</summary>
    public static readonly Place Home = Place.AtStation(HangarState.DefaultHome);

    /// <summary>The goods in the inventory of the station the pilot is at.</summary>
    public static Store Here(this HangarState state) => state.StoreAt(Place.AtStation(state.Station))!;

    /// <summary>Keeps what is on a ship (default: the one flown) as a named fitting; returns its id.</summary>
    public static int Keep(this HangarState state, ShipId? ship = null, string name = "Deneme")
    {
        var fitting = SavedFittingRules.Of(state, ship ?? state.ActiveShip);
        fitting.Name = name;
        Assert.True(SavedFittingRules.Save(state, fitting).Ok);
        return fitting.Id;
    }

    /// <summary>Takes the levels of these skills away, for tests that count with the plain values.</summary>
    public static HangarState Without(this HangarState state, params SkillType[] skills)
    {
        foreach (var skill in skills) state.Skills.Xp.Remove(skill);
        return state;
    }

    /// <summary>What the pilot's skills multiply a value of the ship flown by.</summary>
    public static float Bonus(this HangarState state, BonusKind kind) => 1f + SkillBonuses.Total(state.Skills, kind, state.ActiveType);

    /// <summary>Puts a skill right at a level.</summary>
    public static void Set(this SkillState skills, SkillType skill, int level) => skills.Xp[skill] = SkillCatalog.XpFor(skill, level);
}
