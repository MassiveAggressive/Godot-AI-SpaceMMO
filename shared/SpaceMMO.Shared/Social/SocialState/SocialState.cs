using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Social;

/// <summary>
/// The player's social standing as the server last loaded it: its group (members, leader), its clan (name, tag, its
/// own role, members) and its friends list. Sent whole whenever something in it changes.
/// </summary>
public sealed class SocialState
{
    /// <summary>Group members, the player included; empty when not in a group.</summary>
    public List<SocialMember> Group { get; init; } = new();
    public string GroupLeader { get; init; } = "";

    /// <summary>Empty when not in a clan.</summary>
    public string ClanName { get; init; } = "";
    public string ClanTag { get; init; } = "";
    public ClanRole ClanRole { get; init; } = ClanRole.Member;
    public List<SocialMember> Clan { get; init; } = new();

    public List<SocialMember> Friends { get; init; } = new();

    public bool InGroup => Group.Count > 0;
    public bool InClan => ClanName.Length > 0;
    public bool IsGroupLeader(string pilotName) => InGroup && GroupLeader == pilotName;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(GroupLeader);
        WriteMembers(writer, Group);
        writer.Put(ClanName);
        writer.Put(ClanTag);
        writer.Put((byte)ClanRole);
        WriteMembers(writer, Clan);
        WriteMembers(writer, Friends);
    }

    public static SocialState Read(NetDataReader reader)
    {
        var leader = reader.GetString(64);
        var group = ReadMembers(reader);
        var clanName = reader.GetString(64);
        var clanTag = reader.GetString(16);
        var role = (ClanRole)reader.GetByte();
        return new SocialState
        {
            GroupLeader = leader,
            Group = group,
            ClanName = clanName,
            ClanTag = clanTag,
            ClanRole = role,
            Clan = ReadMembers(reader),
            Friends = ReadMembers(reader),
        };
    }

    private static void WriteMembers(NetDataWriter writer, List<SocialMember> members)
    {
        writer.Put((ushort)members.Count);
        foreach (var member in members)
        {
            writer.Put(member.Name);
            writer.Put(member.Online);
            writer.Put((ushort)member.MapId);
            writer.Put((byte)member.Role);
        }
    }

    private static List<SocialMember> ReadMembers(NetDataReader reader)
    {
        int count = reader.GetUShort();
        var members = new List<SocialMember>(count);
        for (var i = 0; i < count; i++)
            members.Add(new SocialMember(reader.GetString(64), reader.GetBool(), reader.GetUShort(),
                (ClanRole)reader.GetByte()));
        return members;
    }
}
