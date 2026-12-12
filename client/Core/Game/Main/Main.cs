using Godot;

namespace SpaceMMO.Client.Game;

/// <summary>
/// Root of the main scene. For now it only hosts the Phase 0 connection status screen; from Phase 1 on it
/// switches between screens (login, space).
/// </summary>
[GlobalClass]
public partial class Main : Control
{
}
