using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.ZoneServer;

/// <summary>A pilot as loaded from the database: what a zone server needs to put it on the map.</summary>
public sealed record PilotRecord(long Id, string Name, Faction Faction, long Xp, int MapId, Vector2? Position,
    HangarState Hangar);
