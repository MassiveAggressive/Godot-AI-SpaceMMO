using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Combat;
using SpaceMMO.Client.Economy;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Settings;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Progression;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The quick bars at the bottom centre: two rows of <see cref="SlotCount"/> slots, the first used with the keys 1-9
/// and 0, the second (right above it) with F1-F10 (unless changed in the settings, <see cref="KeyBindings"/>), or a
/// press.
/// <list type="bullet">
/// <item>A slot with laser ammunition loads it and, with a target locked, opens fire with it; pressing it again
/// while firing with it ceases fire. Without a target it only loads it.</item>
/// <item>A rocket slot works the same with the launchers: it chooses its rockets and, with a target locked, attacks with
/// them, the lasers firing or not; pressing it again stops them. The chosen one shows the launchers' boxes in the middle, one each, full once they are loaded and empty after firing.</item>
/// <item>Every weapon fitted to the ship has a slot of its own, found for it by itself (<see cref="WeaponLayout"/>): it turns
/// just that weapon on and off, at the locked target or on the locked ore, whatever the others do. A weapon dragged onto
/// another one's slot joins it: that slot fires them all from then on, as a group (while the palette is open, like every drag). A right press on a group breaks it up
/// (<see cref="OpenWeaponMenu"/>). The palette's weapons tab has them too, for those taken off the bars.</item>
/// <item>The mining slot turns the ship's mining tools on the locked ore, and off again; it shows how many there are.</item>
/// <item>A quick purchase (added from the shop, <see cref="AddPurchase"/>) buys its rounds at once; in the palette a
/// right press removes it.</item>
/// <item>The arrow at the end opens the palette above the bars: a row of category buttons right above them and the
/// chosen category's actions above that. A category is there only while the ship or the pilot has what it is for
/// (<see cref="Has"/>). Each row shows <see cref="SlotCount"/> at a time; the arrows at its ends
/// scroll it when there are more. Actions are dragged from there into any slot of either bar; while it is open, slots
/// are dragged onto each other (swapped, from one bar to the other too; weapons are grouped) or off the bars (emptied).
/// While it is closed nothing is dragged, so a slip in a fight changes nothing. A right press empties a slot (a weapon's slot through its menu).</item>
/// </list>
/// Each pilot's bars are kept on this computer (one list, the first bar's slots first) (<see cref="ClientSettings.QuickBar"/>); a new pilot starts with the
/// ammunition types in the first slots.
/// </summary>
[GlobalClass]
public partial class QuickBar : VBoxContainer
{
    /// <summary>Slots on each bar (and places in each row of the palette).</summary>
    public const int SlotCount = 10;
    public const int BarCount = 2;
    private const double RefreshSeconds = 0.05;

    private PlayerHangar _hangar = null!;
    private PlayerCombat _combat = null!;
    private PetControl _pet = null!;
    private Action<string> _notify = null!;

    /// <summary>The slots of both bars: the first bar's (the bottom one) first.</summary>
    private readonly QuickSlot[] _slots = new QuickSlot[SlotCount * BarCount];
    private const float ArrowWidth = 20f;
    /// <summary>
    /// The palette toggle and the gap between it and the first bar: together as wide as the palette's right arrow
    /// and its frame, so the palette's columns sit right over the slots.
    /// </summary>
    private const float ToggleGap = 3f;
    private const float ToggleWidth = ArrowWidth - ToggleGap; // + the bar panel's 1 px frame

    private readonly QuickSlot[] _paletteSlots = new QuickSlot[SlotCount];
    private readonly Button[] _categoryButtons = new Button[SlotCount];
    private PanelContainer _palette = null!;
    private Button _toggle = null!;
    private Button _itemsLeft = null!;
    private Button _itemsRight = null!;
    private Button _categoriesLeft = null!;
    private Button _categoriesRight = null!;
    /// <summary>The weapon slots' right-press menu, and what each of its entries does (by id).</summary>
    private PopupMenu _weaponMenu = null!;
    private readonly List<Action> _menuActions = new();
    /// <summary>What the player put in each slot, except the weapons: those are in <see cref="_layout"/>, for the ship flown.</summary>
    private readonly QuickAction?[] _placed = new QuickAction?[SlotCount * BarCount];
    private WeaponLayout? _layout;
    private ShipWeapons _weapons = ShipWeapons.None;
    private int _weaponsVersion = -1;
    private QuickCategory _category = QuickCategory.LaserAmmo;
    private List<QuickAction> _categoryActions = new();
    private int _itemOffset;
    private int _categoryOffset;
    private string? _pilot;
    private double _untilRefresh;

    public bool PaletteOpen => _palette.Visible;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        // Always as wide as the open palette, so the bar does not move when it opens (the scene centres it).
        CustomMinimumSize = new Vector2(2 * ArrowWidth + SlotCount * WindowBar.ButtonSize + 2, 0);
        AddThemeConstantOverride("separation", 2);
        Alignment = AlignmentMode.End;

        _palette = Panel();
        _palette.Visible = false;
        // Bar and palette meet on the right: the palette's right arrows over the bar's toggle, its columns over the
        // slots, its left arrows sticking out on the left.
        _palette.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        var paletteRows = new VBoxContainer();
        paletteRows.AddThemeConstantOverride("separation", 2);
        _palette.AddChild(paletteRows);

        _weaponMenu = new PopupMenu();
        _weaponMenu.IdPressed += id =>
        {
            if (id >= 0 && id < _menuActions.Count) _menuActions[(int)id]();
        };
        AddChild(_weaponMenu);

        // The category's actions on top, the categories under them (next to the bar).
        var items = Row();
        paletteRows.AddChild(items);
        _itemsLeft = Arrow("◀", "Sola kaydır", () => ScrollItems(-1));
        items.AddChild(_itemsLeft);
        for (var i = 0; i < SlotCount; i++)
        {
            var slot = QuickSlot.Create(-1, "");
            slot.DragEnabled = true;
            slot.Used += OnUsed;
            items.AddChild(slot);
            _paletteSlots[i] = slot;
        }
        _itemsRight = Arrow("▶", "Sağa kaydır", () => ScrollItems(1));
        items.AddChild(_itemsRight);

        var categories = Row();
        paletteRows.AddChild(categories);
        _categoriesLeft = Arrow("◀", "Sola kaydır", () => ScrollCategories(-1));
        categories.AddChild(_categoriesLeft);
        for (var i = 0; i < SlotCount; i++)
        {
            var place = i;
            var button = new Button
            {
                ToggleMode = true,
                FocusMode = FocusModeEnum.None,
                CustomMinimumSize = new Vector2(WindowBar.ButtonSize, WindowBar.ButtonSize),
                ExpandIcon = true,
                IconAlignment = HorizontalAlignment.Center,
                MouseDefaultCursorShape = CursorShape.PointingHand,
            };
            button.AddThemeConstantOverride("icon_max_width", 18);
            button.AddThemeColorOverride("icon_normal_color", UiStyle.TextDim);
            button.AddThemeColorOverride("icon_pressed_color", UiStyle.Heading);
            button.AddThemeColorOverride("icon_hover_pressed_color", UiStyle.Heading);
            foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
                button.AddThemeStyleboxOverride(state, UiStyle.IconButtonBox(state));
            button.Pressed += () => OnCategoryPressed(place);
            categories.AddChild(button);
            _categoryButtons[i] = button;
        }
        _categoriesRight = Arrow("▶", "Sağa kaydır", () => ScrollCategories(1));
        categories.AddChild(_categoriesRight);
        AddChild(_palette);

        // The second bar above the first; both meet the palette on the right, their slots in the same columns.
        // The toggle stands apart, right of the first bar (ToggleGap); the second bar leaves that room empty (outside
        // its panel) so its slots stay over the first bar's.
        var second = Bar(1);
        AddChild(Beside(second.Panel, new Control
        {
            CustomMinimumSize = new Vector2(ToggleWidth, 0),
            MouseFilter = MouseFilterEnum.Ignore,
        }));
        var (barPanel, _) = Bar(0);
        _toggle = new Button
        {
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(ToggleWidth, WindowBar.ButtonSize + 2), // as tall as the bar's panel
            Text = "▲",
            TooltipText = "Hızlı erişim çubuğunu düzenle",
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        _toggle.AddThemeFontSizeOverride("font_size", 11);
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
            _toggle.AddThemeStyleboxOverride(state, state.StartsWith("hover")
                ? UiStyle.CellBox(filled: true, hovered: true) : UiStyle.BarBack());
        _toggle.AddThemeColorOverride("font_color", UiStyle.TextDim);
        _toggle.Pressed += TogglePalette;
        AddChild(Beside(barPanel, _toggle));

        ShowCategories();
        ShowCategory(_category);
        Load(QuickAction.DefaultBar(SlotCount));
    }

    public void Setup(PlayerHangar hangar, PlayerCombat combat, PetControl pet, Action<string> notify)
    {
        _hangar = hangar;
        _combat = combat;
        _pet = pet;
        _notify = notify;
        _hangar.Changed += UpdateWeapons;
        KeyBindings.Changed += OnKeysChanged;
        foreach (var slot in _paletteSlots) slot.Cleared += OnPaletteCleared;
        NetworkClient.Instance.Joined += OnJoined;
        if (NetworkClient.Instance.Welcome is { } welcome) OnJoined(welcome);
    }

    /// <summary>The panel and row of bar <paramref name="bar"/> (0 the first), with its slots.</summary>
    private (PanelContainer Panel, HBoxContainer Row) Bar(int bar)
    {
        var panel = Panel();
        panel.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        var row = Row();
        panel.AddChild(row);
        for (var i = bar * SlotCount; i < (bar + 1) * SlotCount; i++)
        {
            var slot = QuickSlot.Create(i, KeyText(i));
            slot.Used += OnUsed;
            slot.Cleared += OnCleared;
            slot.Dropped += OnDropped;
            slot.DraggedOff += OnDraggedOff;
            row.AddChild(slot);
            _slots[i] = slot;
        }
        return (panel, row);
    }

    public override void _ExitTree()
    {
        if (_hangar is null) return;
        NetworkClient.Instance.Joined -= OnJoined;
        _hangar.Changed -= UpdateWeapons;
        KeyBindings.Changed -= OnKeysChanged;
    }

    /// <summary>Uses slot <paramref name="index"/> (0 is the key 1, 9 the key 0; 10-19 the second bar's F1-F10).</summary>
    public void Activate(int index)
    {
        if (index >= 0 && index < _slots.Length && _slots[index].Action is { } action) Use(action);
    }

    /// <summary>Shows the palette's category at <paramref name="index"/> (of those shown now), if there is one.</summary>
    public void ShowCategoryAt(int index)
    {
        var categories = Categories();
        if (index >= 0 && index < categories.Count) ShowCategory(categories[index]);
    }

    public void TogglePalette()
    {
        _palette.Visible = !_palette.Visible;
        _toggle.Text = _palette.Visible ? "▼" : "▲";
        _toggle.TooltipText = _palette.Visible ? "Düzenlemeyi bitir" : "Hızlı erişim çubuğunu düzenle";
        foreach (var slot in _slots) slot.DragEnabled = _palette.Visible;
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree() || _hangar is null) return;
        _untilRefresh -= delta;
        if (_untilRefresh > 0) return;
        _untilRefresh = RefreshSeconds;
        UpdateWeapons();
        foreach (var slot in _slots) Refresh(slot);
        foreach (var slot in _paletteSlots) Refresh(slot);
    }

    /// <summary>The ship's weapons again, once what the pilot owns, has fitted or flies changed; new ones get their slots.</summary>
    private void UpdateWeapons()
    {
        if (_hangar.Version == _weaponsVersion || _pilot is null || _hangar.State is not { } state) return;
        _weaponsVersion = _hangar.Version;
        _weapons = ShipWeapons.Of(state);
        if (_layout?.Ship != state.ActiveShip) _layout = WeaponLayout.Load(_pilot, state.ActiveShip);
        if (Arrange()) _layout.Save();
        ShowSlots();
        RefreshPalette();
    }

    private bool Arrange() => _layout?.Arrange(_weapons, slot => _placed[slot] is not null) == true;

    /// <summary>What every slot holds now: what was put there, else the weapons there of which any is fitted.</summary>
    private void ShowSlots()
    {
        for (var i = 0; i < _slots.Length; i++)
        {
            var action = _placed[i];
            if (action is null && _layout?.At(i).Where(key => _weapons.Find(key) is not null).ToList() is { Count: > 0 } keys)
                action = QuickAction.OfWeapons(keys);
            if (action?.Id != _slots[i].Action?.Id) _slots[i].SetAction(action);
        }
        _untilRefresh = 0;
    }

    /// <summary>The weapons of a slot that are fitted to the ship.</summary>
    private List<ShipWeapons.Weapon> WeaponsOf(QuickAction action) =>
        action.Weapons.Select(_weapons.Find).OfType<ShipWeapons.Weapon>().ToList();

    private void RefreshWeapons(QuickSlot slot, QuickAction action)
    {
        var weapons = WeaponsOf(action);
        var on = weapons.Count(weapon => _combat.Firing.Contains(weapon.ItemId));
        // Red while all of them fire, amber while some do.
        slot.SetState(weapons.Count > 1 ? $"×{weapons.Count}" : "", on > 0, on > 0 && on == weapons.Count);
        slot.SetDim(!weapons.Exists(weapon => weapon.Works));
        var boxes = 0;
        var loaded = 0;
        var now = NetworkClient.Instance.ServerNowMs;
        foreach (var weapon in weapons)
            if (weapon.IsLauncher && _combat.Launchers.ReadyMs(weapon.ItemId) is { } readyMs)
                loaded |= now >= readyMs ? 1 << boxes++ : 0 << boxes++;
        slot.SetCharge(boxes, loaded);
    }

    private void Refresh(QuickSlot slot)
    {
        if (slot.Action is { Category: QuickCategory.Weapons } weapons)
        {
            RefreshWeapons(slot, weapons);
            return;
        }
        if (slot.Action?.Formation is { } formation && _hangar.State is { } owner)
        {
            slot.SetState("", owner.ActiveFormation == formation, false);
            return;
        }
        if (slot.Action is { PetLaunch: true } && _hangar.State is { } petOwner)
        {
            slot.SetState("", petOwner.ActivePet?.Out == true, false);
            return;
        }
        if (slot.Action?.PetModule is { } module && _hangar.State is { } petPilot)
        {
            slot.SetState("", petPilot.ActivePet?.ActiveModule == module, false);
            return;
        }
        if (slot.Action is { Mining: true } && _hangar.State is { } miner)
        {
            slot.SetState(MiningMath.Tools(miner).Count().ToString(), _combat.Mining, _combat.Mining);
            return;
        }
        if (slot.Action is { BuyCount: not null, Ammo: { } bought } && _hangar.State is { } buyer)
        {
            slot.SetState(Short(buyer.AmmoCount(bought)), false, false);
            slot.SetDim(buyer.Station == 0); // sold only at stations
            return;
        }
        if (slot.Action?.Ammo is not { } type || _hangar.State is not { } state)
        {
            slot.SetState("", false, false);
            return;
        }
        var ammo = AmmoCatalog.Get(type);
        var loaded = (ammo.IsRocket ? state.SelectedRocket : state.SelectedAmmo) == type;
        slot.SetState(Short(state.AmmoCount(type)), loaded, loaded && (ammo.IsLaser ? _combat.Attacking
            : _combat.RocketAttack || (_combat.Launchers.Launchers ?? []).Any(launcher => _combat.Firing.Contains(launcher.ItemId))));
        // The launchers' boxes on the chosen rockets, from what the server last told.
        var launchers = ammo.IsRocket && loaded ? _combat.Launchers.Launchers ?? [] : [];
        var full = 0;
        for (var i = 0; i < launchers.Count; i++)
            if (NetworkClient.Instance.ServerNowMs >= launchers[i].ReadyMs) full |= 1 << i;
        slot.SetCharge(launchers.Count, full);
    }

    private void Use(QuickAction action)
    {
        if (action.Category == QuickCategory.Weapons)
        {
            if (_hangar.State is { } pilotOf) UseWeapons(action, pilotOf);
            return;
        }
        if (action.Formation is { } formation)
        {
            UseFormation(formation);
            return;
        }
        if ((action.PetLaunch || action.PetModule is not null) && _hangar.State is { } owner)
        {
            UsePet(action, owner);
            return;
        }
        if (action.Mining && _hangar.State is { } miner)
        {
            UseMining(miner);
            return;
        }
        if (action is { BuyCount: { } count, Ammo: { } bought })
        {
            if (_hangar.State is not { Station: not 0 })
            {
                _notify("Cephane yalnızca istasyonda satın alınır.");
                return;
            }
            _hangar.Send(HangarActionType.BuyAmmo, (int)bought, count, 1); // into the hold
            _notify($"{count:N0} {AmmoCatalog.Get(bought).Name} satın alınıyor.");
            return;
        }
        if (action.Ammo is not { } type || _hangar.State is not { } state || _combat.IsDead) return;
        var ammo = AmmoCatalog.Get(type);
        if (UiKit.LockText(state.Skills, Requirements.For(type)) is { } locked)
        {
            _notify($"{ammo.Name}: {locked}.");
            return;
        }
        if (state.AmmoCount(type) == 0)
        {
            _notify(ammo.IsLaser
                ? $"Gemide {ammo.Name} cephanesi yok. İstasyonda satın alabilir ya da oradakinden yükleyebilirsin."
                : $"Gemide {ammo.Name} yok. İstasyonda satın alabilir ya da oradakinden yükleyebilirsin.");
            return;
        }
        if (ammo.IsRocket)
        {
            UseRockets(type, state);
            return;
        }
        if (_combat.Attacking && state.SelectedAmmo == type)
        {
            _combat.SetAttack(false);
            return;
        }
        _hangar.SelectAmmo(type);
        if (_combat.Target is not null) _combat.SetAttack(true);
        _untilRefresh = 0;
    }

    /// <summary>Attacks with these rockets, the lasers firing or not; again while attacking with them stops the rockets.</summary>
    private void UseRockets(AmmoType type, HangarState state)
    {
        _untilRefresh = 0;
        if (_combat.RocketAttack && state.SelectedRocket == type)
        {
            _combat.SetRocketAttack(false);
            return;
        }
        _hangar.SelectAmmo(type);
        if (_combat.Target is null) return;
        if (!LoadoutMath.Launchers(state).Any())
        {
            _notify("Gemide çalışan roketatar yok. Envanterden geminin ekipmanına sürükleyerek takabilirsin.");
            return;
        }
        _combat.SetRocketAttack(true);
    }

    /// <summary>
    /// Turns a weapon or a group on, or off again if all of it that can work on the target is on. The others go on as they were.
    /// </summary>
    private void UseWeapons(QuickAction action, HangarState state)
    {
        if (_combat.IsDead) return;
        UpdateWeapons();
        _untilRefresh = 0;
        var fitted = WeaponsOf(action);
        if (fitted.Count == 0)
        {
            _notify("Bu silah gemide takılı değil.");
            return;
        }
        var working = fitted.Where(weapon => weapon.Works).ToList();
        if (working.Count == 0)
        {
            var type = fitted[0].Type!.Value; // drones' lasers always work
            var why = UiKit.LockText(state.Skills, Requirements.For(type)) ?? "kapalı, geminin gücü ya da CPU'su yetmiyor";
            _notify($"{ItemCatalog.Get(type).Name}: {why}.");
            return;
        }
        var ore = _combat.Ore is not null;
        if (!ore && _combat.Target is null)
        {
            _notify(working.TrueForAll(weapon => weapon.IsTool) ? "Önce bir madene basıp onu hedef al." : "Önce bir gemiye basıp onu hedef al.");
            return;
        }
        var useful = working.Where(weapon => weapon.IsTool == ore).ToList();
        if (useful.Count == 0)
        {
            _notify(ore ? "Madeni yalnızca maden silahları kazar." : "Maden silahları gemilere ateş etmez.");
            return;
        }
        // What has no ammunition cannot start, so it does not count as "still off".
        var ready = useful.Where(weapon => weapon.IsTool || HasAmmo(state, weapon.IsLaser)).ToList();
        if (ready.Count == 0)
        {
            _notify(useful[0].IsLaser
                ? "Lazer cephanen yok. Mağazanın Cephane bölümünden alabilirsin."
                : "Roketin kalmadı. Mağazanın Cephane bölümünden alabilirsin.");
            return;
        }
        var off = ready.TrueForAll(weapon => _combat.Firing.Contains(weapon.ItemId));
        _combat.SetWeapons((off ? useful : ready).Select(weapon => weapon.ItemId).ToList(), !off);
    }

    private static bool HasAmmo(HangarState state, bool lasers) =>
        (lasers ? AmmoCatalog.Lasers : AmmoCatalog.Rockets).Any(type => state.AmmoCount(type) > 0 && state.CanUse(type));

    /// <summary>Turns the mining tools on the locked ore; again while they work turns them off.</summary>
    private void UseMining(HangarState state)
    {
        _untilRefresh = 0;
        if (_combat.Mining) _combat.SetMining(false);
        else if (!MiningMath.Tools(state).Any()) _notify("Gemide çalışan maden silahı yok. Envanterden geminin ekipmanına sürükleyerek takabilirsin.");
        else if (_combat.Ore is null) _notify("Önce bir madene basıp onu hedef al.");
        else _combat.SetMining(true);
    }

    private void UsePet(QuickAction action, HangarState state)
    {
        if (state.ActivePet is not { } pet)
        {
            _notify(_pet.WhyNone);
            return;
        }
        if (action.PetLaunch)
            _pet.Launch(!pet.Out);
        else if (action.PetModule is { } module)
        {
            if (!pet.Fitted.Contains(module))
            {
                _notify(state.SpareModules(module) > 0
                    ? $"{PetCatalog.ModuleName(module)} bu pette takılı değil; üs istasyonunda envanterden petin modül slotuna sürükle."
                    : $"{PetCatalog.ModuleName(module)} sende yok. Mağazanın Pet bölümünden alabilirsin.");
                return;
            }
            _pet.LaunchWith(module);
        }
        _untilRefresh = 0;
    }

    private void UseFormation(FormationType formation)
    {
        if (_hangar.State is not { } state) return;
        if (!state.OwnsFormation(formation))
        {
            _notify($"{FormationCatalog.Get(formation).Name} formasyonu sende yok. Mağazanın Dronlar bölümünden alabilirsin.");
            return;
        }
        if (UiKit.LockText(state.Skills, Requirements.For(formation)) is { } locked)
        {
            _notify($"{FormationCatalog.Get(formation).Name}: {locked}.");
            return;
        }
        _hangar.SelectFormation(formation);
        _untilRefresh = 0;
    }

    /// <summary>
    /// The palette again after something it depends on changed (the ship, what is on it, what the pilot owns, the quick
    /// purchases): categories come and go, the one shown gives way to the first when it goes, its actions are filled again
    /// only if they differ (the row keeps its place).
    /// </summary>
    private void RefreshPalette()
    {
        var categories = Categories();
        if (categories.Count > 0 && !categories.Contains(_category)) ShowCategory(categories[0]);
        else if (!ShownActions(categories).Select(a => a.Id).SequenceEqual(_categoryActions.Select(a => a.Id))) ShowCategory(_category);
        else ShowCategories();
    }

    /// <summary>The chosen category's actions, or none while it is not among those shown.</summary>
    private List<QuickAction> ShownActions(List<QuickCategory> categories) => categories.Contains(_category) ? Actions(_category) : [];

    private List<QuickCategory> Categories() => QuickAction.Categories.Where(Has).ToList();

    /// <summary>Whether the ship flown (or the pilot) has what a category is for; one without it is not shown.</summary>
    private bool Has(QuickCategory category) => _hangar?.State is { } state && category switch
    {
        QuickCategory.LaserAmmo => _weapons.All.Any(weapon => weapon.IsLaser),
        QuickCategory.Rockets => _weapons.All.Any(weapon => weapon.IsLauncher),
        QuickCategory.Weapons => _weapons.All.Count > 0,
        QuickCategory.Mining => _weapons.All.Any(weapon => weapon.IsTool),
        QuickCategory.QuickBuy => _pilot is not null && ClientSettings.QuickBuys(_pilot).Length > 0,
        QuickCategory.Pet => state.ActivePet is not null,
        QuickCategory.Formations => state.Formations.Count > 0 && state.DronesOf(state.ActiveShip).Any(),
        _ => true,
    };

    /// <summary>
    /// A category's actions in the palette: the ship's weapons one by one; of the formations, only the default and those
    /// bought; the quick purchases this pilot added, in the shop's order (by ammunition, then by amount), not in the order added.
    /// </summary>
    private List<QuickAction> Actions(QuickCategory category)
    {
        if (category == QuickCategory.Weapons)
            return _weapons.All.Select(weapon => QuickAction.OfWeapons([weapon.Key])).OfType<QuickAction>().ToList();
        if (category == QuickCategory.QuickBuy)
            return _pilot is null
                ? []
                : QuickAction.InShopOrder(ClientSettings.QuickBuys(_pilot).Select(QuickAction.Find).OfType<QuickAction>()).ToList();
        return QuickAction.In(category)
            .Where(a => a.Formation is not { } formation || _hangar?.State?.OwnsFormation(formation) == true)
            .ToList();
    }

    /// <summary>
    /// Adds buying <paramref name="count"/> rounds of <paramref name="type"/> to the quick purchases (the palette's
    /// tab), and to the first empty slot of the bar if there is one. It replaces any other amount of the same
    /// ammunition: off the palette, and in the slots that held it.
    /// </summary>
    public void AddPurchase(AmmoType type, int count)
    {
        if (_pilot is null) return;
        var action = QuickAction.Purchase(type, count);
        var replaced = ClientSettings.QuickBuys(_pilot)
            .Where(id => id != action.Id && QuickAction.Find(id) is { Category: QuickCategory.QuickBuy } other && other.Ammo == type)
            .ToHashSet();
        var list = ClientSettings.QuickBuys(_pilot).Where(id => !replaced.Contains(id)).ToList();
        if (!list.Contains(action.Id)) list.Add(action.Id);
        ClientSettings.SetQuickBuys(_pilot, list.ToArray());
        var changed = false;
        for (var i = 0; i < _placed.Length; i++)
        {
            if (_placed[i] is not { } held || !replaced.Contains(held.Id)) continue;
            // The new amount takes the old one's place (once; further slots of it are emptied).
            _placed[i] = _placed.Any(other => other?.Id == action.Id) ? null : action;
            changed = true;
        }
        // Quietly: the shop's button changes to "remove" and the slot fills (or the palette's tab has it).
        if (!_placed.Any(held => held?.Id == action.Id) && Array.FindIndex(_slots, slot => slot.Action is null) is >= 0 and var empty)
        {
            _placed[empty] = action;
            changed = true;
        }
        if (changed) SlotsChanged();
        RefreshPalette();
        _untilRefresh = 0;
    }

    /// <summary>Whether buying <paramref name="count"/> rounds of <paramref name="type"/> is a quick purchase.</summary>
    public bool HasPurchase(AmmoType type, int count) =>
        _pilot is not null && ClientSettings.QuickBuys(_pilot).Contains(QuickAction.Purchase(type, count).Id);

    /// <summary>Takes a quick purchase away: off the palette's tab and out of the slots that hold it.</summary>
    public void RemovePurchase(AmmoType type, int count)
    {
        if (_pilot is null) return;
        var action = QuickAction.Purchase(type, count);
        ClientSettings.SetQuickBuys(_pilot, ClientSettings.QuickBuys(_pilot).Where(id => id != action.Id).ToArray());
        for (var i = 0; i < _placed.Length; i++)
            if (_placed[i]?.Id == action.Id) _placed[i] = null;
        SlotsChanged();
        RefreshPalette();
        _notify($"{action.Name} hızlı erişimden çıkarıldı.");
        _untilRefresh = 0;
    }

    // ---- Changing the slots ----

    /// <summary>After a change: weapons without a slot look for one, everything is saved and shown.</summary>
    private void SlotsChanged()
    {
        Arrange();
        _layout?.Save();
        Save();
        ShowSlots();
    }

    /// <summary>
    /// Something was let go on a slot. A weapon (or a group) onto another one joins it; any other pair changes places, and
    /// something from the palette takes the slot (weapons that were there move to another). Let go on the slot it came
    /// from, nothing changes.
    /// </summary>
    private void OnDropped(QuickSlot target, string id, int from)
    {
        if (QuickAction.Find(id) is not { } action) return;
        UpdateWeapons();
        var at = target.Index;
        if (from == at) return;
        if (action.Weapons.Count > 0)
        {
            if (_layout is null) return;
            // With those of the group that are not fitted now.
            var keys = from >= 0 ? _layout.At(from).ToList() : action.Weapons;
            if (target.Action is { Weapons.Count: > 0 }) _layout.Join(at, keys);
            else
            {
                _layout.Put(at, keys);
                if (from >= 0) _placed[from] = _placed[at];
                _placed[at] = null;
            }
        }
        else
        {
            if (from >= 0)
            {
                _placed[from] = _placed[at];
                if (_placed[from] is null) _layout?.Swap(from, at);
            }
            _placed[at] = action;
            _layout?.Empty(at, off: false);
        }
        SlotsChanged();
    }

    /// <summary>Dragged off the bars (only while they are being edited): the slot is emptied.</summary>
    private void OnDraggedOff(QuickSlot slot)
    {
        if (PaletteOpen) Empty(slot);
    }

    private void Empty(QuickSlot slot)
    {
        if (slot.Action is { Weapons.Count: > 0 }) _layout?.Empty(slot.Index, off: true);
        _placed[slot.Index] = null;
        SlotsChanged();
    }

    private void OnUsed(QuickSlot slot)
    {
        if (slot.Action is { } action) Use(action);
    }

    private void OnCleared(QuickSlot slot)
    {
        if (slot.Action is { Weapons.Count: > 0 }) OpenWeaponMenu(slot);
        else Empty(slot);
    }

    /// <summary>A right press in the palette removes a quick purchase (slots that hold it keep it).</summary>
    private void OnPaletteCleared(QuickSlot slot)
    {
        if (_pilot is null || slot.Action is not { Category: QuickCategory.QuickBuy } action) return;
        ClientSettings.SetQuickBuys(_pilot, ClientSettings.QuickBuys(_pilot).Where(id => id != action.Id).ToArray());
        RefreshPalette();
    }

    /// <summary>The right-press menu of a weapon slot: a group is broken up, a weapon grouped with all of its model, either taken off the bar.</summary>
    private void OpenWeaponMenu(QuickSlot slot)
    {
        UpdateWeapons();
        if (_layout is not { } layout || slot.Action is not { Weapons.Count: > 0 } action) return;
        _weaponMenu.Clear();
        _menuActions.Clear();
        if (action.Weapons.Count > 1)
            MenuItem("Grubu boz", () =>
            {
                layout.BreakUp(slot.Index, action.Weapons[0]);
                SlotsChanged();
                if (action.Weapons.Any(key => !Enumerable.Range(0, _slots.Length).Any(i => layout.At(i).Contains(key))))
                    _notify("Çubukta boş slot kalmadı: açıkta kalan silahlar paletin Silahlar sekmesinde.");
            });
        else if (_weapons.Find(action.Weapons[0])?.Type is { } type)
        {
            var same = _weapons.All.Where(weapon => weapon.Type == type).Select(weapon => weapon.Key).ToList();
            if (same.Count > 1)
                MenuItem($"{same.Count} × {ItemCatalog.Get(type).Name} grupla", () =>
                {
                    layout.Join(slot.Index, same);
                    SlotsChanged();
                });
        }
        MenuItem("Slotu boşalt", () => Empty(slot));
        // Above the slot: the bars are at the bottom of the screen.
        _weaponMenu.ResetSize();
        var at = slot.GetScreenPosition();
        _weaponMenu.Position = new Vector2I((int)at.X, (int)at.Y - _weaponMenu.Size.Y - 2);
        _weaponMenu.Popup();
    }

    private void MenuItem(string text, Action chosen)
    {
        _weaponMenu.AddItem(text, _menuActions.Count);
        _menuActions.Add(chosen);
    }

    private void OnCategoryPressed(int place)
    {
        var index = _categoryOffset + place;
        var categories = Categories();
        if (index < categories.Count) ShowCategory(categories[index]);
        else ShowCategories(); // an empty place: keep the current one lit
    }

    private void ShowCategory(QuickCategory category)
    {
        _category = category;
        _categoryActions = ShownActions(Categories());
        _itemOffset = 0;
        ShowCategories();
        ShowItems();
    }

    private void ScrollItems(int step)
    {
        _itemOffset = Math.Clamp(_itemOffset + step, 0, Math.Max(0, _categoryActions.Count - SlotCount));
        ShowItems();
    }

    private void ScrollCategories(int step)
    {
        _categoryOffset = Math.Clamp(_categoryOffset + step, 0, Math.Max(0, Categories().Count - SlotCount));
        ShowCategories();
    }

    /// <summary>The category buttons from <see cref="_categoryOffset"/> on; places past the last are empty.</summary>
    private void ShowCategories()
    {
        var all = Categories();
        for (var i = 0; i < SlotCount; i++)
        {
            var button = _categoryButtons[i];
            var index = _categoryOffset + i;
            var shown = index < all.Count;
            button.Icon = shown ? UiStyle.Icon(QuickAction.CategoryIcon(all[index])) : null;
            button.TooltipText = shown ? QuickAction.CategoryName(all[index]) : "";
            button.Disabled = !shown;
            button.SetPressedNoSignal(shown && all[index] == _category);
        }
        _categoriesLeft.Disabled = _categoryOffset == 0;
        _categoriesRight.Disabled = _categoryOffset + SlotCount >= all.Count;
    }

    /// <summary>The chosen category's actions from <see cref="_itemOffset"/> on; places past the last are empty.</summary>
    private void ShowItems()
    {
        for (var i = 0; i < SlotCount; i++)
        {
            var index = _itemOffset + i;
            _paletteSlots[i].SetAction(index < _categoryActions.Count ? _categoryActions[index] : null);
        }
        _itemsLeft.Disabled = _itemOffset == 0;
        _itemsRight.Disabled = _itemOffset + SlotCount >= _categoryActions.Count;
        _untilRefresh = 0;
    }

    private void OnJoined(WelcomePacket welcome)
    {
        if (welcome.PilotName == _pilot) return;
        _pilot = welcome.PilotName;
        _layout = null;
        _weaponsVersion = -1;
        Load(ClientSettings.QuickBar(_pilot) ?? QuickAction.DefaultBar(SlotCount));
    }

    private void Load(string[] ids)
    {
        for (var i = 0; i < _slots.Length; i++)
            _placed[i] = i < ids.Length && QuickAction.Find(ids[i]) is { Weapons.Count: 0 } action ? action : null;
        ShowSlots();
    }

    private void Save()
    {
        if (_pilot is null) return;
        var ids = new string[_slots.Length];
        for (var i = 0; i < _slots.Length; i++) ids[i] = _placed[i]?.Id ?? "";
        ClientSettings.SetQuickBar(_pilot, ids);
    }

    /// <summary>The key of slot <paramref name="index"/> (1-9, then 0, then F1-F10, unless the player changed them).</summary>
    private static string KeyText(int index) => KeyBindings.Label(KeyBindings.SlotAction(index));

    private void OnKeysChanged()
    {
        for (var i = 0; i < _slots.Length; i++) _slots[i].SetKeyText(KeyText(i));
    }

    /// <summary>A count that fits in the corner of a slot (950, 9,5k, 125k, 1,2M).</summary>
    private static string Short(int count) => QuickAction.ShortCount(count);

    private static Button Arrow(string text, string tooltip, Action scroll)
    {
        var button = new Button
        {
            Text = text,
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(ArrowWidth, WindowBar.ButtonSize),
            TooltipText = tooltip,
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        button.AddThemeFontSizeOverride("font_size", 10);
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
            button.AddThemeStyleboxOverride(state, UiStyle.IconButtonBox(state, margin: 1));
        button.AddThemeColorOverride("font_color", UiStyle.TextDim);
        button.Pressed += scroll;
        return button;
    }

    private static PanelContainer Panel()
    {
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", UiStyle.BarBack()); // its unseen 1 px edge is part of the bars' measures
        return panel;
    }

    /// <summary>A bar's panel and what goes right of it, in a row of their own (kept to the right).</summary>
    private static HBoxContainer Beside(Control bar, Control right)
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkEnd };
        row.AddThemeConstantOverride("separation", (int)ToggleGap);
        bar.SizeFlagsHorizontal = SizeFlags.Fill;
        row.AddChild(bar);
        row.AddChild(right);
        return row;
    }

    private static HBoxContainer Row()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 0);
        return row;
    }
}
