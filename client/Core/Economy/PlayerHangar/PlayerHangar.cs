using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.Economy;

/// <summary>
/// The player's hangar as the server last described it: credits, Eter, ships, items, ammunition, materials. Hangar
/// commands go to the server from here; the server answers with the whole hangar (and an error if it refused).
/// Choosing ammunition is shown at once, before the answer. Selling is locked until the password was given once
/// this session (<see cref="UnlockSelling"/>).
/// </summary>
[GlobalClass]
public partial class PlayerHangar : Node
{
    /// <summary>Null until the server sent it (after joining).</summary>
    public HangarState? State { get; private set; }

    public long Credits => State?.Credits ?? 0;

    /// <summary>Selling items and drones is unlocked for this session.</summary>
    public bool SellUnlocked { get; private set; }

    /// <summary>When the boost times in <see cref="State"/> were last told by the server (local clock).</summary>
    private double _boostsAtMs;

    /// <summary>Materials gained from a loot box just collected (for a short note on screen).</summary>
    public event Action<MaterialType, int>? MaterialsGained;

    /// <summary>An ore crystal just picked up (for a short note on screen).</summary>
    public event Action<OreType, int>? OreGained;

    /// <summary>Energy just paid for ore at the outpost.</summary>
    public event Action<long>? EnergyGained;

    /// <summary>The hangar changed (any field).</summary>
    public event Action? Changed;

    /// <summary>The server refused a command; carries the text to show.</summary>
    public event Action<string>? Refused;

    /// <summary>The selected laser ammunition ran out: firing took another in stock (or stopped, null).</summary>
    public event Action<AmmoType, AmmoType?>? AmmoRanOut;

    public override void _Ready()
    {
        var net = NetworkClient.Instance;
        net.HangarReceived += OnHangar;
        net.AmmoChanged += OnAmmo;
        net.Rewarded += OnRewarded;
        net.ConnectionLost += OnConnectionLost;
        net.MaterialsChanged += OnMaterials;
        net.SellLockChanged += OnSellLock;
    }

    public override void _ExitTree()
    {
        var net = NetworkClient.Instance;
        net.HangarReceived -= OnHangar;
        net.AmmoChanged -= OnAmmo;
        net.Rewarded -= OnRewarded;
        net.ConnectionLost -= OnConnectionLost;
        net.MaterialsChanged -= OnMaterials;
        net.SellLockChanged -= OnSellLock;
    }

    public void Send(HangarActionType action, int arg, int count = 0, int target = 0) =>
        NetworkClient.Instance.Send(new HangarActionPacket(action, arg, count, target));

    /// <summary>One action on several items at once (fitting, taking off or selling them).</summary>
    public void SendBulk(HangarActionType action, IReadOnlyList<int> itemIds, int config = 0, int target = 0)
    {
        if (itemIds.Count == 1 && action != HangarActionType.EquipDrone)
            Send(action, itemIds[0], config);
        else if (itemIds.Count > 0)
            NetworkClient.Instance.Send(new HangarBulkPacket(action, config, target, itemIds));
    }

    /// <summary>
    /// Unlocks selling for the session: the account API checks the password and gives a token for the zone server.
    /// Returns the error to show, or null once the token is on its way.
    /// </summary>
    public async Task<string?> UnlockSelling(string password)
    {
        var result = await AccountClient.Instance.SellUnlock(password);
        if (!result.Ok) return result.Error?.Message ?? "Şifre doğrulanamadı.";
        NetworkClient.Instance.Send(new UnlockSellingPacket(result.Value!.Token));
        return null;
    }

    /// <summary>How long a generator boost has left now: the server's last word counted down since.</summary>
    public int BoostLeftMs(MaterialType type)
    {
        if (State is null) return 0;
        var left = State.BoostLeftMs.GetValueOrDefault(type) - (NetworkClient.LocalNowMs - _boostsAtMs);
        return left > 0 ? (int)left : 0;
    }

    /// <summary>Puts <paramref name="count"/> units of a material into what it strengthens (the server answers with the hangar).</summary>
    public void UseMaterial(MaterialType type, int count)
    {
        if (State is null || count <= 0) return;
        Send(HangarActionType.UseMaterial, (int)type, count);
    }

    /// <summary>
    /// Chooses the laser ammunition, the rockets the rocket launcher fires or those the multi rocket launcher loads
    /// (mines are not chosen: each is laid by its own slot).
    /// </summary>
    public void SelectAmmo(AmmoType type)
    {
        if (State is null) return;
        switch (AmmoCatalog.KindOf(type))
        {
            case AmmoKind.Laser when State.SelectedAmmo != type:
                State.SelectedAmmo = type;
                break;
            case AmmoKind.Rocket when State.SelectedRocket != type:
                State.SelectedRocket = type;
                break;
            case AmmoKind.Salvo when State.SelectedSalvo != type:
                State.SelectedSalvo = type;
                break;
            default:
                return;
        }
        Send(HangarActionType.SelectAmmo, (int)type);
        Changed?.Invoke();
    }

    /// <summary>Flies the drones in <paramref name="type"/> (bought, or the default); shown at once.</summary>
    public void SelectFormation(FormationType type)
    {
        if (State is null || State.ActiveFormation == type || !State.OwnsFormation(type)) return;
        State.ActiveFormation = type;
        Send(HangarActionType.SelectFormation, (int)type);
        Changed?.Invoke();
    }

    /// <summary>Turns a launcher's firing on its own on or off (1 the rocket launcher, 2 the multi rocket launcher).</summary>
    public void SetAutomation(int launcher, bool on)
    {
        if (State is null) return;
        if (launcher == 1) State.AutoRockets = on;
        else State.AutoSalvo = on;
        Send(HangarActionType.SetAutomation, launcher, on ? 1 : 0);
        Changed?.Invoke();
    }

    /// <summary>Tells the windows the hangar changed (after a change shown before the server answers).</summary>
    public void NotifyChanged() => Changed?.Invoke();

    /// <summary>Asks the server to use the other configuration (anywhere; the server limits how often).</summary>
    public void ToggleConfig()
    {
        if (State is null) return;
        Send(HangarActionType.SwitchConfig, State.ActiveConfig == 1 ? 2 : 1);
    }

    private void OnHangar(HangarPacket packet)
    {
        var energy = State is { } before ? packet.State.Energy - before.Energy : 0;
        State = packet.State;
        if (energy > 0) EnergyGained?.Invoke(energy);
        _boostsAtMs = NetworkClient.LocalNowMs;
        if (packet.Error != HangarError.None) Refused?.Invoke(HangarRules.Message(packet.Error));
        Changed?.Invoke();
    }

    private void OnAmmo(AmmoPacket ammo)
    {
        if (State is null) return;
        var previous = State.SelectedAmmo;
        var switched = previous != ammo.Selected && ammo.Type == previous;
        State.SelectedAmmo = ammo.Selected;
        if (AmmoCatalog.IsRocket(ammo.SelectedRocket)) State.SelectedRocket = ammo.SelectedRocket;
        if (AmmoCatalog.IsSalvo(ammo.SelectedSalvo)) State.SelectedSalvo = ammo.SelectedSalvo;
        if (ammo.Count > 0) State.Ammo[ammo.Type] = ammo.Count;
        else State.Ammo.Remove(ammo.Type);
        if (switched) AmmoRanOut?.Invoke(previous, ammo.Selected);
        else if (ammo.Count == 0 && ammo.Type == ammo.Selected && AmmoCatalog.IsLaser(ammo.Type))
            AmmoRanOut?.Invoke(ammo.Type, null); // the last laser rounds: firing stops
        Changed?.Invoke();
    }

    private void OnRewarded(RewardPacket reward)
    {
        if (State is null) return;
        State.Credits = reward.TotalCredits;
        State.Eter = reward.TotalEter;
        Changed?.Invoke();
    }

    private void OnMaterials(MaterialsPacket packet)
    {
        if (State is null) return;
        var gained = MaterialCatalog.All
            .Select(type => (type, count: packet.State.MaterialCount(type) - State.MaterialCount(type)))
            .Where(change => change.count > 0)
            .ToList();
        var ore = OreCatalog.All
            .Select(type => (type, count: packet.State.OreCount(type) - State.OreCount(type)))
            .Where(change => change.count > 0)
            .ToList();
        State.Materials = packet.State.Materials;
        State.Ores = packet.State.Ores;
        State.BoostLeftMs = packet.State.BoostLeftMs;
        _boostsAtMs = NetworkClient.LocalNowMs;
        State.LaserBoostRounds = packet.State.LaserBoostRounds;
        State.RocketBoostRounds = packet.State.RocketBoostRounds;
        foreach (var (type, count) in gained) MaterialsGained?.Invoke(type, count); // only a collected box adds any
        foreach (var (type, count) in ore) OreGained?.Invoke(type, count);
        Changed?.Invoke();
    }

    private void OnSellLock(SellLockPacket packet)
    {
        SellUnlocked = packet.Unlocked;
        Changed?.Invoke();
    }

    private void OnConnectionLost()
    {
        State = null;
        SellUnlocked = false;
        Changed?.Invoke();
    }
}
