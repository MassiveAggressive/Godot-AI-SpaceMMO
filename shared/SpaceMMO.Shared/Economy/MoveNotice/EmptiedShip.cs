namespace SpaceMMO.Shared.Economy;

/// <summary>A ship that lost <paramref name="Things"/> items, drones or its pet to another ship (<see cref="MoveNotice"/>).</summary>
public readonly record struct EmptiedShip(ShipId Ship, int Things);
