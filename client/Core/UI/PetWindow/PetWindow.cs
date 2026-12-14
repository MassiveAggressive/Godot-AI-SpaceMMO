using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The pet window (L): whether the pet is in the hangar, in space (with its hull and shield) or being repaired; the
/// launch / call back button; the module it uses (its fitted modules, or none: it only follows); what the collecting
/// pet picks up; and, at the station, its lasers and shield generators (active configuration) and its module slots.
/// Upgrades are in the upgrade window. Without a pet it points to the shop.
/// </summary>
[GlobalClass]
public partial class PetWindow : HudWindow
{
    private const double RefreshSeconds = 0.25;

    private PlayerHangar _hangar = null!;
    private PetControl _pet = null!;
    private Func<bool> _isDocked = () => false;
    private double _untilRefresh;
    private string _shownKey = "";

    private VBoxContainer _content = null!;
    private Label _status = null!;
    private Button _launch = null!;
    private ProgressBar _hull = null!;
    private Label _hullText = null!;
    private ProgressBar _shield = null!;
    private Label _shieldText = null!;

    public override void _Ready()
    {
        base._Ready();
        _content = UiKit.Column(8);
        Frame.GetNode<Control>("Body").AddChild(UiKit.Scroll(_content));
    }

    public void Setup(PlayerHangar hangar, PetControl pet, Func<bool> isDocked)
    {
        _hangar = hangar;
        _pet = pet;
        _isDocked = isDocked;
        _hangar.Changed += Rebuild;
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        if (_hangar is not null) _hangar.Changed -= Rebuild;
    }

    protected override void OnOpened() => Rebuild();

    public override void _Process(double delta)
    {
        if (!Visible || _hangar is null) return;
        _untilRefresh -= delta;
        if (_untilRefresh > 0) return;
        _untilRefresh = RefreshSeconds;
        // The station decides which buttons work: rebuild when it changes.
        if (Key() != _shownKey) Rebuild();
        else UpdateStatus();
    }

    private string Key() => $"{_isDocked()}";

    private void Rebuild()
    {
        if (!Visible || _content is null) return;
        _shownKey = Key();
        UiKit.Clear(_content);
        if (_hangar.State is not { } state) return;
        if (state.Pet is not { } pet)
        {
            _content.AddChild(UiKit.Label("Petin yok. Mağazanın Pet bölümünden alabilirsin (B).", 14, UiStyle.TextDim, wrap: true));
            return;
        }

        // Status, bars and the launch button.
        var top = UiKit.Row(10);
        var title = UiKit.Column(2);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.AddChild(UiKit.Label($"{PetCatalog.Name} · Seviye {pet.Level}", 16, UiStyle.Heading));
        _status = UiKit.Label("", 13, UiStyle.TextDim);
        title.AddChild(_status);
        top.AddChild(title);
        _launch = UiKit.Button("", () => _pet.Launch(!pet.Out));
        _launch.CustomMinimumSize = new Vector2(130, 0);
        top.AddChild(_launch);
        _content.AddChild(top);
        (_hull, _hullText) = UiKit.TextBar(new Color(0.35f, 0.85f, 0.45f));
        (_shield, _shieldText) = UiKit.TextBar(new Color(0.35f, 0.6f, 1f));
        _content.AddChild(_hull);
        _content.AddChild(_shield);

        // What it does.
        _content.AddChild(Heading("Modül"));
        var modules = UiKit.Row(4);
        modules.AddChild(ModuleButton(pet, PetModule.None));
        foreach (var module in PetCatalog.Modules) modules.AddChild(ModuleButton(pet, module));
        _content.AddChild(modules);
        _content.AddChild(UiKit.Label(PetCatalog.ModuleText(pet.ActiveModule), 12, UiStyle.TextDim, wrap: true));

        if (pet.Fitted.Contains(PetModule.Collect))
        {
            _content.AddChild(Heading("Toplanacaklar"));
            foreach (var group in PetCatalog.CollectGroups)
            {
                var box = new CheckBox { Text = PetCatalog.GroupName(group), ButtonPressed = (pet.CollectGroups & group) != 0, FocusMode = FocusModeEnum.None };
                box.Toggled += on => _pet.SetCollect(on ? pet.CollectGroups | group : pet.CollectGroups & ~group);
                _content.AddChild(box);
            }
        }

        var docked = _isDocked();
        _content.AddChild(Heading($"Donanım (konfigürasyon {state.ActiveConfig})"));
        if (!docked) _content.AddChild(UiKit.Label("Takıp çıkarmak için üs istasyonunda olmalısın.", 12, UiStyle.TextDim, wrap: true));
        foreach (var category in new[] { ItemCategory.Laser, ItemCategory.Shield })
        {
            var on = state.ItemsOnPet(state.ActiveConfig).Where(item => ItemCatalog.Get(item.Type).Category == category).ToList();
            var slots = PetCatalog.SlotsFor(category, pet.Level);
            _content.AddChild(UiKit.Label($"{HangarWindow.CategoryName(category)}: {on.Count} / {slots}", 13, UiStyle.Text));
            foreach (var item in on) _content.AddChild(ItemRow(item, true, docked));
            if (on.Count >= slots) continue;
            var free = state.Items
                .Where(item => ItemCatalog.Get(item.Type).Category == category && !item.IsOnPet(state.ActiveConfig))
                .OrderByDescending(item => ItemCatalog.Get(item.Type).DamageMax + ItemCatalog.Get(item.Type).Shield)
                .ThenByDescending(item => item.Level)
                .Take(8);
            foreach (var item in free) _content.AddChild(ItemRow(item, false, docked));
        }

        _content.AddChild(Heading($"Modül slotları: {pet.Fitted.Count} / {PetCatalog.ModuleSlots(pet.Level)}"));
        if (pet.Modules.Count == 0)
            _content.AddChild(UiKit.Label("Modülün yok; mağazanın Pet ▾ Modüller bölümünden alabilirsin.", 12, UiStyle.TextDim, wrap: true));
        foreach (var module in pet.Modules)
        {
            var row = UiKit.Row(6);
            var fitted = pet.Fitted.Contains(module);
            var name = UiKit.Label(PetCatalog.ModuleName(module), 13, fitted ? UiStyle.Text : UiStyle.TextDim);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(name);
            var button = UiKit.Button(fitted ? "Çıkar" : "Tak", () => _pet.Fit(module, !fitted), 28);
            button.Disabled = !docked || (!fitted && pet.Fitted.Count >= PetCatalog.ModuleSlots(pet.Level));
            row.AddChild(button);
            _content.AddChild(row);
        }
        UpdateStatus();
    }

    /// <summary>The changing part: where the pet is, its bars and the launch button.</summary>
    private void UpdateStatus()
    {
        if (_hangar.State?.Pet is not { } pet || _status is null || !IsInstanceValid(_status)) return;
        var ship = _pet.Ship;
        var waiting = _pet.ReadyInMs;
        _status.Text = ship is not null ? "Uzayda"
            : waiting > 0 ? $"Onarılıyor: {Math.Ceiling(waiting / 1000):0} sn"
            : pet.Out ? "Çıkıyor..." : "Hangarda";
        _launch.Text = pet.Out ? "Geri Çağır" : "Çıkar";
        _launch.Disabled = !pet.Out && waiting > 0;
        var maxHull = ship?.Stats.MaxHull ?? PetCatalog.MaxHull(pet.Level);
        UiKit.SetBar(_hull, ship?.HullPoints ?? maxHull, maxHull);
        _hullText.Text = $"{ship?.HullPoints ?? maxHull:N0} / {maxHull:N0}";
        var maxShield = ship?.Stats.MaxShield ?? 0;
        UiKit.SetBar(_shield, ship?.ShieldPoints ?? 0, maxShield);
        _shieldText.Text = $"{ship?.ShieldPoints ?? 0:N0} / {maxShield:N0}";
        _shield.Visible = maxShield > 0;
    }

    private Button ModuleButton(OwnedPet pet, PetModule module)
    {
        var usable = module == PetModule.None || pet.Fitted.Contains(module);
        var button = UiKit.Button(module == PetModule.None ? "Yok" : PetCatalog.ModuleName(module).Replace(" modülü", ""),
            () => _pet.SetModule(module), 30);
        button.ToggleMode = true;
        button.SetPressedNoSignal(pet.ActiveModule == module);
        button.Disabled = !usable;
        button.TooltipText = usable ? PetCatalog.ModuleText(module)
            : pet.Modules.Contains(module) ? "Önce modül slotuna tak (istasyonda)." : "Bu modül sende yok (mağaza: Pet ▾ Modüller).";
        button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return button;
    }

    private Control ItemRow(OwnedItem item, bool onPet, bool docked)
    {
        var stats = ItemCatalog.Get(item.Type);
        var row = UiKit.Row(6);
        var name = UiKit.Label($"{stats.Name}{(item.Level > 0 ? $" +{item.Level}" : "")}", 13, onPet ? UiStyle.Text : UiStyle.TextDim);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(name);
        var button = UiKit.Button(onPet ? "Çıkar" : "Tak", () => _pet.Equip(item.Id, !onPet), 28);
        button.Disabled = !docked;
        if (!onPet && item.IsUsedIn(_hangar.State!.ActiveConfig))
            button.TooltipText = "Gemiden ya da drondan çıkıp pete geçer.";
        row.AddChild(button);
        return row;
    }

    private static Label Heading(string text) => UiKit.Label(text, 14, UiStyle.Heading);
}
