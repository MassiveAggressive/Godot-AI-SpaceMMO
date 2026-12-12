namespace SpaceMMO.AccountApi;

/// <summary>Where game tickets send players: the zone server address handed out with each ticket.</summary>
public sealed record ApiSettings(string ZoneHost, int ZonePort);
