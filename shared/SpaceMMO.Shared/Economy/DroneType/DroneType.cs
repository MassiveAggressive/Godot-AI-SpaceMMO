namespace SpaceMMO.Shared.Economy;

/// <summary>Kinds of drones. Values are part of the protocol and of saved hangars: never renumber.</summary>
public enum DroneType : byte
{
    Spark = 1,
    Sentinel = 2,
    Guardian = 3,
}
