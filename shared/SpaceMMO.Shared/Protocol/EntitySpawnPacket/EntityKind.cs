namespace SpaceMMO.Shared.Protocol;

/// <summary>What an <see cref="EntitySpawnPacket"/> describes. Values are part of the protocol.</summary>
public enum EntityKind : byte
{
    PlayerShip = 1,
    Npc = 2,
}
