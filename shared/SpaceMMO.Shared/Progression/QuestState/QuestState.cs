using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Progression;

/// <summary>A pilot's quests (kept in its hangar): those taken with their progress, and those finished and paid.</summary>
public sealed class QuestState
{
    /// <summary>Quest id → progress; at or past its target it is done and waits to be claimed.</summary>
    public Dictionary<int, int> Active { get; set; } = new();
    public List<int> Done { get; set; } = [];

    public bool IsActive(int id) => Active.ContainsKey(id);
    public bool IsDone(int id) => Done.Contains(id);
    public int ProgressOf(int id) => Active.GetValueOrDefault(id);

    /// <summary>Whether a quest taken has reached its target (and may be claimed).</summary>
    public bool IsComplete(int id) =>
        Active.TryGetValue(id, out var progress) && QuestCatalog.Find(id) is { } quest && progress >= quest.Target;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put((byte)Active.Count);
        foreach (var (id, progress) in Active)
        {
            writer.Put((ushort)id);
            writer.Put(progress);
        }
        writer.Put((byte)Done.Count);
        foreach (var id in Done) writer.Put((ushort)id);
    }

    public static QuestState Read(NetDataReader reader)
    {
        var state = new QuestState();
        int active = reader.GetByte();
        for (var i = 0; i < active; i++) state.Active[reader.GetUShort()] = reader.GetInt();
        int done = reader.GetByte();
        for (var i = 0; i < done; i++) state.Done.Add(reader.GetUShort());
        return state;
    }

    /// <summary>Drops unknown quests from an older save.</summary>
    public void Normalize()
    {
        foreach (var id in Active.Keys.Where(id => QuestCatalog.Find(id) is null || Done.Contains(id)).ToList()) Active.Remove(id);
        Done = Done.Where(id => QuestCatalog.Find(id) is not null).Distinct().ToList();
    }
}
