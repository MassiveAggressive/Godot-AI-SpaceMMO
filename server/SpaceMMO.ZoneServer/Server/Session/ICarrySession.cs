namespace SpaceMMO.ZoneServer;

/// <summary>What <see cref="ShipCarry"/> takes from and gives back to the pilot's session (not its ship).</summary>
public interface ICarrySession
{
    /// <summary>Selling is unlocked (password given once this session).</summary>
    bool SellUnlocked { get; set; }
}
