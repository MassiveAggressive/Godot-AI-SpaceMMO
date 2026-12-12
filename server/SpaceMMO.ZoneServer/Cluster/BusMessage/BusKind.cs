namespace SpaceMMO.ZoneServer;

/// <summary>What a <see cref="BusMessage"/> is about.</summary>
public enum BusKind
{
    /// <summary>A chat line for <see cref="BusMessage.Pilots"/> (everyone if null).</summary>
    Chat = 1,
    /// <summary>The social state of <see cref="BusMessage.Pilots"/> changed: reload it.</summary>
    SocialChanged = 2,
    /// <summary><see cref="BusMessage.Pilots"/>[0] is invited by <see cref="BusMessage.From"/>.</summary>
    Invite = 3,
    /// <summary>A notice (<see cref="BusMessage.Text"/>) for <see cref="BusMessage.Pilots"/>.</summary>
    Notice = 4,
    /// <summary>
    /// <see cref="BusMessage.Pilots"/>[0] logs in on another server: <see cref="BusMessage.ServerId"/>, if it plays
    /// there, must log it out (and save it).
    /// </summary>
    Kick = 5,
}
