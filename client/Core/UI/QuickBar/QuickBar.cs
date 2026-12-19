using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Combat;
using SpaceMMO.Client.Economy;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Settings;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The quick bars at the bottom centre: two rows of <see cref="SlotCount"/> slots, the first used with the keys 1-9
/// and 0, the second (right above it) with F1-F10 (unless changed in the settings, <see cref="KeyBindings"/>), or a
/// press.
/// <list type="bullet">
/// <item>A slot with laser ammunition loads it and, with a target locked, opens fire with it; pressing it again
/// while firing with it ceases fire. Without a target it only loads it.</item>
/// <item>A rocket slot chooses the rockets the rocket launcher fires, a salvo rocket slot those the multi rocket
/// launcher loads; pressed again while chosen, with a target locked, it fires (the rocket launcher one rocket, as
/// Space; the multi rocket launcher all it has loaded). The chosen one shows its launcher's boxes in the middle (one
/// for the rocket launcher, one per rocket of a salvo for the multi rocket launcher), filling as they load and
/// emptying when fired.</item>
/// <item>A mine slot lays that mine where the ship is; its box fills while the mine layer reloads.</item>
/// <item>An extra (the teleporter) is used from its slot (<see cref="ExtraRequested"/>: the HUD opens the star system
/// chart to pick where to go); its box fills while it reloads. Fitting an extra to the ship
/// puts it on the palette's Extras tab and in an empty slot (the one it had before, if free); taking it off takes it
/// off both.</item>
/// <item>An automation slot switches a launcher's firing on its own (lit while on).</item>
/// <item>A quick purchase (added from the shop, <see cref="AddPurchase"/>) buys its rounds at once; in the palette a
/// right press removes it.</item>
/// <item>The arrow at the end opens the palette above the bars: a row of category buttons right above them and the
/// chosen category's actions above that. Each row shows <see cref="SlotCount"/> at a time; the arrows at its ends
/// scroll it when there are more. Actions are dragged from there into any slot of either bar; while it is open, slots
/// are dragged onto each other (swapped, from one bar to the other too) or off the bars (emptied). A right press
/// empties a slot too.</item>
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
    private QuickCategory _category = QuickCategory.LaserAmmo;
    private List<QuickAction> _categoryActions = new();
    private int _itemOffset;
    private int _categoryOffset;
    private string? _pilot;
    /// <summary>The extras fitted when the hangar last changed (null until the first hangar after joining).</summary>
    private HashSet<ItemType>? _fittedExtras;
    /// <summary>The slot each extra had when it was taken off, to come back to.</summary>
    private readonly Dictionary<ItemType, int> _extraSlots = new();
    private double _untilRefresh;

    public bool PaletteOpen => _palette.Visible;

    /// <summary>An extra fitted to the ship was used from a slot: the HUD asks where to (the teleporter) and uses it.</summary>
    public event Action<ItemType>? ExtraRequested;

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
            button.AddThemeColorOverride("icon_pressed_color", UiStyle.Amber);
            button.AddThemeColorOverride("icon_hover_pressed_color", UiStyle.Amber);
            foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
                button.AddThemeStyleboxOverride(state, UiStyle.ButtonBox(state, radius: 0));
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
        {
            var box = UiStyle.ButtonBox(state, radius: 0);
            box.ContentMarginLeft = box.ContentMarginRight = 2;
            _toggle.AddThemeStyleboxOverride(state, box);
        }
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
        _hangar.Changed += OnHangarChanged;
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
            slot.DraggedOff += OnCleared;
            row.AddChild(slot);
            _slots[i] = slot;
        }
        return (panel, row);
    }

    public override void _ExitTree()
    {
        if (_hangar is null) return;
        NetworkClient.Instance.Joined -= OnJoined;
        _hangar.Changed -= OnHangarChanged;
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
        foreach (var slot in _slots) Refresh(slot);
        foreach (var slot in _paletteSlots) Refresh(slot);
    }

    private void Refresh(QuickSlot slot)
    {
        if (slot.Action?.Formation is { } formation && _hangar.State is { } owner)
        {
            slot.SetState("", owner.ActiveFormation == formation, false);
            return;
        }
        if (slot.Action is { PetLaunch: true } && _hangar.State is { } petOwner)
        {
            slot.SetState("", petOwner.Pet?.Out == true, false);
            return;
        }
        if (slot.Action?.PetModule is { } module && _hangar.State is { } petPilot)
        {
            slot.SetState("", petPilot.Pet?.ActiveModule == module, false);
            return;
        }
        if (slot.Action?.Extra is not null && _hangar.State is not null)
        {
            var launchers = _combat.Launchers;
            slot.SetState("", launchers.TeleportAtMs != 0, false); // lit while the teleport is under way
            if (launchers.TeleportReloadMs > 0)
                slot.SetCharge(1, LoadProgress(launchers.TeleportReadyMs, launchers.TeleportReloadMs, NetworkClient.Instance.ServerNowMs));
            else slot.SetCharge(0, 0f);
            return;
        }
        if (slot.Action?.Launcher is { } launcher && _hangar.State is { } pilot)
        {
            slot.SetState("", launcher == 1 ? pilot.AutoRockets : pilot.AutoSalvo, false);
            return;
        }
        if (slot.Action is { BuyCount: not null, Ammo: { } bought } && _hangar.State is { } buyer)
        {
            slot.SetState(Short(buyer.AmmoCount(bought)), false, false);
            return;
        }
        if (slot.Action?.Ammo is not { } type || _hangar.State is not { } state)
        {
            slot.SetState("", false, false);
            return;
        }
        var ammo = AmmoCatalog.Get(type);
        var loaded = ammo.Kind switch
        {
            AmmoKind.Rocket => state.SelectedRocket == type,
            AmmoKind.Salvo => state.SelectedSalvo == type,
            AmmoKind.Mine => false,
            _ => state.SelectedAmmo == type,
        };
        slot.SetState(Short(state.AmmoCount(type)), loaded, loaded && ammo.IsLaser && _combat.Attacking);
        RefreshCharge(slot, ammo.Kind, loaded);
    }

    /// <summary>The launcher's boxes on the chosen rockets (and on every mine), from what the server last told.</summary>
    private void RefreshCharge(QuickSlot slot, AmmoKind kind, bool chosen)
    {
        var launchers = _combat.Launchers;
        var now = NetworkClient.Instance.ServerNowMs;
        switch (kind)
        {
            case AmmoKind.Rocket when chosen && launchers.RocketReloadMs > 0:
                slot.SetCharge(1, LoadProgress(launchers.RocketReadyMs, launchers.RocketReloadMs, now));
                break;
            case AmmoKind.Salvo when chosen && launchers.SalvoSize > 0:
                var next = launchers.SalvoNextMs > 0 && launchers.SalvoLoaded < launchers.SalvoSize
                    ? LoadProgress(launchers.SalvoNextMs, launchers.SalvoReloadMs, now)
                    : 0f;
                slot.SetCharge(launchers.SalvoSize, launchers.SalvoLoaded + next);
                break;
            case AmmoKind.Mine when launchers.MineReloadMs > 0:
                slot.SetCharge(1, LoadProgress(launchers.MineReadyMs, launchers.MineReloadMs, now));
                break;
            default:
                slot.SetCharge(0, 0f);
                break;
        }
    }

    /// <summary>How far a reload that ends at <paramref name="readyMs"/> has come (0 just started, 1 done).</summary>
    private static float LoadProgress(long readyMs, int reloadMs, double nowMs) =>
        reloadMs <= 0 ? 1f : Mathf.Clamp(1f - (float)((readyMs - nowMs) / reloadMs), 0f, 1f);

    private void Use(QuickAction action)
    {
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
        if (action.Extra is { } extra && _hangar.State is { } user)
        {
            if (LoadoutMath.Extra(user, extra) is null)
                _notify($"{ItemCatalog.Get(extra).Name} gemine takılı değil. Mağazanın Ekstralar bölümünden alıp istasyonda takabilirsin.");
            else ExtraRequested?.Invoke(extra);
            return;
        }
        if (action.Launcher is { } launcher && _hangar.State is { } pilot)
        {
            var on = !(launcher == 1 ? pilot.AutoRockets : pilot.AutoSalvo);
            _hangar.SetAutomation(launcher, on);
            _notify($"{(launcher == 1 ? "Roketatar" : "Çoklu roketatar")} otomatik atışı {(on ? "açık" : "kapalı")}.");
            _untilRefresh = 0;
            return;
        }
        if (action is { BuyCount: { } count, Ammo: { } bought })
        {
            _hangar.Send(HangarActionType.BuyAmmo, (int)bought, count);
            _notify($"{count:N0} {AmmoCatalog.Get(bought).Name} satın alınıyor.");
            return;
        }
        if (action.Ammo is not { } type || _hangar.State is not { } state || _combat.IsDead) return;
        var ammo = AmmoCatalog.Get(type);
        if (state.AmmoCount(type) == 0)
        {
            _notify(ammo.IsLaser
                ? $"{ammo.Name} cephanen yok. Mağazanın Cephane bölümünden alabilirsin."
                : $"{ammo.Name} kalmadı. Mağazanın Cephane bölümünden alabilirsin.");
            return;
        }
        switch (ammo.Kind)
        {
            case AmmoKind.Mine:
                _combat.LayMine(type);
                return;
            case AmmoKind.Rocket or AmmoKind.Salvo:
                // Rockets: the first press chooses them for their launcher, a press on the chosen ones fires it at a
                // locked target (the multi rocket launcher all it has loaded).
                if ((ammo.IsRocket ? state.SelectedRocket : state.SelectedSalvo) != type) _hangar.SelectAmmo(type);
                else
                    _combat.LaunchRockets(ammo.IsRocket ? LaunchRocketsPacket.RocketLauncher : LaunchRocketsPacket.MultiLauncher);
                _untilRefresh = 0;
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

    private void UsePet(QuickAction action, HangarState state)
    {
        if (state.Pet is not { } pet)
        {
            _notify("Petin yok. Mağazanın Pet bölümünden alabilirsin.");
            return;
        }
        if (action.PetLaunch)
            _pet.Launch(!pet.Out);
        else if (action.PetModule is { } module)
        {
            if (!pet.Fitted.Contains(module))
            {
                _notify(pet.Modules.Contains(module)
                    ? $"{PetCatalog.ModuleName(module)} takılı değil; istasyonda Pet penceresinden (L) tak."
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
        _hangar.SelectFormation(formation);
        _untilRefresh = 0;
    }

    /// <summary>The hangar changed: a bought formation may open (or fill) the formations tab, a fitted extra the extras tab.</summary>
    private void OnHangarChanged()
    {
        UpdateExtras();
        var categories = Categories();
        if (!categories.Contains(_category)) ShowCategory(categories[0]);
        else if (_category is QuickCategory.Formations or QuickCategory.Extras
                 && !Actions(_category).Select(a => a.Id).SequenceEqual(_categoryActions.Select(a => a.Id)))
            ShowCategory(_category);
        else ShowCategories();
    }

    /// <summary>The palette's categories now: the formations only once the pilot has bought one.</summary>
    private List<QuickCategory> Categories() =>
        QuickAction.Categories.Where(c => (c != QuickCategory.Formations || _hangar?.State?.Formations.Count > 0)
                                          && (c != QuickCategory.Pet || _hangar?.State?.Pet is not null)).ToList();

    /// <summary>
    /// A category's actions in the palette: of the formations, only the default and those bought; the quick
    /// purchases this pilot added, in the shop's order (by ammunition, then by amount), not in the order added.
    /// </summary>
    private List<QuickAction> Actions(QuickCategory category)
    {
        if (category == QuickCategory.QuickBuy)
            return _pilot is null
                ? []
                : QuickAction.InShopOrder(ClientSettings.QuickBuys(_pilot).Select(QuickAction.Find).OfType<QuickAction>()).ToList();
        return QuickAction.In(category)
            .Where(a => a.Formation is not { } formation || _hangar?.State?.OwnsFormation(formation) == true)
            .Where(a => a.Extra is not { } extra || (_hangar?.State is { } state && LoadoutMath.Extra(state, extra) is not null))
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
        foreach (var slot in _slots.Where(slot => slot.Action is { } held && replaced.Contains(held.Id)))
        {
            // The new amount takes the old one's place (once; further slots of it are emptied).
            slot.SetAction(_slots.Any(other => other.Action?.Id == action.Id) ? null : action);
            changed = true;
        }
        // Quietly: the shop's button changes to "remove" and the slot fills (or the palette's tab has it).
        if (!_slots.Any(slot => slot.Action?.Id == action.Id) && _slots.FirstOrDefault(slot => slot.Action is null) is { } empty)
        {
            empty.SetAction(action);
            changed = true;
        }
        if (changed) Save();
        if (_category == QuickCategory.QuickBuy) ShowCategory(_category);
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
        var held = _slots.Where(slot => slot.Action?.Id == action.Id).ToList();
        foreach (var slot in held) slot.SetAction(null);
        if (held.Count > 0) Save();
        if (_category == QuickCategory.QuickBuy) ShowCategory(_category);
        _notify($"{action.Name} hızlı erişimden çıkarıldı.");
        _untilRefresh = 0;
    }

    /// <summary>A right press on a quick purchase in the palette removes it (slots that hold it keep it).</summary>
    private void OnPaletteCleared(QuickSlot slot)
    {
        if (_pilot is null || slot.Action is not { Category: QuickCategory.QuickBuy } action) return;
        ClientSettings.SetQuickBuys(_pilot, ClientSettings.QuickBuys(_pilot).Where(id => id != action.Id).ToArray());
        ShowCategory(QuickCategory.QuickBuy);
    }

    private void OnUsed(QuickSlot slot)
    {
        if (slot.Action is { } action) Use(action);
    }

    private void OnCleared(QuickSlot slot)
    {
        if (slot.Index < 0) return;
        slot.SetAction(null);
        Save();
    }

    private void OnDropped(QuickSlot target, string id, int from)
    {
        if (QuickAction.Find(id) is not { } action || from == target.Index) return;
        if (from >= 0 && from < _slots.Length) _slots[from].SetAction(target.Action); // swap between slots
        target.SetAction(action);
        _untilRefresh = 0;
        Save();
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
        _categoryActions = Actions(category);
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

    /// <summary>
    /// An extra newly fitted to the ship goes into an empty slot (the one it had before if that is free) unless the
    /// bar has it; one taken off leaves the bar.
    /// </summary>
    private void UpdateExtras()
    {
        if (_hangar.State is not { } state || _pilot is null) return;
        var fitted = LoadoutMath.Extras(state).Select(item => item.Type).ToHashSet();
        if (_fittedExtras is null)
        {
            _fittedExtras = fitted;
            return;
        }
        var changed = false;
        foreach (var gone in _fittedExtras.Except(fitted))
            for (var i = 0; i < _slots.Length; i++)
                if (_slots[i].Action?.Extra == gone)
                {
                    _extraSlots[gone] = i;
                    _slots[i].SetAction(null);
                    changed = true;
                }
        foreach (var added in fitted.Except(_fittedExtras))
        {
            if (_slots.Any(slot => slot.Action?.Extra == added)) continue;
            var place = _extraSlots.TryGetValue(added, out var before) && _slots[before].Action is null
                ? _slots[before]
                : _slots.FirstOrDefault(slot => slot.Action is null);
            if (place is null) continue;
            place.SetAction(QuickAction.ExtraAction(added));
            changed = true;
        }
        _fittedExtras = fitted;
        if (changed) Save();
        _untilRefresh = 0;
    }

    private void OnJoined(WelcomePacket welcome)
    {
        if (welcome.PilotName == _pilot) return;
        _pilot = welcome.PilotName;
        _fittedExtras = null;
        _extraSlots.Clear();
        if (_category == QuickCategory.QuickBuy) ShowCategory(_category);
        Load(ClientSettings.QuickBar(_pilot) ?? QuickAction.DefaultBar(SlotCount));
    }

    private void Load(string[] ids)
    {
        for (var i = 0; i < _slots.Length; i++)
            _slots[i].SetAction(i < ids.Length ? QuickAction.Find(ids[i]) : null);
        _untilRefresh = 0;
    }

    private void Save()
    {
        if (_pilot is null) return;
        var ids = new string[_slots.Length];
        for (var i = 0; i < _slots.Length; i++) ids[i] = _slots[i].Action?.Id ?? "";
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
        {
            var box = UiStyle.ButtonBox(state, radius: 0);
            box.ContentMarginLeft = box.ContentMarginRight = 1;
            button.AddThemeStyleboxOverride(state, box);
        }
        button.Pressed += scroll;
        return button;
    }

    private static PanelContainer Panel()
    {
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = UiStyle.WindowBack with { A = 0.85f },
            BorderColor = UiStyle.Edge with { A = 0.6f },
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
        });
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
