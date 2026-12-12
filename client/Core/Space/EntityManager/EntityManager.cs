using System.Collections.Generic;
using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Shared.Protocol;
using GameVector = System.Numerics.Vector2;

namespace SpaceMMO.Client.Space;

/// <summary>Creates, updates and removes ship views as the server reports entities.</summary>
[GlobalClass]
public partial class EntityManager : Node3D
{
    /// <summary>How long a predicted move may wait for the server's answer, on top of the round trip.</summary>
    private const double PredictionGraceMs = 250;

    [Export] public PackedScene ShipScene { get; set; } = null!;
    [Export] public SpaceCamera Camera { get; set; } = null!;

    public ShipView? PlayerShip { get; private set; }
    public int Count => _ships.Count;

    private readonly Dictionary<int, ShipView> _ships = new();

    public override void _Ready()
    {
        var net = NetworkClient.Instance;
        net.EntitySpawned += OnEntitySpawned;
        net.EntityMoved += OnEntityMoved;
        net.EntityDespawned += OnEntityDespawned;
        net.ConnectionLost += Clear;
    }

    public override void _ExitTree()
    {
        var net = NetworkClient.Instance;
        net.EntitySpawned -= OnEntitySpawned;
        net.EntityMoved -= OnEntityMoved;
        net.EntityDespawned -= OnEntityDespawned;
        net.ConnectionLost -= Clear;
    }

    /// <summary>Moves the player's ship right away; the server's answer follows.</summary>
    public void PredictPlayerMove(GameVector target) =>
        PlayerShip?.PredictMoveTo(target, NetworkClient.Instance.RttMs + PredictionGraceMs);

    private void OnEntitySpawned(EntitySpawnPacket spawn)
    {
        if (_ships.TryGetValue(spawn.EntityId, out var existing))
        {
            existing.SetServerMove(spawn.Move);
            return;
        }

        var isPlayer = spawn.EntityId == NetworkClient.Instance.PlayerEntityId;
        var ship = ShipScene.Instantiate<ShipView>();
        AddChild(ship);
        ship.Setup(spawn.EntityId, spawn.Name, isPlayer, spawn.Move);
        _ships.Add(spawn.EntityId, ship);

        if (isPlayer)
        {
            PlayerShip = ship;
            Camera.Follow(ship);
        }
        GD.Print($"[Entities] Spawn {spawn.EntityId} '{spawn.Name}'{(isPlayer ? " (you)" : "")}. Visible: {_ships.Count}.");
    }

    private void OnEntityMoved(EntityMovePacket move)
    {
        if (!_ships.TryGetValue(move.EntityId, out var ship)) return;
        ship.SetServerMove(move.Move);
        if (NetworkClient.Instance.Verbose && !ship.IsPlayer)
            GD.Print($"[Entities] Move {move.EntityId} -> ({move.Move.To.X:F0}, {move.Move.To.Y:F0})");
    }

    private void OnEntityDespawned(int entityId)
    {
        if (!_ships.Remove(entityId, out var ship)) return;
        if (ship == PlayerShip)
        {
            PlayerShip = null;
            Camera.Follow(null);
        }
        ship.QueueFree();
        GD.Print($"[Entities] Despawn {entityId}. Visible: {_ships.Count}.");
    }

    private void Clear()
    {
        foreach (var ship in _ships.Values) ship.QueueFree();
        _ships.Clear();
        PlayerShip = null;
        Camera.Follow(null);
    }
}
