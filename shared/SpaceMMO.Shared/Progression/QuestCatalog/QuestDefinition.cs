namespace SpaceMMO.Shared.Progression;

/// <summary>A quest: reach <paramref name="Target"/> of <paramref name="Goal"/> (narrowed by <paramref name="Arg"/>) for <paramref name="Reward"/>.</summary>
public sealed record QuestDefinition(int Id, string Title, string Description, QuestGoal Goal, int Arg, int Target,
    QuestReward Reward);
