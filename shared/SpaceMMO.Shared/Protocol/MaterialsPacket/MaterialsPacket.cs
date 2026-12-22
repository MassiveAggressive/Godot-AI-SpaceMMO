using LiteNetLib.Utils;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client (owner only): the materials part of the hangar (<see cref="HangarState.SerializeMaterials"/>):
/// counts, which are in use, the shield and speed boosts' time left, the laser rounds still strengthened. Sent when it
/// changes (a box collected, a unit used up, a boost started or ended). The pet's hold goes with it.
/// </summary>
public readonly record struct MaterialsPacket(HangarState State) : IPacket
{
    public PacketType Type => PacketType.Materials;

    public void Serialize(NetDataWriter writer) => State.SerializeMaterials(writer);

    /// <summary>A hangar holding only the materials part (and a pet holding only its hold).</summary>
    public static MaterialsPacket Read(NetDataReader reader)
    {
        var state = new HangarState { Pet = new OwnedPet() };
        state.ReadMaterials(reader);
        return new MaterialsPacket(state);
    }
}
