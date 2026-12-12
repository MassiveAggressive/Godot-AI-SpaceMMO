using Godot;
using GameVector = System.Numerics.Vector2;

namespace SpaceMMO.Client.Space;

/// <summary>The game plane (x, y) in meters is Godot's (x, 0, y).</summary>
public static class WorldCoords
{
    public static Vector3 ToGodot(GameVector point, float height = 0f) => new(point.X, height, point.Y);

    public static GameVector ToGame(Vector3 point) => new(point.X, point.Z);
}
