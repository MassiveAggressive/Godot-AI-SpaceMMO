namespace SpaceMMO.Shared.Progression;

/// <summary>What finishing a quest pays: credits, the pilot's XP, Eter and free skill XP.</summary>
public sealed record QuestReward(long Credits = 0, int Xp = 0, long Eter = 0, int FreeXp = 0);
