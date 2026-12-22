using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.Economy;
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

    public List<(int attacker, int target, int count)> Rockets { get; } = new();
    public List<(int attacker, int target, int damage)> RocketHits { get; } = new();

    public void RocketsFired(ShipEntity attacker, ShipEntity target, int count, ushort seed)
    {
        Rockets.Add((attacker.Id, target.Id, count));
        Log.Add($"rockets {attacker.Id}->{target.Id} x{count}");
    }

    public void RocketHit(int attackerId, ShipEntity target, int damage)
    {
        RocketHits.Add((attackerId, target.Id, damage));
        Log.Add($"rocket hit {attackerId}->{target.Id}");
    }

    public void HealthChanged(ShipEntity ship) => Log.Add($"health {ship.Id}");
    public void ShipDied(ShipEntity ship, ShipEntity? killer) => Log.Add($"died {ship.Id} by {killer?.Id ?? 0}");
    public void ShipRemoved(ShipEntity ship) => Log.Add($"removed {ship.Id}");
    public void CombatStateChanged(ShipEntity ship) => Log.Add($"combat {ship.Id}");

    public List<int> EterRewards { get; } = new();
    public List<Loot> Loot { get; } = new();
    public List<(int loot, bool collected)> LootGone { get; } = new();

    public void Rewarded(ShipEntity player, int xp, int credits, int eter)
    {
        Rewards.Add((player.Id, xp, credits));
        EterRewards.Add(eter);
        Log.Add($"reward {player.Id}");
    }

    public void LootDropped(ShipEntity owner, Loot loot)
    {
        Loot.Add(loot);
        Log.Add($"loot {loot.Id} for {owner.Id}");
    }

    void IMapEvents.LootGone(ShipEntity? owner, Loot loot, bool collected)
    {
        LootGone.Add((loot.Id, collected));
        Log.Add($"loot gone {loot.Id} {collected}");
    }

    public void MaterialsChanged(ShipEntity ship) => Log.Add($"materials {ship.Id}");
    public void ProgressChanged(ShipEntity ship) => Log.Add($"progress {ship.Id}");

    public int CargoFullCount { get; private set; }

    public void CargoFull(ShipEntity ship) => CargoFullCount++;

    public void ShipChanged(ShipEntity ship) => Log.Add($"changed {ship.Id}");
    public void AmmoChanged(ShipEntity ship, AmmoType type) => Log.Add($"ammo {ship.Id} {type}");
    public void RespawnDue(ShipEntity ship) => Log.Add($"respawn due {ship.Id}");

    public void PetLost(ShipEntity owner) => Log.Add($"pet lost {owner.Id}");

    public List<LauncherPacket> Launchers { get; } = new();
    public List<Mine> MinesLaid { get; } = new();
    public List<(int mine, bool exploded)> MinesGone { get; } = new();

    public void LaunchersChanged(ShipEntity ship) => Launchers.Add(ship.LauncherState);

    public List<(int ship, float factor)> SpeedChanges { get; } = [];

    public void SpeedChanged(ShipEntity ship) => SpeedChanges.Add((ship.Id, ship.SlowFactor));

    public void MineLaid(ShipEntity layer, Mine mine)
    {
        MinesLaid.Add(mine);
        Log.Add($"mine {mine.Id} by {layer.Id}");
    }

    public void MineGone(Mine mine, bool exploded)
    {
        MinesGone.Add((mine.Id, exploded));
        Log.Add($"mine gone {mine.Id} {exploded}");
    }

    public List<Ore> OresSpawned { get; } = [];
    public List<(int collector, Ore ore)> OresCollected { get; } = [];

    public void OreSpawned(Ore ore) => OresSpawned.Add(ore);

    public void OreCollected(ShipEntity collector, Ore ore) => OresCollected.Add((collector.Id, ore));

    public List<Ore> OresVanished { get; } = [];
    public List<System.Numerics.Vector2> RichFields { get; } = [];

    public void OreVanished(Ore ore) => OresVanished.Add(ore);

    public void RichOreAppeared(System.Numerics.Vector2 center) => RichFields.Add(center);
}
