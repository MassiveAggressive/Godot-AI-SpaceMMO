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
    void RocketsFired(ShipEntity attacker, ShipEntity target, int count);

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

    void Rewarded(ShipEntity player, int xp, int credits);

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
}
