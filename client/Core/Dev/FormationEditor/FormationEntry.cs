using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.Dev;

/// <summary>
/// A formation in the editor's list: one of the game's own (<paramref name="Type"/>, never deleted) or a draft made
/// in the editor (<paramref name="Draft"/>, kept apart from the game).
/// </summary>
public readonly record struct FormationEntry(FormationType Type, string? Draft)
{
    public bool IsDraft => Draft is not null;
}
