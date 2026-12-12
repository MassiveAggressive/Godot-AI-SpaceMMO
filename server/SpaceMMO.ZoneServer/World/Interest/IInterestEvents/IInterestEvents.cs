namespace SpaceMMO.ZoneServer;

/// <summary>Visibility changes reported by <see cref="InterestManager"/>.</summary>
public interface IInterestEvents
{
    /// <summary>The ship came into view: the observer needs its full state (a spawn).</summary>
    void Entered(Observer observer, ShipEntity ship);

    /// <summary>The ship went out of view while still on the map: the observer forgets it (a despawn).</summary>
    void Left(Observer observer, ShipEntity ship);
}
