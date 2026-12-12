using System.Numerics;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// A pilot's progress at one moment, queued for saving. <see cref="Xp"/> and <see cref="Credits"/> are the new
/// totals; <see cref="CreditsEarned"/> (from <see cref="Kills"/> kills) since the previous save goes to the audit log.
/// </summary>
public sealed record PilotSnapshot(long PilotId, long Xp, long Credits, Vector2 Position, long CreditsEarned, int Kills);
