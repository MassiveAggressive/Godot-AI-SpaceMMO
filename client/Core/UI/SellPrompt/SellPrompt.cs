using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.UI;

/// <summary>
/// Selling items and drones for half their price (Eter items in Eter): the first time in a session it asks for the
/// password (the account API checks it and the zone server unlocks selling until the player logs out), then always whether
/// the player is sure. Pets, pet modules and the free lasers of a starter ship are not sold.
/// </summary>
[GlobalClass]
public partial class SellPrompt : Control
{
    private PlayerHangar _hangar = null!;
    private ConfirmationDialog? _unlockDialog;
    private LineEdit _password = null!;
    private Action? _afterUnlock;
    private ConfirmationDialog? _confirm;
    private Action? _confirmed;

    /// <summary>The password was refused, in words.</summary>
    public event Action<string>? Refused;

    public void Setup(PlayerHangar hangar)
    {
        _hangar = hangar;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>Which of the things (<see cref="LoadoutRules"/> keys) can be sold.</summary>
    public static List<int> Sellable(HangarState state, IEnumerable<int> keys) =>
        keys.Where(key => state.FindItem(key) is { Free: false } || state.FindDrone(key) is not null).ToList();

    /// <summary>Asks and sells.</summary>
    public void Ask(IEnumerable<int> keys)
    {
        if (_hangar.State is not { } state) return;
        var ids = Sellable(state, keys);
        if (ids.Count == 0) return;
        var items = ids.Select(state.FindItem).OfType<OwnedItem>().ToList();
        var drones = ids.Select(state.FindDrone).OfType<OwnedDrone>().ToList();
        var worth = items.Select(item => (ItemCatalog.Get(item.Type).Currency, Price: HangarRules.SellPrice(item)))
            .Concat(drones.Select(drone => (Currency: Currency.Credits, Price: HangarRules.SellPrice(drone.Type))))
            .GroupBy(sale => sale.Currency).OrderBy(group => group.Key)
            .Select(group => UiKit.Money(group.Sum(sale => sale.Price), group.Key));
        var what = ids.Count > 1 ? $"{ids.Count} eşyayı"
            : items.Count == 1 ? ItemCatalog.Get(items[0].Type).Name
            : $"{DroneCatalog.Get(drones[0].Type).Name} dronunu";
        var note = drones.Count > 0 ? "\nSatılan dron gemisinden kalkar, üstündeki lazerler istasyonda kalır." : "";
        WithSellingUnlocked(() => Confirm(
            $"{what} {string.Join(" + ", worth)} karşılığında satmak istiyor musun?\nSatılan eşya geri alınamaz.{note}",
            () => _hangar.SendBulk(HangarActionType.SellItem, ids)));
    }

    private void WithSellingUnlocked(Action then)
    {
        if (_hangar.SellUnlocked)
        {
            then();
            return;
        }
        if (_unlockDialog is null)
        {
            _unlockDialog = new ConfirmationDialog { Title = "Satış kilidi", OkButtonText = "Kilidi Aç", CancelButtonText = "Vazgeç" };
            var column = UiKit.Column(6);
            column.AddChild(UiKit.Label("Satış için şifreni gir. Oturum boyunca bir kez sorulur."));
            _password = new LineEdit { Secret = true, PlaceholderText = "Şifre", CustomMinimumSize = new Vector2(280, 0) };
            _password.TextSubmitted += OnPasswordSubmitted;
            column.AddChild(_password);
            _unlockDialog.AddChild(column);
            _unlockDialog.Confirmed += SubmitPassword;
            AddChild(_unlockDialog);
        }
        _afterUnlock = then;
        _password.Text = "";
        _unlockDialog.PopupCentered();
        _password.GrabFocus();
    }

    private void OnPasswordSubmitted(string text)
    {
        _unlockDialog?.Hide();
        SubmitPassword();
    }

    private async void SubmitPassword()
    {
        var then = _afterUnlock;
        _afterUnlock = null;
        var password = _password.Text;
        _password.Text = "";
        if (password.Length == 0 || then is null) return;
        var error = await _hangar.UnlockSelling(password);
        if (error is not null) Refused?.Invoke(error);
        else then(); // the unlock reaches the server before the sale: they go in order
    }

    private void Confirm(string text, Action confirmed)
    {
        if (_confirm is null)
        {
            _confirm = new ConfirmationDialog { Title = "Emin misin?", OkButtonText = "Evet", CancelButtonText = "Vazgeç" };
            _confirm.Confirmed += OnConfirmed;
            AddChild(_confirm);
        }
        _confirmed = confirmed;
        _confirm.DialogText = text;
        _confirm.PopupCentered();
    }

    private void OnConfirmed()
    {
        var action = _confirmed;
        _confirmed = null;
        action?.Invoke();
    }
}
