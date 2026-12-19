using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Progression;

/// <summary>
/// The quests: five simple ones for now, each taken once (<see cref="QuestRules"/>). Ids are stored in saved hangars:
/// never reuse one.
/// </summary>
public static class QuestCatalog
{
    /// <summary>At most this many quests at once.</summary>
    public const int MaxActive = 3;

    public static readonly IReadOnlyList<QuestDefinition> All =
    [
        new(1, "İlk Av", "Ana haritanın çevresindeki Ikarusları avla: 10 Ikarus yok et.",
            QuestGoal.KillNpcs, (int)ShipType.Ikarus, 10,
            new QuestReward(Credits: 2_000, Xp: 1_000, Tree: SkillTree.Combat, SkillPoints: 1)),
        new(2, "Toplayıcı", "Yaratıkların bıraktığı kutulardan ya da kristallerden 50 birim hammadde topla (petin topladıkları da sayılır).",
            QuestGoal.CollectMaterials, 0, 50,
            new QuestReward(Credits: 3_000, Xp: 500, Tree: SkillTree.Mining, SkillPoints: 1)),
        new(3, "Usta Eller", "Yükseltme penceresinde (U) iki kez yükseltme yap: eşya, dron, gemi ya da pet.",
            QuestGoal.Upgrade, 0, 2,
            new QuestReward(Credits: 2_000, Tree: SkillTree.Engineering, SkillPoints: 1)),
        new(4, "Tüccar", "Bir istasyonun ticaret noktasında 30 birim hammadde sat.",
            QuestGoal.SellMaterials, 0, 30,
            new QuestReward(Credits: 2_500, Xp: 500)),
        new(5, "Keşif", "Kendi fraksiyonunun 3. haritasına (f-3) git.",
            QuestGoal.VisitMap, 3, 1,
            new QuestReward(Credits: 5_000, Xp: 1_500, Eter: 50)),
    ];

    public static QuestDefinition? Find(int id) => All.FirstOrDefault(quest => quest.Id == id);
}
