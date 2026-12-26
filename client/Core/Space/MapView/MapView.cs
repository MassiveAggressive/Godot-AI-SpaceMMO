using System.Collections.Generic;
using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.Space;

/// <summary>
/// The fixed parts of the current map: its warp towers and, if it has them, the portal and the base station. Rebuilt whenever the
/// server puts the player on a map (<see cref="NetworkClient.Joined"/>). Before joining it shows the default map.
/// </summary>
[GlobalClass]
public partial class MapView : Node3D
{
    [Export] public PackedScene TowerScene { get; set; } = null!;
    [Export] public PackedScene PortalScene { get; set; } = null!;
    [Export] public Station Station { get; set; } = null!;

    /// <summary>The towers and the portal.</summary>
    private readonly List<Node3D> _places = new();

    public MapDefinition Map { get; private set; } = MapCatalog.Default;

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
        foreach (var place in _places) place.QueueFree();
        _places.Clear();
        foreach (var definition in map.Towers)
        {
            var tower = TowerScene.Instantiate<WarpTower>();
            AddChild(tower);
            tower.Setup(definition);
            _places.Add(tower);
        }
        if (map.Portal is { } way)
        {
            var portal = PortalScene.Instantiate<SystemPortal>();
            AddChild(portal);
            portal.Setup(way);
            _places.Add(portal);
        }
        Station.Place(map);
    }
}
