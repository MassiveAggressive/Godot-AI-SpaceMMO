using System;
using System.Collections.Generic;
using Godot;

namespace SpaceMMO.Client.Settings;

/// <summary>
/// The keyboard shortcuts the player can change in the settings (Kısayollar). Each action has a default key; a
/// changed one is kept in <see cref="ClientSettings"/>. A key does one thing: giving it to an action hands the
/// action's old key to the one that had it. Some keys stay fixed (<see cref="Fixed"/>) and cannot be taken.
/// </summary>
public static class KeyBindings
{
    /// <summary>A key was changed (or all were reset): windows and the quick bar update their key texts.</summary>
    public static event Action? Changed;

    public static readonly IReadOnlyList<KeyAction> All = Enum.GetValues<KeyAction>();

    private static readonly Dictionary<KeyAction, Key> Defaults = new()
    {
        [KeyAction.Hangar] = Key.H,
        [KeyAction.Equipment] = Key.E,
        [KeyAction.Inventory] = Key.R,
        [KeyAction.Shop] = Key.B,
        [KeyAction.Materials] = Key.K,
        [KeyAction.Boosts] = Key.T,
        [KeyAction.Social] = Key.O,
        [KeyAction.Map] = Key.M,
        [KeyAction.StarSystem] = Key.Y,
        [KeyAction.ShipStats] = Key.G,
        [KeyAction.PilotStats] = Key.I,
        [KeyAction.LogBook] = Key.N,
        [KeyAction.Quests] = Key.Q,
        [KeyAction.Skills] = Key.V,
        [KeyAction.Industry] = Key.U,
        [KeyAction.PetWindow] = Key.L,
        [KeyAction.PetLaunch] = Key.P,
        [KeyAction.Jump] = Key.J,
        [KeyAction.Settings] = Key.F12, // F1-F10 are the second quick bar's
        [KeyAction.Fullscreen] = Key.F11,
        [KeyAction.Slot1] = Key.Key1,
        [KeyAction.Slot2] = Key.Key2,
        [KeyAction.Slot3] = Key.Key3,
        [KeyAction.Slot4] = Key.Key4,
        [KeyAction.Slot5] = Key.Key5,
        [KeyAction.Slot6] = Key.Key6,
        [KeyAction.Slot7] = Key.Key7,
        [KeyAction.Slot8] = Key.Key8,
        [KeyAction.Slot9] = Key.Key9,
        [KeyAction.Slot10] = Key.Key0,
        [KeyAction.Slot11] = Key.F1,
        [KeyAction.Slot12] = Key.F2,
        [KeyAction.Slot13] = Key.F3,
        [KeyAction.Slot14] = Key.F4,
        [KeyAction.Slot15] = Key.F5,
        [KeyAction.Slot16] = Key.F6,
        [KeyAction.Slot17] = Key.F7,
        [KeyAction.Slot18] = Key.F8,
        [KeyAction.Slot19] = Key.F9,
        [KeyAction.Slot20] = Key.F10,
    };

    /// <summary>Keys that keep their job: shown in the list, never given to an action.</summary>
    public static readonly IReadOnlyList<(string Key, string Does)> Fixed =
    [
        ("Ctrl", "Lazer ateşini aç / kes (tek başına basılıp bırakılınca)"),
        ("Enter", "Sohbet"),
        ("Ctrl+W", "Etkin pencereyi kapat (Ctrl+Shift+W: hepsini)"),
        ("Esc", "Warp hazırlığından vazgeç, yoksa hedefi bırak"),
    ];

    /// <summary>The key the player gave the action, else its default, unless another action was given that one.</summary>
    public static Key Get(KeyAction action)
    {
        if (ClientSettings.KeyBinding(action.ToString()) is { } saved) return (Key)saved;
        var key = Defaults[action];
        foreach (var other in All)
            if (ClientSettings.KeyBinding(other.ToString()) == (long)key) return Key.None;
        return key;
    }

    /// <summary>The action <paramref name="key"/> does, if any.</summary>
    public static KeyAction? ActionFor(Key key)
    {
        if (key == Key.None) return null;
        foreach (var action in All)
            if (Get(action) == key) return action;
        return null;
    }

    /// <summary>Whether <paramref name="key"/> can be given to an action (not a fixed key, not a modifier).</summary>
    public static bool CanUse(Key key) =>
        key is not (Key.None or Key.Ctrl or Key.Shift or Key.Alt or Key.Meta or Key.Enter or Key.KpEnter
            or Key.Escape or Key.Capslock or Key.Tab);

    /// <summary>Gives <paramref name="key"/> to <paramref name="action"/>; the action that had it gets the old key.</summary>
    public static void Set(KeyAction action, Key key)
    {
        if (!CanUse(key)) return;
        var old = Get(action);
        if (old == key) return;
        if (ActionFor(key) is { } other) ClientSettings.SetKeyBinding(other.ToString(), (long)old);
        ClientSettings.SetKeyBinding(action.ToString(), (long)key);
        Changed?.Invoke();
    }

    public static void ResetAll()
    {
        ClientSettings.ClearKeyBindings();
        Changed?.Invoke();
    }

    /// <summary>The key of <paramref name="action"/> as shown ("H", "F10").</summary>
    public static string Label(KeyAction action) => KeyLabel(Get(action));

    public static string KeyLabel(Key key) => key == Key.None ? "-" : OS.GetKeycodeString(key);

    /// <summary>The quick bar slot an action uses (0-9 the first bar, 10-19 the second), or -1.</summary>
    public static int SlotOf(KeyAction action) =>
        action is >= KeyAction.Slot1 and <= KeyAction.Slot20 ? action - KeyAction.Slot1 : -1;

    public static KeyAction SlotAction(int slot) => KeyAction.Slot1 + slot;

    public static string Name(KeyAction action) => action switch
    {
        KeyAction.Hangar => "Hangar",
        KeyAction.Equipment => "Ekipman",
        KeyAction.Inventory => "Envanter",
        KeyAction.Shop => "Mağaza",
        KeyAction.Materials => "Hammaddeler",
        KeyAction.Boosts => "Güçlendirme",
        KeyAction.Social => "Sosyal",
        KeyAction.Map => "Harita",
        KeyAction.StarSystem => "Yıldız Sistemi",
        KeyAction.ShipStats => "Gemi",
        KeyAction.PilotStats => "Pilot",
        KeyAction.LogBook => "Seyir Defteri",
        KeyAction.Quests => "Görevler",
        KeyAction.Skills => "Yetenekler",
        KeyAction.Industry => "Üretim",
        KeyAction.PetWindow => "Pet penceresi",
        KeyAction.PetLaunch => "Peti çıkar / geri çağır",
        KeyAction.Jump => "Warp / portal",
        KeyAction.Settings => "Ayarlar",
        KeyAction.Fullscreen => "Tam ekran",
        _ when SlotOf(action) >= 10 => $"Hızlı erişim 2 · {SlotOf(action) - 9}",
        _ => $"Hızlı erişim {SlotOf(action) + 1}",
    };
}
