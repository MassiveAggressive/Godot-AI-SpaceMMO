using LiteNetLib.Utils;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Movement;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client: an entity came into view (or the client just arrived and sees it for the first time).
/// Maximums are sent because a player's depend on its equipment. <see cref="Faction"/> is 0 and <see cref="ClanTag"/> empty for NPCs.
/// <see cref="Drones"/> is the ship's drones (<see cref="Economy.DroneLook"/>). <see cref="OwnerId"/> is the pilot's ship
/// for a pet (0 otherwise).
/// </summary>
public readonly record struct EntitySpawnPacket(
    int EntityId, EntityKind Kind, ShipType ShipType, string Name, MoveState Move, int Hull, int Shield,
    int MaxHull, int MaxShield, Faction Faction, string ClanTag = "", int Drones = 0, int OwnerId = 0) : IPacket
{
    public PacketType Type => PacketType.EntitySpawn;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(EntityId);
        writer.Put((byte)Kind);
        writer.Put((byte)ShipType);
        writer.Put(Name);
        Move.Serialize(writer);
        writer.Put(Hull);
        writer.Put(Shield);
        writer.Put(MaxHull);
        writer.Put(MaxShield);
        writer.Put((byte)Faction);
        writer.Put(ClanTag);
        writer.Put(Drones);
        writer.Put(OwnerId);
    }

    public static EntitySpawnPacket Read(NetDataReader reader) => new(
        reader.GetInt(), (EntityKind)reader.GetByte(), (ShipType)reader.GetByte(), reader.GetString(),
        MoveState.Read(reader), reader.GetInt(), reader.GetInt(), reader.GetInt(), reader.GetInt(),
        (Faction)reader.GetByte(), reader.GetString(16), reader.GetInt(), reader.GetInt());
}
