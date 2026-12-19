namespace SpaceMMO.Shared.Progression;

/// <summary>What a quest asks for (<see cref="QuestDefinition.Arg"/> narrows it down).</summary>
public enum QuestGoal : byte
{
    /// <summary>Kill NPCs: Arg the kind (any rank of it), 0 any.</summary>
    KillNpcs = 1,
    /// <summary>Collect units of material (boxes, crystals; the pet's too).</summary>
    CollectMaterials = 2,
    /// <summary>Upgrade anything (items, drones, ships, the pet).</summary>
    Upgrade = 3,
    /// <summary>Sell units of material at a trade post.</summary>
    SellMaterials = 4,
    /// <summary>Reach map number Arg of one's own faction (f-Arg).</summary>
    VisitMap = 5,
}
