using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

/// <summary>Map events written down for assertions, as short strings like "died 3 by 1".</summary>
public sealed class RecordingMapEvents : IMapEvents
{
    public List<string> Log { get; } = new();
    public List<(int attacker, int target, int damage, bool hit)> Shots { get; } = new();
    public List<(int player, int xp, int credits)> Rewards { get; } = new();

    public void ShipSpawned(ShipEntity ship) => Log.Add($"spawned {ship.Id}");
    public void ShipMoved(ShipEntity ship) => Log.Add($"moved {ship.Id}");

    public void ShotFired(ShipEntity attacker, ShipEntity target, int damage, bool hit)
    {
        Shots.Add((attacker.Id, target.Id, damage, hit));
        Log.Add($"shot {attacker.Id}->{target.Id}");
    }

    public void HealthChanged(ShipEntity ship) => Log.Add($"health {ship.Id}");
    public void ShipDied(ShipEntity ship, ShipEntity? killer) => Log.Add($"died {ship.Id} by {killer?.Id ?? 0}");
    public void ShipRemoved(ShipEntity ship) => Log.Add($"removed {ship.Id}");
    public void CombatStateChanged(ShipEntity ship) => Log.Add($"combat {ship.Id}");

    public void Rewarded(ShipEntity player, int xp, int credits)
    {
        Rewards.Add((player.Id, xp, credits));
        Log.Add($"reward {player.Id}");
    }

    public void ShipChanged(ShipEntity ship) => Log.Add($"changed {ship.Id}");
    public void AmmoChanged(ShipEntity ship) => Log.Add($"ammo {ship.Id}");
    public void RespawnDue(ShipEntity ship) => Log.Add($"respawn due {ship.Id}");
}
