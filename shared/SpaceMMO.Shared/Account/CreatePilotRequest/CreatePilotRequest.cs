using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Account;

/// <summary><c>POST /pilot</c>: first login only; an account has one pilot.</summary>
public sealed record CreatePilotRequest(string Name, Faction Faction);
