using SpaceMMO.Shared.Progression;

namespace SpaceMMO.EconomySim;

/// <summary>
/// How a pilot of a <see cref="Career"/> plays: <paramref name="Fights"/>, <paramref name="Mines"/> or both, taking turns
/// every hour, with these lines open from the start (<see cref="SkillLine"/>; how they open in the real game is not decided).
/// </summary>
internal sealed record CareerPlan(string Name, bool Fights, bool Mines, SkillLine[] Lines)
{
    public static readonly IReadOnlyList<CareerPlan> All =
    [
        new("fight", true, false, []),
        new("fight-drones", true, false, [SkillLine.Drones]),
        new("mine", false, true, [SkillLine.Mining, SkillLine.Drones]),
        new("mixed", true, true, [SkillLine.Mining, SkillLine.Drones]),
    ];
}
