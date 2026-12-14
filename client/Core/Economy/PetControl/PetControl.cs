using System;
using System.Linq;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.Economy;

/// <summary>
/// The player's side of the pet (<see cref="PetCatalog"/>): whether it is owned and out, its ship in space, how long
/// until a destroyed pet can be launched again, and the commands (launch, module, what it collects, fitting). The
/// pet window and the quick bar share it; the server decides, and its hangar answer is what counts.
/// </summary>
public sealed class PetControl : IDisposable
{
    private readonly PlayerHangar _hangar;
    private readonly EntityManager _entities;
    private int _lastPetId;
    private double _readyAtLocalMs;

    public PetControl(PlayerHangar hangar, EntityManager entities)
    {
        _hangar = hangar;
        _entities = entities;
        NetworkClient.Instance.EntityDied += OnEntityDied;
    }

    public void Dispose() => NetworkClient.Instance.EntityDied -= OnEntityDied;

    public OwnedPet? Pet => _hangar.State?.Pet;

    /// <summary>The pet's ship in space (only while it is in view, which it always is near its pilot).</summary>
    public ShipView? Ship
    {
        get
        {
            var ship = _entities.Find(_lastPetId) is { IsOwnPet: true } known ? known : _entities.Ships.FirstOrDefault(s => s.IsOwnPet);
            if (ship is not null) _lastPetId = ship.EntityId;
            return ship;
        }
    }

    /// <summary>Milliseconds until a destroyed pet can be launched again (0 when it can).</summary>
    public double ReadyInMs => Math.Max(0, _readyAtLocalMs - NetworkClient.LocalNowMs);

    public void Launch(bool launch)
    {
        if (Pet is not { } pet) return;
        pet.Out = launch && ReadyInMs <= 0;
        _hangar.Send(HangarActionType.LaunchPet, 0, launch ? 1 : 0);
        _hangar.NotifyChanged();
    }

    public void SetModule(PetModule module)
    {
        if (Pet is not { } pet || (module != PetModule.None && !pet.Fitted.Contains(module))) return;
        pet.ActiveModule = module;
        _hangar.Send(HangarActionType.SetPetModule, (int)module);
        _hangar.NotifyChanged();
    }

    public void SetCollect(PetCollectGroup groups)
    {
        if (Pet is not { } pet) return;
        pet.CollectGroups = groups;
        _hangar.Send(HangarActionType.SetPetCollect, (int)groups);
        _hangar.NotifyChanged();
    }

    /// <summary>Fits an item to the pet in the active configuration, or takes it off (at the station).</summary>
    public void Equip(int itemId, bool on)
    {
        if (_hangar.State is not { } state) return;
        _hangar.Send(on ? HangarActionType.EquipPet : HangarActionType.UnequipPet, itemId, state.ActiveConfig);
    }

    /// <summary>Puts a module into a slot or takes it out (at the station).</summary>
    public void Fit(PetModule module, bool fit) => _hangar.Send(HangarActionType.FitPetModule, (int)module, fit ? 1 : 0);

    private void OnEntityDied(DeathPacket death)
    {
        var ours = (death.EntityId == _lastPetId && _lastPetId != 0) || _entities.Find(death.EntityId) is { IsOwnPet: true };
        if (!ours) return;
        _readyAtLocalMs = NetworkClient.LocalNowMs + PetCatalog.RelaunchDelayMs;
        _lastPetId = 0;
    }
}
