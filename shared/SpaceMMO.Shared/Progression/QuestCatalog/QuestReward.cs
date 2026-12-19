namespace SpaceMMO.Shared.Progression;

/// <summary>What finishing a quest pays: credits, XP, Eter and skill points of one branch.</summary>
public sealed record QuestReward(long Credits = 0, int Xp = 0, long Eter = 0, SkillTree? Tree = null, int SkillPoints = 0);
