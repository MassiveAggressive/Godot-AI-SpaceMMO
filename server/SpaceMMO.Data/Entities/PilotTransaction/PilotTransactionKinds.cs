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
    /// <summary>The ship was destroyed: all ships and items lost (the reference lists them, cut if long).</summary>
    public const string FleetLost = "fleet_lost";
    /// <summary>Free credits or Eter on a development server.</summary>
    public const string DevGrant = "dev_grant";
}
