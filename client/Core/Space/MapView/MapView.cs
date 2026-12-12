using System.Collections.Generic;
using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.Space;

/// <summary>
/// The fixed parts of the current map: its jump gates and, if it has one, the base station. Rebuilt whenever the
/// server puts the player on a map (<see cref="NetworkClient.Joined"/>). Before joining it shows the default map.
/// </summary>
[GlobalClass]
public partial class MapView : Node3D
{
    [Export] public PackedScene GateScene { get; set; } = null!;
    [Export] public Station Station { get; set; } = null!;

    private readonly List<JumpGate> _gates = new();

    public MapDefinition Map { get; private set; } = MapCatalog.Default;
    public IReadOnlyList<JumpGate> Gates => _gates;

    public override void _Ready()
    {
        NetworkClient.Instance.Joined += OnJoined;
        Build(NetworkClient.Instance.CurrentMap ?? MapCatalog.Default);
    }

    public override void _ExitTree() => NetworkClient.Instance.Joined -= OnJoined;

    private void OnJoined(WelcomePacket welcome) => Build(NetworkClient.Instance.CurrentMap ?? MapCatalog.Default);

    private void Build(MapDefinition map)
    {
        Map = map;
        foreach (var gate in _gates) gate.QueueFree();
        _gates.Clear();
        foreach (var definition in map.Gates)
        {
            var gate = GateScene.Instantiate<JumpGate>();
            AddChild(gate);
            gate.Setup(definition);
            _gates.Add(gate);
        }
        Station.Visible = map.HasStation;
    }
}
