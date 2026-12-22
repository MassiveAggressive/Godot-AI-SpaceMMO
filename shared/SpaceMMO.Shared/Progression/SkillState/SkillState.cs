using System.Text.Json.Serialization;
using LiteNetLib.Utils;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Shared.Progression;

/// <summary>
/// A pilot's skills (kept in its hangar): the XP of each skill (levels follow from it) and of each item model
/// (<see cref="Progression.Mastery"/>), free XP to put into any open skill, and the lines opened (<see cref="SkillLine"/>). Changed through <see cref="SkillRules"/>.
/// </summary>
public sealed class SkillState
{
    public Dictionary<SkillType, double> Xp { get; set; } = new();
    /// <summary>The XP of each item model used (<see cref="Progression.Mastery"/>).</summary>
    public Dictionary<ItemType, double> Mastery { get; set; } = new();
    public double FreeXp { get; set; }
    public List<SkillLine> Lines { get; set; } = [];

    /// <summary>Development servers open every line for testing; not saved.</summary>
    [JsonIgnore]
    public bool AllLinesOpen { get; set; }

    public double XpIn(SkillType skill) => Xp.GetValueOrDefault(skill);

    public int Level(SkillType skill) => SkillCatalog.LevelAt(skill, XpIn(skill));

    public bool IsOpen(SkillLine line) => line == SkillLine.Open || AllLinesOpen || Lines.Contains(line);

    public void Serialize(NetDataWriter writer)
    {
        writer.Put((byte)Xp.Count);
        foreach (var (skill, xp) in Xp)
        {
            writer.Put((byte)skill);
            writer.Put(xp);
        }
        writer.Put((byte)Mastery.Count);
        foreach (var (type, xp) in Mastery)
        {
            writer.Put((byte)type);
            writer.Put(xp);
        }
        writer.Put(FreeXp);
        writer.Put(AllLinesOpen);
        writer.Put((byte)Lines.Count);
        foreach (var line in Lines) writer.Put((byte)line);
    }

    public static SkillState Read(NetDataReader reader)
    {
        var state = new SkillState();
        int count = reader.GetByte();
        for (var i = 0; i < count; i++) state.Xp[(SkillType)reader.GetByte()] = reader.GetDouble();
        count = reader.GetByte();
        for (var i = 0; i < count; i++) state.Mastery[(ItemType)reader.GetByte()] = reader.GetDouble();
        state.FreeXp = reader.GetDouble();
        state.AllLinesOpen = reader.GetBool();
        count = reader.GetByte();
        for (var i = 0; i < count; i++) state.Lines.Add((SkillLine)reader.GetByte());
        return state;
    }

    /// <summary>Drops what an older or broken save may hold: unknown skills and lines, XP out of range.</summary>
    public void Normalize()
    {
        foreach (var skill in Xp.Keys.Where(skill => !SkillCatalog.IsKnown(skill) || !(Xp[skill] > 0)).ToList()) Xp.Remove(skill);
        foreach (var skill in Xp.Keys.ToList()) Xp[skill] = Math.Min(Xp[skill], SkillCatalog.XpFor(skill, SkillCatalog.MaxLevel));
        Mastery ??= new Dictionary<ItemType, double>();
        foreach (var type in Mastery.Keys.Where(type => !ItemCatalog.IsKnown(type) || !(Mastery[type] > 0)).ToList()) Mastery.Remove(type);
        foreach (var type in Mastery.Keys.ToList()) Mastery[type] = Math.Min(Mastery[type], Progression.Mastery.XpFor(Progression.Mastery.MaxLevel));
        if (!(FreeXp > 0)) FreeXp = 0;
        Lines = Lines.Where(line => line != SkillLine.Open && Enum.IsDefined(line)).Distinct().ToList();
    }
}
