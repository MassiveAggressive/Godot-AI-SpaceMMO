using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Where something a pilot owns is kept: the inventory at a station (<see cref="Id"/>: the map's), the hold of a ship or that of a pet
/// (their ids). Everything is in one place, and can be used only by a pilot who can reach it (<see cref="HangarState.IsHere(Place)"/>).
/// What is fitted to a ship is not kept anywhere: it is on the ship (<see cref="OwnedItem.Fit"/>).
/// </summary>
public readonly record struct Place(PlaceKind Kind, int Id)
{
    public static Place AtStation(int map) => new(PlaceKind.Station, map);
    public static Place InShip(ShipId ship) => new(PlaceKind.Ship, ship.Value);
    public static Place InPet(int pet) => new(PlaceKind.Pet, pet);

    /// <summary>In the hold of <paramref name="ship"/>.</summary>
    public bool IsIn(ShipId ship) => Kind == PlaceKind.Ship && Id == ship.Value;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put((byte)Kind);
        writer.Put(Id);
    }

    public static Place Read(NetDataReader reader) => new((PlaceKind)reader.GetByte(), reader.GetInt());
}
