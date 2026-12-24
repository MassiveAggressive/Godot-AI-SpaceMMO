namespace SpaceMMO.Shared.Gameplay;

/// <summary>How strong an NPC is among its kind: the ordinary one, its boss, or its uber (only on map 4-5).</summary>
public enum ShipRank : byte
{
    Normal = 0,
    Boss = 1,
    Uber = 2,
}
