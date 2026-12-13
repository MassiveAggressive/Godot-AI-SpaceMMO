using System;
using System.Collections.Generic;
using Godot;
using SpaceMMO.Client.Combat;
using SpaceMMO.Client.Economy;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Settings;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The quick bar at the bottom centre: <see cref="SlotCount"/> slots, used with the keys 1-9 and 0 or a press.
/// <list type="bullet">
/// <item>A slot with laser ammunition loads it and, with a target locked, opens fire with it; pressing it again
/// while firing with it ceases fire. Without a target it only loads it.</item>
/// <item>The arrow at the end opens the palette above the bar: a button per category and the category's actions.
/// Actions are dragged from there into any slot; while it is open, slots are dragged onto each other (swapped) or off
/// the bar (emptied). A right press empties a slot too.</item>
/// </list>
/// Each pilot's bar is kept on this computer (<see cref="ClientSettings.QuickBar"/>); a new pilot starts with the
/// ammunition types in the first slots.
/// </summary>
[GlobalClass]
public partial class QuickBar : VBoxContainer
{
    public const int SlotCount = 10;
    private const double RefreshSeconds = 0.1;

    private PlayerHangar _hangar = null!;
    private PlayerCombat _combat = null!;
    private Action<string> _notify = null!;

    private readonly QuickSlot[] _slots = new QuickSlot[SlotCount];
    private readonly List<QuickSlot> _paletteSlots = new();
    private readonly Dictionary<QuickCategory, Button> _categoryButtons = new();
    private PanelContainer _palette = null!;
    private HBoxContainer _paletteItems = null!;
    private Button _toggle = null!;
    private QuickCategory _category = QuickCategory.LaserAmmo;
    private string? _pilot;
    private double _untilRefresh;

    public bool PaletteOpen => _palette.Visible;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore; // as wide as the bar (the scene gives it less), the palette too
        AddThemeConstantOverride("separation", 2);
        Alignment = AlignmentMode.End;

        _palette = Panel();
        _palette.Visible = false;
        var paletteRows = new VBoxContainer();
        paletteRows.AddThemeConstantOverride("separation", 2);
        _palette.AddChild(paletteRows);
        var categories = Row();
        paletteRows.AddChild(categories);
        foreach (var category in QuickAction.Categories)
        {
            var button = new Button
            {
                ToggleMode = true,
                FocusMode = FocusModeEnum.None,
                CustomMinimumSize = new Vector2(WindowBar.ButtonSize, WindowBar.ButtonSize),
                Icon = UiStyle.Icon(QuickAction.CategoryIcon(category)),
                ExpandIcon = true,
                IconAlignment = HorizontalAlignment.Center,
                TooltipText = QuickAction.CategoryName(category),
                MouseDefaultCursorShape = CursorShape.PointingHand,
            };
            button.AddThemeConstantOverride("icon_max_width", 24);
            button.AddThemeColorOverride("icon_pressed_color", UiStyle.Amber);
            button.AddThemeColorOverride("icon_hover_pressed_color", UiStyle.Amber);
            foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
                button.AddThemeStyleboxOverride(state, UiStyle.ButtonBox(state, radius: 0));
            button.Pressed += () => ShowCategory(category);
            categories.AddChild(button);
            _categoryButtons[category] = button;
        }
        _paletteItems = Row();
        paletteRows.AddChild(_paletteItems);
        AddChild(_palette);

        var barPanel = Panel();
        var row = Row();
        barPanel.AddChild(row);
        for (var i = 0; i < SlotCount; i++)
        {
            var slot = QuickSlot.Create(i, KeyText(i));
            slot.Used += OnUsed;
            slot.Cleared += OnCleared;
            slot.Dropped += OnDropped;
            slot.DraggedOff += OnCleared;
            row.AddChild(slot);
            _slots[i] = slot;
        }
        _toggle = new Button
        {
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(20, WindowBar.ButtonSize),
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
        row.AddChild(_toggle);
        AddChild(barPanel);

        ShowCategory(_category);
        Load(QuickAction.DefaultBar(SlotCount));
    }

    public void Setup(PlayerHangar hangar, PlayerCombat combat, Action<string> notify)
    {
        _hangar = hangar;
        _combat = combat;
        _notify = notify;
        NetworkClient.Instance.Joined += OnJoined;
        if (NetworkClient.Instance.Welcome is { } welcome) OnJoined(welcome);
    }

    public override void _ExitTree()
    {
        if (_hangar is not null) NetworkClient.Instance.Joined -= OnJoined;
    }

    /// <summary>Uses slot <paramref name="index"/> (0 is the key 1, 9 the key 0).</summary>
    public void Activate(int index)
    {
        if (index is >= 0 and < SlotCount && _slots[index].Action is { } action) Use(action);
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
        if (slot.Action?.Ammo is not { } type || _hangar.State is not { } state)
        {
            slot.SetState("", false, false);
            return;
        }
        var ammo = AmmoCatalog.Get(type);
        var loaded = state.SelectedAmmo == type;
        slot.SetState(ammo.IsUnlimited ? "∞" : Short(state.AmmoCount(type)), loaded, loaded && _combat.Attacking);
    }

    private void Use(QuickAction action)
    {
        if (action.Ammo is not { } type || _hangar.State is not { } state || _combat.IsDead) return;
        var ammo = AmmoCatalog.Get(type);
        if (!ammo.IsUnlimited && state.AmmoCount(type) == 0)
        {
            _notify($"{ammo.Name} cephanen yok. Üs istasyonundan alabilirsin.");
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
        if (from is >= 0 and < SlotCount) _slots[from].SetAction(target.Action); // swap between slots
        target.SetAction(action);
        _untilRefresh = 0;
        Save();
    }

    private void ShowCategory(QuickCategory category)
    {
        _category = category;
        foreach (var (each, button) in _categoryButtons) button.SetPressedNoSignal(each == category);
        foreach (var slot in _paletteSlots) slot.QueueFree();
        _paletteSlots.Clear();
        foreach (var action in QuickAction.In(category))
        {
            var slot = QuickSlot.Create(-1, "");
            slot.SetAction(action);
            slot.DragEnabled = true;
            slot.Used += OnUsed;
            _paletteItems.AddChild(slot);
            _paletteSlots.Add(slot);
        }
        _untilRefresh = 0;
    }

    private void OnJoined(WelcomePacket welcome)
    {
        if (welcome.PilotName == _pilot) return;
        _pilot = welcome.PilotName;
        Load(ClientSettings.QuickBar(_pilot) ?? QuickAction.DefaultBar(SlotCount));
    }

    private void Load(string[] ids)
    {
        for (var i = 0; i < SlotCount; i++)
            _slots[i].SetAction(i < ids.Length ? QuickAction.Find(ids[i]) : null);
        _untilRefresh = 0;
    }

    private void Save()
    {
        if (_pilot is null) return;
        var ids = new string[SlotCount];
        for (var i = 0; i < SlotCount; i++) ids[i] = _slots[i].Action?.Id ?? "";
        ClientSettings.SetQuickBar(_pilot, ids);
    }

    /// <summary>The key of slot <paramref name="index"/>: 1-9, then 0.</summary>
    private static string KeyText(int index) => ((index + 1) % 10).ToString();

    /// <summary>A count that fits in the corner of a slot (12.500, 125k, 1,2M).</summary>
    private static string Short(int count) => count switch
    {
        >= 1_000_000 => $"{count / 1_000_000f:0.#}M",
        >= 100_000 => $"{count / 1000}k",
        _ => count.ToString("N0"),
    };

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

    private static HBoxContainer Row()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 0);
        return row;
    }
}
