using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Progression;

/// <summary>
/// A pilot's skills (kept in its hangar): the level of each skill learnt, the unspent points of each branch and the
/// progress towards the next point of each branch.
/// </summary>
public sealed class SkillState
{
    public Dictionary<SkillType, int> Levels { get; set; } = new();
    public Dictionary<SkillTree, int> Points { get; set; } = new();
    public Dictionary<SkillTree, int> Progress { get; set; } = new();

    public int Level(SkillType skill) => Levels.GetValueOrDefault(skill);
    public int PointsIn(SkillTree tree) => Points.GetValueOrDefault(tree);
    public int ProgressIn(SkillTree tree) => Progress.GetValueOrDefault(tree);

    public void Serialize(NetDataWriter writer)
    {
        writer.Put((byte)Levels.Count);
        foreach (var (skill, level) in Levels)
        {
            writer.Put((byte)skill);
            writer.Put((byte)level);
        }
        foreach (var tree in SkillCatalog.Trees)
        {
            writer.Put(PointsIn(tree));
            writer.Put(ProgressIn(tree));
        }
    }

    public static SkillState Read(NetDataReader reader)
    {
        var state = new SkillState();
        int count = reader.GetByte();
        for (var i = 0; i < count; i++) state.Levels[(SkillType)reader.GetByte()] = reader.GetByte();
        foreach (var tree in SkillCatalog.Trees)
        {
            state.Points[tree] = reader.GetInt();
            state.Progress[tree] = reader.GetInt();
        }
        return state;
    }

    /// <summary>Drops what an older or broken save may hold: unknown skills, levels out of range, negative points.</summary>
    public void Normalize()
    {
        foreach (var skill in Levels.Keys.Where(skill => !SkillCatalog.IsKnown(skill) || Levels[skill] <= 0).ToList())
            Levels.Remove(skill);
        foreach (var skill in Levels.Keys.ToList()) Levels[skill] = Math.Min(Levels[skill], SkillCatalog.MaxLevel);
        foreach (var tree in Points.Keys.ToList()) Points[tree] = Math.Max(0, Points[tree]);
        foreach (var tree in Progress.Keys.ToList()) Progress[tree] = Math.Max(0, Progress[tree]);
    }
}
