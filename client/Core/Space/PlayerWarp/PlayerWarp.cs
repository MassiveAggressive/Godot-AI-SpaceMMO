using System.Linq;
using Godot;
using SpaceMMO.Client.Combat;
using SpaceMMO.Client.Net;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;
using GameVector = System.Numerics.Vector2;

namespace SpaceMMO.Client.Space;

/// <summary>
/// The player's warp commands and what the menu needs to know (<see cref="UI.WarpMenu"/>): where J J leads. The server
/// decides everything; how far a warp is comes from <see cref="NetworkClient.Warp"/>.
/// </summary>
public sealed class PlayerWarp
{
    /// <summary>A warp or a passage is sent at most this often (the server answers with a state, a new map or a notice).</summary>
    private const double RetryMs = 300;

    private readonly EntityManager _entities;
    private readonly PlayerCombat _combat;
    private double _nextLocalMs;
    /// <summary>The map the player was on until now.</summary>
    private MapDefinition? _map;
    /// <summary>The tower last set off from (or the one nearest to where that was in the open).</summary>
    private TowerDefinition? _departed;
    /// <summary>The map with the portal the player last came through.</summary>
    private int _cameFrom;

    public PlayerWarp(EntityManager entities, PlayerCombat combat)
    {
        (_entities, _combat) = (entities, combat);
        _map = NetworkClient.Instance.CurrentMap;
        NetworkClient.Instance.Joined += OnJoined;
        NetworkClient.Instance.WarpChanged += OnWarpChanged;
    }

    public void Detach()
    {
        NetworkClient.Instance.Joined -= OnJoined;
        NetworkClient.Instance.WarpChanged -= OnWarpChanged;
    }

    /// <summary>The player's ship is on a map and may set off (or pass a portal).</summary>
    public bool CanAct => NetworkClient.Instance.CurrentState == NetworkClient.State.InGame && !_combat.IsDead
                          && _entities.PlayerShip is not null && NetworkClient.Instance.CurrentMap is not null;

    private GameVector Position => _entities.PlayerShip?.GamePosition ?? _entities.LastPlayerPosition;

    /// <summary>The tower whose safe zone the ship is in, if any.</summary>
    public TowerDefinition? Here => CanAct ? NetworkClient.Instance.CurrentMap!.TowerAt(Position) : null;

    /// <summary>The portal the ship is at, if any.</summary>
    public PortalDefinition? Portal =>
        CanAct && NetworkClient.Instance.CurrentMap is { } map && map.IsAtPortal(Position) ? map.Portal : null;

    /// <summary>
    /// Where J J leads: the tower the ship last set off from in this system; after coming to the system, or when it is at that
    /// tower, the farther tower of the map it is on.
    /// </summary>
    public TowerDefinition? Back
    {
        get
        {
            if (!CanAct || NetworkClient.Instance.CurrentMap is not { } map) return null;
            return _departed is { } tower && WarpRules.CanReach(map.Id, tower.MapId) && tower != Here
                ? tower
                : WarpRules.DefaultTower(map, map.Id, Position);
        }
    }

    /// <summary>Where J J leads at a portal: to the system last come from, else to the first one.</summary>
    public int PortalBack(PortalDefinition portal) => portal.Exits.Contains(_cameFrom) ? _cameFrom : portal.Exits[0];

    /// <summary>Gets the ship ready to warp to a tower.</summary>
    public void To(TowerDefinition tower)
    {
        if (!MaySend()) return;
        NetworkClient.Instance.Send(new WarpPacket(tower.MapId, tower.Side));
        GD.Print($"[Warp] To {MapCatalog.Get(tower.MapId).Name}, {tower.Side}.");
    }

    /// <summary>Warps to a planet or moon: to its left tower, or to the farther one of the map the ship is on.</summary>
    public void To(int mapId)
    {
        if (CanAct) To(WarpRules.DefaultTower(MapCatalog.Get(mapId), NetworkClient.Instance.CurrentMap!.Id, Position));
    }

    /// <summary>Passes the portal to another system.</summary>
    public void Pass(int mapId)
    {
        if (!MaySend()) return;
        NetworkClient.Instance.Send(new JumpPacket(mapId));
        GD.Print($"[Warp] Through the portal to {MapCatalog.Get(mapId).Name}.");
    }

    /// <summary>Calls off the warp the ship is getting ready for; false if there is none.</summary>
    public bool Cancel()
    {
        if (NetworkClient.Instance.Warp.Phase != WarpPhase.Preparing) return false;
        NetworkClient.Instance.Send(new WarpCancelPacket());
        return true;
    }

    private bool MaySend()
    {
        if (!CanAct || NetworkClient.LocalNowMs < _nextLocalMs) return false;
        _nextLocalMs = NetworkClient.LocalNowMs + RetryMs;
        return true;
    }

    private void OnWarpChanged(WarpStatePacket warp)
    {
        if (warp.Phase != WarpPhase.Travelling || NetworkClient.Instance.CurrentMap is not { } map) return;
        _departed = map.Towers.MinBy(tower => GameVector.Distance(tower.Position, Position));
    }

    private void OnJoined(WelcomePacket welcome)
    {
        var map = NetworkClient.Instance.CurrentMap;
        // Through a portal, not by death: that one leads to a base.
        if (_map?.Portal is not null && map?.Portal is { } portal && portal.Exits.Contains(_map.Id)) _cameFrom = _map.Id;
        _map = map;
    }
}
