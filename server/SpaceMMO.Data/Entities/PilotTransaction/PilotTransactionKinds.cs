namespace SpaceMMO.Data;

/// <summary>Values of <see cref="PilotTransaction.Kind"/>.</summary>
public static class PilotTransactionKinds
{
    /// <summary>Credits and Eter from kills, summed per save (the reference counts the kills).</summary>
    public const string NpcRewards = "npc_rewards";
    /// <summary>Ship, item, drone, upgrade or ammunition bought, in any currency (the reference names it).</summary>
    public const string Purchase = "purchase";
    /// <summary>An item, drone or materials sold, in any currency (the reference names it).</summary>
    public const string Sale = "sale";
    /// <summary>A quest's reward (the reference names the quest).</summary>
    public const string QuestReward = "quest_reward";
    /// <summary>
    /// The ship was destroyed and lost with everything on it (the reference lists it, cut if long); the amounts are what
    /// the insurance paid.
    /// </summary>
    public const string ShipLost = "ship_lost";
    /// <summary>Things taken out of a wreck (the reference names its pilot and lists them, cut if long); no money moves.</summary>
    public const string Wreck = "wreck";
    /// <summary>A production job collected or called off (the reference says which and what); no money moves.</summary>
    public const string Production = "production";
    /// <summary>Free credits or Eter on a development server.</summary>
    public const string DevGrant = "dev_grant";
}
