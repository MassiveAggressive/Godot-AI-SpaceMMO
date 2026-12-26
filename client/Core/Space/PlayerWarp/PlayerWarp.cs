using Godot;
using SpaceMMO.Client.Combat;
using SpaceMMO.Client.Net;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.Space;

/// <summary>
/// The player's warp and portal commands (<see cref="UI.WarpMenu"/>). The server decides everything; how far getting ready
/// is comes from <see cref="NetworkClient.Warp"/>. Another choice meanwhile changes where the ship goes.
/// </summary>
public sealed class PlayerWarp(EntityManager entities, PlayerCombat combat)
{
    /// <summary>A command is sent at most this often (the server answers with a state, a new map or a notice).</summary>
    private const double RetryMs = 300;

    private double _nextLocalMs;

    /// <summary>The player's ship is on a map and may set off (or pass a portal).</summary>
    public bool CanAct => NetworkClient.Instance.CurrentState == NetworkClient.State.InGame && !combat.IsDead
                          && entities.PlayerShip is not null && NetworkClient.Instance.CurrentMap is not null;

    /// <summary>The portal the ship is at, if any.</summary>
    public PortalDefinition? Portal =>
        CanAct && NetworkClient.Instance.CurrentMap is { } map && map.IsAtPortal(entities.PlayerShip!.GamePosition) ? map.Portal : null;

    /// <summary>Whether the ship can warp to a planet or moon from where it is.</summary>
    public bool CanReach(int mapId) => NetworkClient.Instance.CurrentMap is { } here && WarpRules.CanReach(here.Id, mapId);

    /// <summary>Gets the ship ready to warp to a tower.</summary>
    public void To(TowerDefinition tower)
    {
        if (!CanReach(tower.MapId) || !MaySend()) return;
        NetworkClient.Instance.Send(new WarpPacket(tower.MapId, tower.Side));
        GD.Print($"[Warp] To {MapCatalog.Get(tower.MapId).Name}, {tower.Side}.");
    }

    /// <summary>Warps to a planet or moon itself: to its left tower.</summary>
    public void To(int mapId) => To(MapCatalog.Get(mapId).Tower(TowerSide.Left));

    /// <summary>Gets the ship ready to pass the portal to another system.</summary>
    public void Pass(int mapId)
    {
        if (!MaySend()) return;
        NetworkClient.Instance.Send(new JumpPacket(mapId));
        GD.Print($"[Warp] Through the portal to {MapCatalog.Get(mapId).Name}.");
    }

    /// <summary>Calls off the warp or passage the ship is getting ready for; false if there is none.</summary>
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
}
