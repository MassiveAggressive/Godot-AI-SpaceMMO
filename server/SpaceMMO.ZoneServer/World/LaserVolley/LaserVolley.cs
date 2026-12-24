using SpaceMMO.Shared.Economy;

namespace SpaceMMO.ZoneServer;

/// <summary>What one shot of the lasers a pilot turned on does (<see cref="ShipEntity.LaserSet"/>), and which they are.</summary>
internal sealed record LaserVolley(int DamageMin, int DamageMax, List<OwnedItem> Lasers);
