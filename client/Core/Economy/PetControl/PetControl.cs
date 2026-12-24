using System;
using System.Linq;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.Economy;

/// <summary>
/// The player's side of the pet (<see cref="PetCatalog"/>) with the ship flown: whether there is one and it is out, its ship in space and the
/// commands (launch, module, what it collects). The pet window and the quick bar share it; the server decides, and its hangar answer is what counts.
/// </summary>
public sealed class PetControl
{
    private readonly PlayerHangar _hangar;
    private readonly EntityManager _entities;
    private int _lastPetId;

    public PetControl(PlayerHangar hangar, EntityManager entities)
    {
        _hangar = hangar;
        _entities = entities;
    }

    /// <summary>The pet put with the ship flown, if there is one.</summary>
    public OwnedPet? Pet => _hangar.State?.ActivePet;

    /// <summary>Why there is no pet to launch: none is owned, or none is with this ship.</summary>
    public string WhyNone => _hangar.State is { Pets.Count: > 0 } state
        ? HangarRules.Message(ShipCatalog.Get(state.ActiveType).PetBay ? HangarError.PetNotOnShip : HangarError.ShipTooWeak)
        : "Petin yok. Mağazanın Pet bölümünden alabilirsin.";

    /// <summary>The pet was launched (by key or quick bar): the pet window opens.</summary>
    public event Action? Launched;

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

    public void Launch(bool launch) => Launch(launch, null);

    /// <summary>Launches (switching to <paramref name="module"/> in the same command) or calls the pet back.</summary>
    private void Launch(bool launch, PetModule? module)
    {
        if (Pet is not { } pet) return;
        pet.Out = launch;
        if (module is { } use && (use == PetModule.None || pet.Fitted.Contains(use))) pet.ActiveModule = use;
        _hangar.Send(HangarActionType.LaunchPet, 0, launch ? 1 : 0, module is { } chosen ? (int)chosen + 1 : 0);
        _hangar.NotifyChanged();
        if (launch) Launched?.Invoke();
    }

    /// <summary>Whether the pet is out in space (it may be marked out while its ship is gone).</summary>
    public bool IsOut => Pet is { Out: true } && Ship is not null;

    /// <summary>
    /// The pet does <paramref name="module"/> from now on; if it is not out, it goes out with it, in one command (the
    /// pet window opens).
    /// </summary>
    public void LaunchWith(PetModule module)
    {
        if (Pet is null) return;
        if (!IsOut) Launch(true, module);
        else
        {
            SetModule(module);
            Launched?.Invoke();
        }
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
}
