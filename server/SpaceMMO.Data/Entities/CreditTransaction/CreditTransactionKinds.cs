namespace SpaceMMO.Data;

/// <summary>Values of <see cref="CreditTransaction.Kind"/>.</summary>
public static class CreditTransactionKinds
{
    public const string NpcRewards = "npc_rewards";
    /// <summary>Ship, item, upgrade or ammunition bought (negative credits; the reference names it).</summary>
    public const string Purchase = "purchase";
    /// <summary>A drone sold back (positive credits; the reference names it).</summary>
    public const string Sale = "sale";
    /// <summary>Free credits on a development server.</summary>
    public const string DevGrant = "dev_grant";
}
