namespace SpaceMMO.Shared.Progression;

/// <summary>How skills are grouped in the skill window.</summary>
public enum SkillGroup : byte
{
    Weapons = 1,
    Defence = 2,
    // 3 was navigation (engine and gates): gone
    Drones = 4,
    Pet = 5,
    Ships = 6,
    Collecting = 7,
    Mining = 8,
    Industry = 9,
}
