using System;
using System.Collections.Generic;
using System.Linq;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.UI;

/// <summary>
/// What the hangar, equipment and inventory windows share: the ship being edited (<see cref="Ship"/>, chosen in the
/// hangar; it need not be the one flown), whether changes are possible now (<see cref="Docked"/>), the commands that put
/// things on that ship, take them off and carry them between places, and which pane or window spoke to the server last (it
/// shows the refusals). While a fitting is tried out (<see cref="Trial"/>) the equipment window shows and changes that instead; nothing
/// of it reaches the server.
/// </summary>
public sealed class HangarDesk
{
    public const string NotDocked = "Donanım yalnızca üs istasyonunda değiştirilir.";

    public PlayerHangar Hangar { get; }
    private readonly Func<bool> _isDocked;
    private readonly Func<bool> _isAtOutpost;
    private readonly Func<bool> _isPetNear;
    private ShipId? _edited;

    /// <summary>Another ship is edited now.</summary>
    public event Action? ShipChanged;

    /// <summary>The fitting being tried out in the equipment window (null: it shows the real ship).</summary>
    public FittingTrial? Trial { get; private set; }

    /// <summary>What is tried out changed.</summary>
    public event Action? TrialChanged;

    /// <summary>The pane or window that sent the last command, if it is one of these.</summary>
    public Godot.Control? Speaker { get; set; }

    /// <summary>Asks before selling (set by the HUD).</summary>
    public SellPrompt Selling { get; set; } = null!;

    /// <summary>Where things put on the ship without a place named go first: what the equipment window shows (set by it).</summary>
    public Func<int>? Aim { get; set; }

    public HangarDesk(PlayerHangar hangar, Func<bool> isDocked, Func<bool> isAtOutpost, Func<bool> isPetNear)
    {
        Hangar = hangar;
        _isDocked = isDocked;
        _isAtOutpost = isAtOutpost;
        _isPetNear = isPetNear;
    }

    public HangarState? State => Hangar.State;

    public bool Docked => _isDocked();

    /// <summary>The ship edited: the one chosen while it is owned, else the one flown.</summary>
    public ShipId Ship(HangarState state) => _edited is { } ship && state.Owns(ship) ? ship : state.ActiveShip;

    /// <summary>Edits <paramref name="ship"/> from now on (null: whichever is flown).</summary>
    public void Edit(ShipId? ship)
    {
        if (ship is not null) EndTrial();
        if (_edited == ship) return;
        _edited = ship;
        ShipChanged?.Invoke();
    }

    // ---- Trying a fitting out ----

    /// <summary>Tries a fitting out in place of the one there was, if any.</summary>
    public void Try(FittingTrial trial)
    {
        Trial = trial;
        ShipChanged?.Invoke();
    }

    public void EndTrial()
    {
        if (Trial is null) return;
        Trial = null;
        ShipChanged?.Invoke();
    }

    /// <summary>Changes what is tried out; returns why it was refused, or an empty text.</summary>
    public string Change(Func<FittingTrial, HangarResult> change)
    {
        if (Trial is not { } trial) return "";
        trial.State.Skills = State?.Skills ?? trial.State.Skills; // as they are now
        var result = change(trial);
        TrialChanged?.Invoke();
        return result.Ok || result.Error == HangarError.AlreadyEquipped ? "" : HangarRules.Message(result.Error, result.Missing, trial.State.Skills);
    }

    /// <summary>Puts things of the catalog on the ship tried out, as <see cref="PutOn"/> does on the real one.</summary>
    public string TryOn(IReadOnlyCollection<int> keys, int place = LoadoutRules.Anywhere) =>
        Change(trial => trial.PutOn(keys, place == LoadoutRules.Anywhere && Aim is { } aim ? aim() : place));

    /// <summary>The things of these there is room for on the ship, first at <paramref name="place"/>.</summary>
    public List<int> Fits(IEnumerable<int> keys, int place = LoadoutRules.Anywhere) =>
        State is { } state ? LoadoutRules.Plan(state, keys, place, Ship(state)).Select(step => step.Key).ToList() : [];

    /// <summary>Puts the things on the ship; returns why nothing went, or an empty text.</summary>
    public string PutOn(IReadOnlyCollection<int> keys, int place = LoadoutRules.Anywhere)
    {
        if (State is not { } state || keys.Count == 0) return "";
        if (Trial is not null) return "Deneme modundasın; gerçek eşyayı takmak için denemeyi bitir.";
        if (!Docked) return NotDocked;
        var ship = Ship(state);
        if (place == LoadoutRules.Anywhere && Aim is { } aim) place = aim();
        var fits = Fits(keys, place);
        if (fits.Count == 0)
        {
            var why = LoadoutRules.WhyNot(state, keys.First(), ship);
            return why.Error is HangarError.None or HangarError.AlreadyEquipped ? "" : HangarRules.Message(why.Error, why.Missing, state.Skills);
        }
        Hangar.SendBulk(HangarActionType.PutOn, fits, place, ship);
        return "";
    }

    /// <summary>Takes the things off the ship, back to the inventory.</summary>
    public string TakeOff(IReadOnlyCollection<int> keys)
    {
        if (State is not { } state || keys.Count == 0) return "";
        if (!Docked) return NotDocked;
        Hangar.SendBulk(HangarActionType.TakeOff, LoadoutRules.OnShip(state, keys, Ship(state)), 0, Ship(state));
        return "";
    }

    /// <summary>
    /// Carries things (cells' keys) from one place to another, as far as there is room; returns why nothing can go, or an
    /// empty text. <paramref name="count"/> limits the units of a stack (0: all).
    /// </summary>
    public string Carry(IReadOnlyCollection<int> keys, Place from, Place to, int count = 0)
    {
        if (State is not { } state || keys.Count == 0) return "";
        if (WhyNotCarry(state, keys, from, to) is { } why) return HangarRules.Message(why);
        Hangar.Move(from, to, Things(keys), GoodsOf(keys, count));
        return "";
    }

    /// <summary>Whether a drag of these may end at a place.</summary>
    public bool CanCarry(IReadOnlyCollection<int> keys, Place from, Place to) =>
        State is { } state && from != to && WhyNotCarry(state, keys, from, to) is null;

    private HangarError? WhyNotCarry(HangarState state, IReadOnlyCollection<int> keys, Place from, Place to)
    {
        if (!state.IsHere(to)) return HangarError.NotHere;
        if ((IsActivePet(from) || IsActivePet(to)) && !_isPetNear()) return HangarError.PetTooFar;
        if (!Docked && Things(keys).Any(id => StorageRules.IsOnShip(state, id))) return HangarError.NotDocked;
        if (state.RoomAt(to) <= 0) return HangarError.HoldFull;
        if (StorageRules.CanMove(state, Things(keys), GoodsOf(keys), from, to)) return null;
        return to.Kind == PlaceKind.Pet ? HangarError.OnlyMaterials : HangarError.NotHere;

        bool IsActivePet(Place place) => place.Kind == PlaceKind.Pet && place.Id == state.ActivePet?.Id;
    }

    private static List<int> Things(IEnumerable<int> keys) => keys.Where(key => key > 0).ToList();

    /// <summary>The goods (modules, materials, ammunition, parts) among cells' keys; <paramref name="count"/> units of each (0: all).</summary>
    private static List<Goods> GoodsOf(IEnumerable<int> keys, int count = 0) => keys.Where(key => key < 0)
        .Select(key => ItemCell.MaterialOf(key) is { } material ? Goods.Of(material, count)
            : ItemCell.AmmoOf(key) is { } ammo ? Goods.Of(ammo, count)
            : ItemCell.PartOf(key) is { } part ? Goods.Of(part, count) : Goods.Of(LoadoutRules.ModuleOf(key), count)).ToList();

    /// <summary>Which of these materials this station takes (none in space).</summary>
    public List<MaterialType> SellableMaterials(IEnumerable<int> keys) => State is not { Station: not 0 } ? []
        : keys.Select(ItemCell.MaterialOf).OfType<MaterialType>().Where(type => HangarRules.SellsHere(type, _isAtOutpost())).ToList();

    /// <summary>Sells materials out of a place (<paramref name="count"/> units of each, 0: all).</summary>
    public void SellMaterials(IEnumerable<MaterialType> types, Place from, int count = 0) =>
        Hangar.Sell(from, types.Select(type => Goods.Of(type, count)).ToList());

    /// <summary>A command about the edited ship as a whole.</summary>
    public void Send(HangarActionType action, int arg = 0, int count = 0)
    {
        if (State is { } state) Hangar.Send(action, arg, count, 0, Ship(state));
    }
}
