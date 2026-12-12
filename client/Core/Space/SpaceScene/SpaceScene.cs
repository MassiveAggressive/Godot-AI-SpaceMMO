using Godot;

namespace SpaceMMO.Client.Space;

/// <summary>
/// Root of the space view: environment, map floor, ships, camera and input. The children do the work; this node
/// is where map-wide behaviour (map changes, effects) will live.
/// </summary>
[GlobalClass]
public partial class SpaceScene : Node3D
{
}
