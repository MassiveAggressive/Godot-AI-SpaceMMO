namespace SpaceMMO.ZoneServer;

/// <summary>What <see cref="ShipCarry"/> takes from and gives back to the pilot's session (not its ship).</summary>
public interface ICarrySession
{
    /// <summary>Server time the pilot last switched configuration.</summary>
    long LastConfigSwitchMs { get; set; }
    /// <summary>Server time the generator boosts were last counted down.</summary>
    long LastBoostTickMs { get; set; }
    /// <summary>Selling is unlocked (password given once this session).</summary>
    bool SellUnlocked { get; set; }
}
