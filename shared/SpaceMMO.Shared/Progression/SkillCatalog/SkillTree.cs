namespace SpaceMMO.Shared.Progression;

/// <summary>A branch of skills, with its own points earned by its own deeds (<see cref="SkillCatalog.ProgressPerPoint"/>).</summary>
public enum SkillTree : byte
{
    Combat = 1,
    Mining = 2,
    Engineering = 3,
}
