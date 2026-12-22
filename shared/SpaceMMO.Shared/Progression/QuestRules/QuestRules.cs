using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Progression;

/// <summary>
/// Taking quests, moving them on and paying them (<see cref="QuestCatalog"/>): a quest is taken once
/// (<see cref="QuestCatalog.MaxActive"/> at a time), counts only what is done while it is taken, and pays once it is
/// claimed after reaching its target.
/// </summary>
public static class QuestRules
{
    public static HangarResult Accept(QuestState quests, int id)
    {
        if (QuestCatalog.Find(id) is null) return HangarError.UnknownItem;
        if (quests.IsActive(id) || quests.IsDone(id) || quests.Active.Count >= QuestCatalog.MaxActive)
            return HangarError.QuestUnavailable;
        quests.Active[id] = 0;
        return HangarError.None;
    }

    public static HangarResult Abandon(QuestState quests, int id) =>
        quests.Active.Remove(id) ? HangarError.None : HangarError.QuestNotActive;

    /// <summary>Counts <paramref name="amount"/> of a goal towards the quests taken. Returns whether any moved on.</summary>
    public static bool Progress(QuestState quests, QuestGoal goal, int arg, int amount)
    {
        if (amount <= 0) return false;
        var moved = false;
        foreach (var id in quests.Active.Keys.ToList())
        {
            if (QuestCatalog.Find(id) is not { } quest || quest.Goal != goal) continue;
            if (quest.Arg != 0 && quest.Arg != arg) continue;
            var progress = quests.Active[id];
            if (progress >= quest.Target) continue;
            quests.Active[id] = Math.Min(quest.Target, progress + amount);
            moved = true;
        }
        return moved;
    }

    /// <summary>An NPC was killed: its kind (bosses and ubers count as their kind).</summary>
    public static bool OnKill(QuestState quests, ShipType npc) =>
        Progress(quests, QuestGoal.KillNpcs, (int)ShipCatalog.KindOf(npc), 1);

    /// <summary>The quests that ask for a skill level: moved on by every level the pilot's skills are at (also when one is taken).</summary>
    public static bool CheckSkills(HangarState state)
    {
        var moved = false;
        for (var level = state.Skills.Xp.Keys.Select(state.Skills.Level).DefaultIfEmpty(0).Max(); level > 0; level--)
            moved |= Progress(state.Quests, QuestGoal.RaiseSkill, level, 1);
        return moved;
    }

    /// <summary>
    /// Pays a quest that reached its target: credits, Eter and free skill XP into the hangar; the XP goes back to the
    /// caller (it is the pilot's, not the hangar's).
    /// </summary>
    public static HangarResult Claim(HangarState state, int id, out int xp)
    {
        xp = 0;
        var quests = state.Quests;
        if (!quests.IsActive(id)) return HangarError.QuestNotActive;
        if (!quests.IsComplete(id)) return HangarError.QuestNotDone;
        var reward = QuestCatalog.Find(id)!.Reward;
        quests.Active.Remove(id);
        quests.Done.Add(id);
        state.Credits += reward.Credits;
        state.Eter += reward.Eter;
        state.Skills.FreeXp += reward.FreeXp;
        xp = reward.Xp;
        return new HangarResult(HangarError.None, new Payment(Credits: -reward.Credits, Eter: -reward.Eter), $"quest:{id}");
    }
}
