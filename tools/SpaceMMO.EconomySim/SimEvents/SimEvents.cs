using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.EconomySim;

/// <summary>What the simulated map tells: only rewards and what creatures leave count here.</summary>
internal sealed class SimEvents(Func<SimResult> current) : IMapEvents
{
    public void ShipSpawned(ShipEntity ship) { }
    public void ShipMoved(ShipEntity ship) { }
    public void ShotFired(ShipEntity attacker, ShipEntity target, int damage, bool hit) { }
    public void RocketsFired(ShipEntity attacker, ShipEntity target, int count, ushort seed) { }
    public void RocketHit(int attackerId, ShipEntity target, int damage) { }
    public void HealthChanged(ShipEntity ship) { }
    public void ShipDied(ShipEntity ship, ShipEntity? killer) { }
    public void ShipLost(ShipEntity ship, HangarResult result) { }
    public void ShipRemoved(ShipEntity ship) { }
    public void CombatStateChanged(ShipEntity ship) { }
    public void Rewarded(ShipEntity player, int xp, int credits, int eter)
    {
        var result = current();
        result.Bounty += credits;
        result.PilotXp += xp;
        result.Eter += eter;
        result.Kills++;
    }

    public void LootDropped(ShipEntity owner, Loot loot)
    {
        var dropped = current().Dropped;
        foreach (var (type, units) in loot.Materials) dropped[type] = dropped.GetValueOrDefault(type) + units;
    }

    public void LootGone(ShipEntity? owner, Loot loot, bool collected) { }
    public void WreckLeft(Wreck wreck) { }
    public void WreckTaken(ShipEntity taker, Wreck wreck, string reference) { }
    public void WreckGone(Wreck wreck, bool collected) { }
    public void BlueprintFound(ShipEntity owner, string reference) { }
    public void MaterialsChanged(ShipEntity ship) { }
    public void ProgressChanged(ShipEntity ship, IReadOnlyCollection<SpaceMMO.Shared.Progression.SkillType> raised, IReadOnlyCollection<SpaceMMO.Shared.Economy.ItemType> mastered) { }
    public void CargoFull(ShipEntity ship) { }
    public void ShipChanged(ShipEntity ship) { }
    public void AmmoChanged(ShipEntity ship, AmmoType type) { }
    public void RespawnDue(ShipEntity ship) { }
    public void WarpChanged(ShipEntity ship) { }
    public void WarpBroken(ShipEntity ship) { }
    public void WarpReady(ShipEntity ship, SpaceMMO.Shared.World.WarpTarget target) { }
    public void LaunchersChanged(ShipEntity ship) { }
    public void OreSpawned(Ore ore) { }
    public void OreCollected(ShipEntity collector, Ore ore) { }
    public void Mining(ShipEntity ship, Ore? ore, int cycleMs) { }
    public void NoMiningTool(ShipEntity ship) { }
    public void OreVanished(Ore ore) { }
    public void RichOreAppeared(System.Numerics.Vector2 center) { }
    public void PetLost(ShipEntity owner) { }
}
