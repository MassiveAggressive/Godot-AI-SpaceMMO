namespace SpaceMMO.Shared.Progression;

/// <summary>What a skill stands for.</summary>
public enum SkillKind : byte
{
    /// <summary>A line of equipment (or the ship's own shield, engine...): opens the line's models.</summary>
    Main = 1,
    /// <summary>Flying one ship model: opens the next.</summary>
    Ship = 2,
    /// <summary>Using one drone model: opens the next.</summary>
    Drone = 3,
    /// <summary>Improves a main skill's line in one respect; learns once the main skill is far enough.</summary>
    Support = 4,
}
