namespace SpaceMMO.Shared.Progression;

/// <summary>What a quest asks for (<see cref="QuestDefinition.Arg"/> narrows it down).</summary>
public enum QuestGoal : byte
{
    /// <summary>Kill NPCs: Arg the kind (any rank of it), 0 any.</summary>
    KillNpcs = 1,
    /// <summary>Collect units of material (boxes, crystals; the pet's too).</summary>
    CollectMaterials = 2,
    // 3 was upgrading: gone, never reused.
    /// <summary>Sell units of material at a station.</summary>
    SellMaterials = 4,
    /// <summary>Reach map number Arg of one's own faction (f-Arg).</summary>
    VisitMap = 5,
    /// <summary>Raise any skill to level Arg.</summary>
    RaiseSkill = 6,
}
