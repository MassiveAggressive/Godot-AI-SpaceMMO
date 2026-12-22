using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Tests;

public class QuestRulesTests
{
    [Fact]
    public void There_are_five_quests_with_rewards()
    {
        Assert.Equal(5, QuestCatalog.All.Count);
        Assert.Equal(QuestCatalog.All.Count, QuestCatalog.All.Select(quest => quest.Id).Distinct().Count());
        Assert.All(QuestCatalog.All, quest => Assert.True(quest.Reward.Credits > 0 && quest.Target > 0));
    }

    [Fact]
    public void At_most_three_are_taken_and_only_what_is_done_while_taken_counts()
    {
        var quests = new QuestState();
        Assert.False(QuestRules.OnKill(quests, ShipType.Ikarus)); // not taken yet
        Assert.True(QuestRules.Accept(quests, 1).Ok);
        Assert.True(QuestRules.Accept(quests, 2).Ok);
        Assert.True(QuestRules.Accept(quests, 6).Ok);
        Assert.Equal(HangarError.QuestUnavailable, QuestRules.Accept(quests, 4).Error);
        Assert.Equal(HangarError.QuestUnavailable, QuestRules.Accept(quests, 1).Error);
        Assert.Equal(HangarError.UnknownItem, QuestRules.Accept(quests, 99).Error);

        Assert.False(QuestRules.OnKill(quests, ShipType.Hermes)); // another kind
        Assert.True(QuestRules.OnKill(quests, ShipCatalog.Of(ShipType.Ikarus, ShipRank.Boss))); // a boss is its kind
        Assert.Equal(1, quests.ProgressOf(1));
        Assert.True(QuestRules.Progress(quests, QuestGoal.CollectMaterials, 0, 500));
        Assert.Equal(50, quests.ProgressOf(2)); // capped at the target
        Assert.True(quests.IsComplete(2));

        Assert.True(QuestRules.Abandon(quests, 6).Ok);
        Assert.Equal(HangarError.QuestNotActive, QuestRules.Abandon(quests, 6).Error);
        Assert.True(QuestRules.Accept(quests, 4).Ok);
    }

    [Fact]
    public void A_finished_quest_pays_once()
    {
        var state = Hangars.Veteran(credits: 0);
        var quest = QuestCatalog.Find(1)!;
        QuestRules.Accept(state.Quests, 1);
        Assert.Equal(HangarError.QuestNotDone, QuestRules.Claim(state, 1, out _).Error);
        for (var i = 0; i < quest.Target; i++) QuestRules.OnKill(state.Quests, ShipType.Ikarus);

        var result = QuestRules.Claim(state, 1, out var xp);
        Assert.True(result.Ok);
        Assert.Equal(quest.Reward.Credits, state.Credits);
        Assert.Equal(quest.Reward.Xp, xp);
        Assert.Equal(quest.Reward.FreeXp, state.Skills.FreeXp);
        Assert.True(state.Quests.IsDone(1));
        Assert.Equal(HangarError.QuestNotActive, QuestRules.Claim(state, 1, out _).Error);
        Assert.Equal(HangarError.QuestUnavailable, QuestRules.Accept(state.Quests, 1).Error);
    }

    [Fact]
    public void Selling_and_raising_a_skill_move_their_quests_on()
    {
        var state = Hangars.Veteran(credits: 1_000_000);
        state.Skills.Xp.Clear();
        QuestRules.Accept(state.Quests, 6);
        QuestRules.Accept(state.Quests, 4);
        state.Materials[MaterialType.Lumen] = 40;
        Assert.True(HangarRules.SellMaterials(state, MaterialType.Lumen, 12, atOutpost: false).Ok);
        Assert.Equal(12, state.Quests.ProgressOf(4));
        state.Skills.Set(SkillType.Shield, 1);
        Assert.False(QuestRules.CheckSkills(state));
        state.Skills.Set(SkillType.Shield, 3); // past level 2 counts too
        Assert.True(QuestRules.CheckSkills(state));
        Assert.True(state.Quests.IsComplete(6));
    }
}
