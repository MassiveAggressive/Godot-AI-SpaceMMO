using Godot;

namespace SpaceMMO.Client.Dev;

/// <summary>
/// A line a drone lines up on in the formation editor: the segment from <paramref name="From"/> to
/// <paramref name="To"/> (metres) covering the drone and every anchor (other drones, the ship's centre) on it.
/// </summary>
public readonly record struct FormationGuide(Vector2 From, Vector2 To, Vector2[] Anchors);
