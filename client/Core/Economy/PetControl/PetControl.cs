using System;
using System.Linq;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.Economy;

/// <summary>
/// The player's side of the pet (<see cref="PetCatalog"/>): whether it is owned and out, its ship in space and the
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

    public OwnedPet? Pet => _hangar.State?.Pet;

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

    public void Launch(bool launch)
    {
        if (Pet is not { } pet) return;
        pet.Out = launch;
        _hangar.Send(HangarActionType.LaunchPet, 0, launch ? 1 : 0);
        _hangar.NotifyChanged();
        if (launch) Launched?.Invoke();
    }

    /// <summary>The pet does <paramref name="module"/> from now on and goes out if it is not (the pet window opens).</summary>
    public void LaunchWith(PetModule module)
    {
        if (Pet is not { } pet) return;
        if (pet.ActiveModule != module) SetModule(module);
        if (!pet.Out) Launch(true);
        else Launched?.Invoke();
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
