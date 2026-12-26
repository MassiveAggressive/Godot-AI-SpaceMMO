using System.Linq;
using Godot;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Client.UI;

/// <summary>What a ship is like as it is fitted now, in names and values: beside the ships in the hangar and beside the slots in the equipment window.</summary>
public static class ShipValues
{
    /// <summary>Writes the values of <paramref name="ship"/> into an emptied <see cref="UiKit.StatGrid"/>.</summary>
    public static void Fill(GridContainer grid, HangarState state, ShipId ship)
    {
        UiKit.Clear(grid);
        var model = ShipCatalog.Get(state.TypeOf(ship));
        // Each ship has its own layout, drones and pet: the values are those it would fly with.
        var equipped = state.ItemsOn(ship).ToList();
        var stats = LoadoutMath.Compute(state, ship);
        var fitting = Fitting.Of(state, ship);
        void Stat(string name, string value) => UiKit.AddStat(grid, name, value);
        Stat("Gövde", stats.MaxHull.ToString("N0"));
        Stat("Kalkan", stats.MaxShield.ToString("N0"));
        Stat("Hız", $"{stats.Speed:F1} m/s");
        Stat("Lazer hasarı", $"{stats.LaserDamageMin}-{stats.LaserDamageMax}");
        Stat("Menzil", $"{stats.LaserRange:F0} m");
        Stat("Silahlar", $"{equipped.Count} / {model.WeaponSlots}");
        Stat("Güç", $"{fitting.PowerUsed:N0} / {fitting.Power:N0}");
        Stat("CPU", $"{fitting.CpuUsed:N0} / {fitting.Cpu:N0}");
        if (equipped.Count(item => state.CanUse(item.Type) && !fitting.IsOnline(item)) is > 0 and var offline)
            Stat("Kapalı silah", $"{offline}");
        var hold = Place.InShip(ship);
        Stat("Depo", $"{state.UsedAt(hold):N0} / {state.CapacityOf(hold):N0}");
        Stat("Dronlar", model.DroneBays == 0 ? "taşımaz"
            : $"{state.DronesOf(ship).Count()} / {model.DroneBays}, {state.FlyingDronesOf(ship).Count()} uçuyor");
        Stat("Pet", !model.PetBay ? "taşımaz" : state.PetOf(ship) is not null ? "var" : "yok");
        var value = Insurance.ValueOf(HangarRules.PaidLossOf(state, ship));
        Stat("Kaybedilirse", UiKit.Money(value));
        Stat("Sigorta öder", UiKit.Money(Insurance.For(value)));
    }
}
