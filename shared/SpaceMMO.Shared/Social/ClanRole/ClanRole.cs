namespace SpaceMMO.Shared.Social;

/// <summary>A clan member's rank. Stored in the database and sent over the network: never renumber.</summary>
public enum ClanRole : byte
{
    Leader = 1,
    Member = 2,
}
