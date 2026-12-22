namespace SpaceMMO.Shared.Progression;

/// <summary>
/// A line of the game that is closed at first (<see cref="SkillState.IsOpen(SkillLine)"/>): nothing of it can be bought or used and its
/// skills learn nothing. How each one opens is not decided yet; until then only development servers open them. Stored
/// by value in saved hangars: never renumber.
/// </summary>
public enum SkillLine : byte
{
    /// <summary>Not a closed line: open to everyone from the start.</summary>
    Open = 0,
    Launchers = 1,
    Drones = 2,
    Pet = 3,
    Mining = 4,
}
