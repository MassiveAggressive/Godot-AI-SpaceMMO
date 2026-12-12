using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Account;

/// <summary>The account's pilot as the API reports it.</summary>
public sealed record PilotInfo(string Name, Faction Faction, long Xp, long Credits);
