namespace SpaceMMO.ZoneServer;

/// <summary>
/// Someone who sees part of the map through a ship: a connected player (<see cref="Session"/> derives from this).
/// <see cref="InterestManager"/> keeps <see cref="Visible"/> and each ship's observer list in step.
/// </summary>
public class Observer
{
    /// <summary>The ship the observer controls and looks through; null until it joins the map.</summary>
    public ShipEntity? Ship { get; set; }

    /// <summary>Ships this observer has been told about (spawned on its client and not despawned since).</summary>
    public IReadOnlyCollection<ShipEntity> VisibleShips => Visible;

    internal HashSet<ShipEntity> Visible { get; } = new();
}
