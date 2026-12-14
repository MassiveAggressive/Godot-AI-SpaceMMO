namespace SpaceMMO.Shared.Protocol;

/// <summary>What an <see cref="EntitySpawnPacket"/> describes. Values are part of the protocol.</summary>
public enum EntityKind : byte
{
    PlayerShip = 1,
    Npc = 2,
    /// <summary>A pilot's pet: flies with its owner (<see cref="EntitySpawnPacket.OwnerId"/>), fights on its side.</summary>
    Pet = 3,
}
