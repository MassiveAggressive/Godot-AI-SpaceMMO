using SpaceMMO.Shared.Economy;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// What happened on a map, reported by <see cref="Map"/> as it happens. The zone server turns these into packets
/// for the clients that can see them; tests record them.
/// </summary>
public interface IMapEvents
{
    /// <summary>A ship appeared: a player joined or respawned, or an NPC spawned.</summary>
    void ShipSpawned(ShipEntity ship);

    /// <summary>A ship changed course (<see cref="ShipEntity.Move"/>).</summary>
    void ShipMoved(ShipEntity ship);

    void ShotFired(ShipEntity attacker, ShipEntity target, int damage, bool hit);

    /// <summary><paramref name="count"/> guided rockets left <paramref name="attacker"/> for <paramref name="target"/>.</summary>
    void RocketsFired(ShipEntity attacker, ShipEntity target, int count, ushort seed);

    /// <summary>A rocket reached <paramref name="target"/> (its attacker may have left the map since).</summary>
    void RocketHit(int attackerId, ShipEntity target, int damage);

    /// <summary>Hull or shield changed; at most once per ship per tick.</summary>
    void HealthChanged(ShipEntity ship);

    /// <summary>A ship was destroyed. Clients remove it; there is no separate removal event.</summary>
    void ShipDied(ShipEntity ship, ShipEntity? killer);

    /// <summary>A ship left the map without dying (a player disconnected).</summary>
    void ShipRemoved(ShipEntity ship);

    /// <summary>The ship's target or attack state changed (by a command or by the server).</summary>
    void CombatStateChanged(ShipEntity ship);

    /// <summary>A player killed an NPC; <paramref name="eter"/> is paid only on maps of tier 5 and beyond.</summary>
    void Rewarded(ShipEntity player, int xp, int credits, int eter);

    /// <summary>An NPC <paramref name="owner"/> killed left materials behind for it.</summary>
    void LootDropped(ShipEntity owner, Loot loot);

    /// <summary>
    /// A loot box is gone: collected by <paramref name="owner"/> (<paramref name="collected"/>), or left too long
    /// (<paramref name="owner"/> null if it is no longer on the map).
    /// </summary>
    void LootGone(ShipEntity? owner, Loot loot, bool collected);

    /// <summary>Shots used up a unit of a material (Lumen, Pyrox) that strengthened them.</summary>
    void MaterialsChanged(ShipEntity ship);

    /// <summary>A pilot's skills or quests moved on (a kill, materials collected).</summary>
    void ProgressChanged(ShipEntity ship);

    /// <summary>The ship's hold is full: what it went to collect stays where it is.</summary>
    void CargoFull(ShipEntity ship);

    /// <summary>A player's ship type or maximums changed (other ship, other equipment).</summary>
    void ShipChanged(ShipEntity ship);

    /// <summary>
    /// Shots used some of a player's ammunition of <paramref name="type"/> (laser ammunition or rockets), or the
    /// laser ammunition ran out and the selection fell back to standard.
    /// </summary>
    void AmmoChanged(ShipEntity ship, AmmoType type);

    /// <summary>
    /// A destroyed player's wait is over on a map that is not one of its faction's bases. The map does not bring it
    /// back: the listener takes it off the map (to the nearer base station) or calls <see cref="Map.Respawn"/>. Raised every
    /// update until one of the two happens.
    /// </summary>
    void RespawnDue(ShipEntity ship);

    /// <summary>A player's launchers or mine layer changed (loaded, fired, reloaded): <see cref="ShipEntity.LauncherState"/>.</summary>
    void LaunchersChanged(ShipEntity ship);

    /// <summary>The ship's speed share changed (<see cref="ShipEntity.SlowFactor"/>): its pilot predicts its moves with it.</summary>
    void SpeedChanged(ShipEntity ship);

    /// <summary><paramref name="layer"/> laid a mine.</summary>
    void MineLaid(ShipEntity layer, Mine mine);

    /// <summary>A mine went off (<paramref name="exploded"/>; its effects come as damage and moves) or went away.</summary>
    void MineGone(Mine mine, bool exploded);

    /// <summary>An ore crystal grew in a field (everyone on the map sees it).</summary>
    void OreSpawned(Ore ore);

    /// <summary><paramref name="collector"/> picked up an ore crystal: one unit of it is the pilot's.</summary>
    void OreCollected(ShipEntity collector, Ore ore);

    /// <summary>What was left of a rich field went with it.</summary>
    void OreVanished(Ore ore);

    /// <summary>A rich ore field (<see cref="SpaceMMO.Shared.World.RichOre"/>) turned up around <paramref name="center"/>.</summary>
    void RichOreAppeared(System.Numerics.Vector2 center);

    /// <summary>The player's pet was destroyed (or blew itself up): it is back in the hangar for a while.</summary>
    void PetLost(ShipEntity owner);
}
