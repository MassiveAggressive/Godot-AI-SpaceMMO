using System;
using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.Economy;

/// <summary>
/// The player's hangar as the server last described it: credits, ships, items, ammunition. Hangar commands go to
/// the server from here; the server answers with the whole hangar (and an error if it refused). Choosing
/// ammunition is shown at once, before the answer.
/// </summary>
[GlobalClass]
public partial class PlayerHangar : Node
{
    /// <summary>Null until the server sent it (after joining).</summary>
    public HangarState? State { get; private set; }

    public long Credits => State?.Credits ?? 0;

    /// <summary>The hangar changed (any field).</summary>
    public event Action? Changed;

    /// <summary>The server refused a command; carries the text to show.</summary>
    public event Action<string>? Refused;

    /// <summary>The selected ammunition ran out and firing fell back to standard.</summary>
    public event Action<AmmoType>? AmmoRanOut;

    public override void _Ready()
    {
        var net = NetworkClient.Instance;
        net.HangarReceived += OnHangar;
        net.AmmoChanged += OnAmmo;
        net.Rewarded += OnRewarded;
        net.ConnectionLost += OnConnectionLost;
    }

    public override void _ExitTree()
    {
        var net = NetworkClient.Instance;
        net.HangarReceived -= OnHangar;
        net.AmmoChanged -= OnAmmo;
        net.Rewarded -= OnRewarded;
        net.ConnectionLost -= OnConnectionLost;
    }

    public void Send(HangarActionType action, int arg, int count = 0, int target = 0) =>
        NetworkClient.Instance.Send(new HangarActionPacket(action, arg, count, target));

    /// <summary>Chooses the laser ammunition, or the rockets the launchers fire.</summary>
    public void SelectAmmo(AmmoType type)
    {
        if (State is null) return;
        var rocket = AmmoCatalog.IsRocket(type);
        if ((rocket ? State.SelectedRocket : State.SelectedAmmo) == type) return;
        if (rocket) State.SelectedRocket = type;
        else State.SelectedAmmo = type;
        Send(HangarActionType.SelectAmmo, (int)type);
        Changed?.Invoke();
    }

    /// <summary>Asks the server to use the other configuration (anywhere; the server limits how often).</summary>
    public void ToggleConfig()
    {
        if (State is null) return;
        Send(HangarActionType.SwitchConfig, State.ActiveConfig == 1 ? 2 : 1);
    }

    private void OnHangar(HangarPacket packet)
    {
        State = packet.State;
        if (packet.Error != HangarError.None) Refused?.Invoke(HangarRules.Message(packet.Error));
        Changed?.Invoke();
    }

    private void OnAmmo(AmmoPacket ammo)
    {
        if (State is null) return;
        var ranOut = State.SelectedAmmo != ammo.Selected && ammo.Selected == AmmoType.Standard;
        var previous = State.SelectedAmmo;
        State.SelectedAmmo = ammo.Selected;
        if (AmmoCatalog.IsRocket(ammo.SelectedRocket)) State.SelectedRocket = ammo.SelectedRocket;
        if (!AmmoCatalog.Get(ammo.Type).IsUnlimited)
        {
            if (ammo.Count > 0) State.Ammo[ammo.Type] = ammo.Count;
            else State.Ammo.Remove(ammo.Type);
        }
        if (ranOut)
        {
            State.Ammo.Remove(previous);
            AmmoRanOut?.Invoke(previous);
        }
        Changed?.Invoke();
    }

    private void OnRewarded(RewardPacket reward)
    {
        if (State is null) return;
        State.Credits = reward.TotalCredits;
        Changed?.Invoke();
    }

    private void OnConnectionLost()
    {
        State = null;
        Changed?.Invoke();
    }
}
