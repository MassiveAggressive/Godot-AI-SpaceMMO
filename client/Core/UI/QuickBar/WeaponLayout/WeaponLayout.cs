using System;
using System.Collections.Generic;
using System.Linq;
using SpaceMMO.Client.Settings;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// Which weapons of one ship are in which slots of the <see cref="QuickBar"/>. Every weapon fitted gets a slot of its own
/// by itself (<see cref="Arrange"/>); dropped onto another one it joins it, and from then on that slot fires them all: a
/// group. A weapon (<see cref="ShipWeapons"/> key) is in at most one slot. Those the player took off the bar stay off until
/// put back. Slots of weapons that are not fitted now are kept until another one takes them (a group only when nothing
/// else is free). Saved for each pilot and ship on this computer (<see cref="ClientSettings.WeaponSlots"/>).
/// </summary>
public sealed class WeaponLayout
{
    private readonly string _pilot;
    private readonly List<string>[] _slots = new List<string>[QuickBar.SlotCount * QuickBar.BarCount];
    /// <summary>Taken off the bar by the player.</summary>
    private readonly List<string> _off = new();

    public ShipId Ship { get; }

    private WeaponLayout(string pilot, ShipId ship)
    {
        _pilot = pilot;
        Ship = ship;
        for (var i = 0; i < _slots.Length; i++) _slots[i] = [];
    }

    public static WeaponLayout Load(string pilot, ShipId ship)
    {
        var layout = new WeaponLayout(pilot, ship);
        var saved = ClientSettings.WeaponSlots(pilot, ship.Value);
        var seen = new HashSet<string>();
        for (var i = 0; i < saved.Length && i <= layout._slots.Length; i++)
            (i < layout._slots.Length ? layout._slots[i] : layout._off).AddRange(saved[i].Split(',').Where(key => key.Length > 0 && seen.Add(key)));
        return layout;
    }

    public void Save() =>
        ClientSettings.SetWeaponSlots(_pilot, Ship.Value, _slots.Append(_off).Select(keys => string.Join(',', keys)).ToArray());

    /// <summary>The weapons in a slot; more than one is a group.</summary>
    public IReadOnlyList<string> At(int slot) => _slots[slot];

    /// <summary>
    /// Gives every fitted weapon that has no slot (and was not taken off the bar) a free one: the second bar's first, then
    /// the first bar's. Slots with something else in them (<paramref name="taken"/>) are left alone; weapons that were there
    /// look for another. Returns whether anything moved.
    /// </summary>
    public bool Arrange(ShipWeapons weapons, Func<int, bool> taken)
    {
        var changed = false;
        for (var i = 0; i < _slots.Length; i++)
        {
            if (_slots[i].Count == 0 || !taken(i)) continue;
            _slots[i].Clear();
            changed = true;
        }
        var placed = _slots.SelectMany(keys => keys).Concat(_off).ToHashSet();
        foreach (var weapon in weapons.All)
        {
            if (placed.Contains(weapon.Key)) continue;
            var free = Enumerable.Range(0, _slots.Length).Select(i => (i + QuickBar.SlotCount) % _slots.Length)
                .Where(i => !taken(i) && !_slots[i].Exists(key => weapons.Find(key) is not null))
                .OrderBy(i => _slots[i].Count > 1).Select(i => (int?)i).FirstOrDefault();
            if (free is not { } slot) break;
            _slots[slot].Clear();
            _slots[slot].Add(weapon.Key);
            changed = true;
        }
        return changed;
    }

    /// <summary>Puts the weapons alone into the slot, from wherever they were.</summary>
    public void Put(int slot, IReadOnlyList<string> keys)
    {
        Take(keys);
        _slots[slot].Clear();
        _slots[slot].AddRange(keys);
    }

    /// <summary>Adds the weapons to those in the slot: they are one group now.</summary>
    public void Join(int slot, IReadOnlyList<string> keys)
    {
        var more = keys.Where(key => !_slots[slot].Contains(key)).ToList();
        Take(more);
        _slots[slot].AddRange(more);
    }

    /// <summary>What is in one slot goes to the other, and back.</summary>
    public void Swap(int slot, int other) => (_slots[slot], _slots[other]) = (_slots[other], _slots[slot]);

    /// <summary>Breaks the group in the slot up: only <paramref name="stays"/> stays, <see cref="Arrange"/> finds slots for the others.</summary>
    public void BreakUp(int slot, string stays) => _slots[slot].RemoveAll(key => key != stays);

    /// <summary>Empties the slot; its weapons look for another one, or, <paramref name="off"/> the bar, stay out of it.</summary>
    public void Empty(int slot, bool off)
    {
        if (off) _off.AddRange(_slots[slot]);
        _slots[slot].Clear();
    }

    private void Take(IReadOnlyList<string> keys)
    {
        foreach (var held in _slots) held.RemoveAll(keys.Contains);
        _off.RemoveAll(keys.Contains);
    }
}
