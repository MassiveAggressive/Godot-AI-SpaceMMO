using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The named fittings (<see cref="HangarState.Fittings"/>), a tab beside the inventory in the equipment window: at the top what the
/// window shows now (the ship, or what is tried out) is kept under a name; below the list, those for the shown ship's model first; at the
/// bottom the chosen one: what is in it and what is missing here, putting it on, trying it out, buying what is missing, renaming, keeping it
/// anew and deleting (a second press). Everything but putting it on and buying works anywhere.
/// </summary>
[GlobalClass]
public partial class FittingsPanel : VBoxContainer
{
    private HangarDesk _desk = null!;
    private LineEdit _name = null!;
    private Button _keep = null!;
    private VBoxContainer _list = null!;
    private Control _detail = null!;
    private LineEdit _rename = null!;
    private RichTextLabel _parts = null!;
    private Button _apply = null!;
    private Button _try = null!;
    private Button _buy = null!;
    private Button _renew = null!;
    private Button _delete = null!;
    private Label _message = null!;
    private int _selected;
    private bool _askedDelete;
    /// <summary>The fittings there were before one was kept: the new one is chosen when it comes.</summary>
    private HashSet<int>? _before;
    private int _shownVersion = -1;
    private bool _shownDocked;

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 8);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        var top = UiKit.Row(6);
        _name = new LineEdit { PlaceholderText = "Yeni dizilimin adı", MaxLength = SavedFittingRules.MaxNameLength, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _name.AddThemeFontSizeOverride("font_size", 13);
        _name.TextSubmitted += _ => OnKeepPressed();
        top.AddChild(_name);
        _keep = Small("Kaydet", OnKeepPressed);
        top.AddChild(_keep);
        AddChild(top);

        _list = UiKit.Column(2);
        AddChild(UiKit.Scroll(_list));

        var detail = UiKit.Column(6);
        _rename = new LineEdit { MaxLength = SavedFittingRules.MaxNameLength, TooltipText = "Adını değiştirmek için yazıp Enter'a bas." };
        _rename.AddThemeFontSizeOverride("font_size", 13);
        _rename.TextSubmitted += OnRenamed;
        detail.AddChild(_rename);
        _parts = new RichTextLabel { BbcodeEnabled = true, FitContent = false, CustomMinimumSize = new Vector2(0, 118), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _parts.AddThemeFontSizeOverride("normal_font_size", 12);
        detail.AddChild(_parts);
        var use = UiKit.Row(6);
        _apply = Small("Tak", () => Use(HangarActionType.ApplyFitting));
        _try = Small("Dene", OnTryPressed);
        _try.TooltipText = "Almadan dener ve değerlerini gösterir. Her yerde çalışır.";
        use.AddChild(_apply);
        use.AddChild(_try);
        detail.AddChild(use);
        _buy = Small("", () => Use(HangarActionType.BuyMissing));
        _buy.ClipText = true;
        detail.AddChild(_buy);
        var change = UiKit.Row(6);
        _renew = Small("Üstüne Yaz", OnRenewPressed);
        _delete = Small("Sil", OnDeletePressed);
        change.AddChild(_renew);
        change.AddChild(_delete);
        detail.AddChild(change);
        foreach (var button in new[] { _apply, _try, _renew, _delete }) button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _detail = UiKit.Inset(detail, 6);
        AddChild(_detail);
        _message = UiKit.Label("", 12, UiStyle.Bad, wrap: true);
        _message.CustomMinimumSize = new Vector2(220, 0); // without a width it is laid out a word a line first and the window keeps that height
        AddChild(_message);
        VisibilityChanged += Opened;
    }

    private static Button Small(string text, System.Action pressed)
    {
        var button = UiKit.Button(text, pressed, 24);
        button.AddThemeFontSizeOverride("font_size", 12);
        return button;
    }

    public void Setup(HangarDesk desk)
    {
        _desk = desk;
        _desk.Hangar.Changed += OnHangarChanged;
        _desk.Hangar.Refused += OnRefused;
        _desk.ShipChanged += Refresh;
        _desk.TrialChanged += Refresh;
    }

    public override void _ExitTree()
    {
        if (_desk is null) return;
        _desk.Hangar.Changed -= OnHangarChanged;
        _desk.Hangar.Refused -= OnRefused;
        _desk.ShipChanged -= Refresh;
        _desk.TrialChanged -= Refresh;
    }

    public override void _Process(double delta)
    {
        if (_desk is not null && IsVisibleInTree() && _desk.Docked != _shownDocked) Refresh();
    }

    private void Opened()
    {
        if (!IsVisibleInTree()) return;
        _message.Text = "";
        Refresh();
    }

    private void OnHangarChanged()
    {
        if (_desk.State is not { } state || state.Fittings.Count == 0 && _shownVersion == _desk.Hangar.Version) return;
        if (_before is { } before && state.Fittings.Find(fitting => !before.Contains(fitting.Id)) is { } added)
        {
            _before = null;
            Choose(added.Id);
        }
        else if (_shownVersion != _desk.Hangar.Version) Refresh();
        else if (Chosen(state) is { } fitting) ShowPrice(state, fitting); // only the money moved
    }

    private void OnRefused(string message)
    {
        if (IsVisibleInTree() && _desk.Speaker == this) _message.Text = message;
    }

    // ---- What is shown ----

    private SavedFitting? Chosen(HangarState state) => state.Fittings.Find(fitting => fitting.Id == _selected);

    /// <summary>What the window shows now: the ship as it is, or what is tried out.</summary>
    private SavedFitting Current(HangarState state) => _desk.Trial?.ToFitting() ?? SavedFittingRules.Of(state, _desk.Ship(state));

    /// <summary>The ship a fitting would go on: the one shown if it is of its model, else one here (null: none).</summary>
    private ShipId? ShipFor(HangarState state, SavedFitting fitting)
    {
        var shown = _desk.Ship(state);
        if (state.TypeOf(shown) == fitting.Ship) return shown;
        return state.Ships.Where(ship => ship.Type == fitting.Ship && state.ShipHere(ship.Id)).OrderBy(ship => ship.Id != state.ActiveShip).FirstOrDefault()?.Id;
    }

    private void Choose(int id)
    {
        (_selected, _askedDelete) = (id, false);
        _message.Text = "";
        Refresh();
    }

    private void Refresh()
    {
        if (!IsVisibleInTree() || _desk?.State is not { } state) return;
        _shownVersion = _desk.Hangar.Version;
        _shownDocked = _desk.Docked;
        var model = _desk.Trial?.Model ?? state.TypeOf(_desk.Ship(state));
        _keep.TooltipText = _desk.Trial is null ? "Bu geminin şimdiki dizilimini (dronları ve petiyle) bu adla kaydeder." : "Denediğin dizilimi bu adla kaydeder.";
        if (_selected == 0 || Chosen(state) is null) _selected = state.Fittings.Find(fitting => fitting.Ship == model)?.Id ?? 0;

        UiKit.Clear(_list);
        if (state.Fittings.Count == 0)
            _list.AddChild(UiKit.Label("Henüz kayıtlı dizilimin yok. Yukarıya bir ad yazıp şimdikini kaydet; aynı modeldeki her gemine takılır.", 12, UiStyle.TextDim, wrap: true));
        foreach (var kind in state.Fittings.GroupBy(fitting => fitting.Ship).OrderBy(kind => kind.Key != model).ThenBy(kind => ShipCatalog.PlayerShips.ToList().IndexOf(kind.Key)))
        {
            _list.AddChild(UiKit.Label(ShipCatalog.Get(kind.Key).Name, 13, UiStyle.Heading));
            foreach (var fitting in kind.OrderBy(fitting => fitting.Name))
            {
                var id = fitting.Id;
                var row = UiKit.Button(fitting.Name, () => Choose(id), 26);
                row.ThemeTypeVariation = UiStyle.RowButton;
                row.ToggleMode = true;
                row.Alignment = HorizontalAlignment.Left;
                row.ClipText = true;
                row.AddThemeFontSizeOverride("font_size", 13);
                row.SetPressedNoSignal(id == _selected);
                _list.AddChild(row);
            }
        }

        var chosen = Chosen(state);
        _detail.Visible = chosen is not null;
        if (chosen is not null) ShowDetail(state, chosen);
    }

    private void ShowDetail(HangarState state, SavedFitting fitting)
    {
        if (!_rename.HasFocus()) _rename.Text = fitting.Name;
        var ship = ShipFor(state, fitting);
        var missing = SavedFittingRules.Missing(state, fitting, ship ?? default);
        var lines = new List<string>();
        var parts = SavedFittingRules.PartsOf(fitting);
        foreach (var part in parts)
        {
            var lacks = missing.Find(other => other.Product == part.Product && other.Module == part.Module).Count;
            lines.Add(lacks == 0 ? $"{part.Count} × {part.Name}" : $"{part.Count} × {part.Name}  [color=#{UiStyle.Bad.ToHtml(false)}]{lacks} eksik[/color]");
        }
        _parts.Text = parts.Count == 0 ? "Boş dizilim" : string.Join("\n", lines);

        var name = ShipCatalog.Get(fitting.Ship).Name;
        _apply.Disabled = !_shownDocked || ship is null;
        _apply.TooltipText = !_shownDocked ? "Yalnızca üs istasyonunda."
            : ship is not { } to ? $"Bu istasyonda {name} gemin yok."
            : $"{state.ShipName(to)} gemisine takar. Eksikler boş kalır, dizilimde olmayanlar istasyonun envanterine iner.";
        _renew.Disabled = Current(state).Ship != fitting.Ship;
        _renew.TooltipText = _renew.Disabled ? $"Gösterilen gemi {name} değil." : "Bu kaydı, şu anda gösterilen dizilimle değiştirir.";
        _delete.Text = _askedDelete ? "Emin misin?" : "Sil";
        ShowPrice(state, fitting);
    }

    private void ShowPrice(HangarState state, SavedFitting fitting)
    {
        var ship = ShipFor(state, fitting);
        var missing = SavedFittingRules.Missing(state, fitting, ship ?? default);
        _buy.Visible = missing.Count > 0;
        if (missing.Count == 0) return;
        var price = Worth.Sum(missing.Select(part => part.Price));
        var locked = UiKit.LockText(state.Skills, missing.SelectMany(SavedFittingRules.NeedsOf).ToList());
        _buy.Text = $"Eksikleri al ve tak ({UiKit.Money(price)})";
        _buy.Disabled = !_shownDocked || ship is null || locked is not null || state.Credits < price.Credits || state.Eter < price.Eter;
        _buy.TooltipText = !_shownDocked ? "Yalnızca üs istasyonunda."
            : ship is null ? $"Bu istasyonda {ShipCatalog.Get(fitting.Ship).Name} gemin yok."
            : locked ?? (state.Credits < price.Credits || state.Eter < price.Eter ? $"Paran yetmiyor: {UiKit.Money(price)}"
            : $"Mağazadan alınır: {string.Join(", ", missing.Select(part => $"{part.Count} × {part.Name}"))}");
    }

    // ---- Commands ----

    private void OnKeepPressed()
    {
        if (_desk.State is not { } state) return;
        var name = SavedFittingRules.CleanName(_name.Text);
        if (name.Length == 0)
        {
            _message.Text = "Önce bir ad yaz.";
            return;
        }
        var fitting = Current(state);
        fitting.Name = name;
        _before = state.Fittings.Select(other => other.Id).ToHashSet();
        Send(fitting);
        _name.Clear();
        _name.ReleaseFocus();
    }

    private void OnRenamed(string text)
    {
        _rename.ReleaseFocus();
        if (_desk.State is not { } state || Chosen(state) is not { } fitting) return;
        var name = SavedFittingRules.CleanName(text);
        if (name.Length == 0 || name == fitting.Name)
        {
            _rename.Text = fitting.Name;
            return;
        }
        Send(new SavedFitting
        {
            Id = fitting.Id, Name = name, Ship = fitting.Ship, Weapons = fitting.Weapons, Drones = fitting.Drones, Pet = fitting.Pet,
            PetLasers = fitting.PetLasers, Modules = fitting.Modules,
        });
    }

    private void OnRenewPressed()
    {
        if (_desk.State is not { } state || Chosen(state) is not { } fitting) return;
        var current = Current(state);
        (current.Id, current.Name) = (fitting.Id, fitting.Name);
        Send(current);
    }

    private void Send(SavedFitting fitting)
    {
        _desk.Speaker = this;
        _message.Text = "";
        _desk.Hangar.SaveFitting(fitting);
    }

    private void OnTryPressed()
    {
        if (_desk.State is { } state && Chosen(state) is { } fitting) _desk.Try(new FittingTrial(state.Skills, fitting, fitting));
    }

    private void OnDeletePressed()
    {
        if (!_askedDelete)
        {
            _askedDelete = true;
            _delete.Text = "Emin misin?";
            return;
        }
        _askedDelete = false;
        _desk.Speaker = this;
        _desk.Hangar.Send(HangarActionType.DeleteFitting, _selected);
    }

    /// <summary>Puts the chosen fitting on its ship (which the window then shows), buying what is missing first or not.</summary>
    private void Use(HangarActionType action)
    {
        if (_desk.State is not { } state || Chosen(state) is not { } fitting || ShipFor(state, fitting) is not { } ship) return;
        _message.Text = "";
        _desk.EndTrial();
        if (_desk.Ship(state) != ship) _desk.Edit(ship);
        _desk.Speaker = this;
        _desk.Hangar.Send(action, fitting.Id, 0, 0, ship);
    }
}
