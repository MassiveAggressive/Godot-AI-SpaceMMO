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
/// things on that ship and take them off, and which of the windows spoke to the server last (it shows the refusals).
/// </summary>
public sealed class HangarDesk
{
    public const string NotDocked = "Donanım yalnızca üs istasyonunda değiştirilir.";

    public PlayerHangar Hangar { get; }
    private readonly Func<bool> _isDocked;
    private ShipId? _edited;

    /// <summary>Another ship is edited now.</summary>
    public event Action? ShipChanged;

    /// <summary>The window that sent the last command, if it is one of these.</summary>
    public HudWindow? Speaker { get; set; }

    /// <summary>Asks before selling (set by the HUD).</summary>
    public SellPrompt Selling { get; set; } = null!;

    /// <summary>Where things put on the ship without a place named go first: what the equipment window shows (set by it).</summary>
    public Func<int>? Aim { get; set; }

    public HangarDesk(PlayerHangar hangar, Func<bool> isDocked)
    {
        Hangar = hangar;
        _isDocked = isDocked;
    }

    public HangarState? State => Hangar.State;

    public bool Docked => _isDocked();

    /// <summary>The ship edited: the one chosen while it is owned, else the one flown.</summary>
    public ShipId Ship(HangarState state) => _edited is { } ship && state.Owns(ship) ? ship : state.ActiveShip;

    /// <summary>Edits <paramref name="ship"/> from now on (null: whichever is flown).</summary>
    public void Edit(ShipId? ship)
    {
        if (_edited == ship) return;
        _edited = ship;
        ShipChanged?.Invoke();
    }

    /// <summary>The things of these there is room for on the ship, first at <paramref name="place"/>.</summary>
    public List<int> Fits(IEnumerable<int> keys, int place = LoadoutRules.Anywhere) =>
        State is { } state ? LoadoutRules.Plan(state, keys, place, Ship(state)).Select(step => step.Key).ToList() : [];

    /// <summary>Puts the things on the ship; returns why nothing went, or an empty text.</summary>
    public string PutOn(IReadOnlyCollection<int> keys, int place = LoadoutRules.Anywhere)
    {
        if (State is not { } state || keys.Count == 0) return "";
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

    /// <summary>A command about the edited ship as a whole.</summary>
    public void Send(HangarActionType action, int arg = 0, int count = 0)
    {
        if (State is { } state) Hangar.Send(action, arg, count, 0, Ship(state));
    }
}
