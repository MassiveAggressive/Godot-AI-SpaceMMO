using Godot;

namespace SpaceMMO.Client.Settings;

/// <summary>
/// The player's local preferences, kept in <c>user://settings.cfg</c>: the window (full screen or its size), the
/// picture quality, V-Sync and the frame limit, the interface's scale, the sound volumes, the keyboard shortcuts, the
/// HUD windows (which are open, where they were dragged) and each pilot's quick bar. Every change is saved at once.
/// </summary>
public static class ClientSettings
{
    private const string FilePath = "user://settings.cfg";
    private static readonly ConfigFile File = LoadFile();

    public static bool Fullscreen
    {
        get => Get("display", "fullscreen", false);
        set => Set("display", "fullscreen", value);
    }

    /// <summary>The window size chosen in the settings, or null if the player never chose one.</summary>
    public static Vector2I? WindowSize
    {
        get => File.HasSectionKey("display", "window_size") ? File.GetValue("display", "window_size").AsVector2I() : null;
        set
        {
            if (value is { } size) Set("display", "window_size", size);
            else if (File.HasSectionKey("display", "window_size")) File.EraseSectionKey("display", "window_size");
            Save();
        }
    }

    /// <summary>
    /// Anti-aliasing of the 3D view (MSAA): 0 off, 1 2x, 2 4x, 3 8x (<see cref="Viewport.Msaa"/>). Null: the
    /// project's default (4x).
    /// </summary>
    public static int? Msaa
    {
        get => File.HasSectionKey("display", "msaa") ? File.GetValue("display", "msaa").AsInt32() : null;
        set
        {
            if (value is { } msaa) Set("display", "msaa", msaa);
        }
    }

    /// <summary>3D render scale in percent (100 = window resolution; above it supersamples). Null: 100.</summary>
    public static int? RenderScalePercent
    {
        get => File.HasSectionKey("display", "render_scale") ? File.GetValue("display", "render_scale").AsInt32() : null;
        set
        {
            if (value is { } percent) Set("display", "render_scale", percent);
        }
    }

    /// <summary>V-Sync on or off; null: the project's default (on).</summary>
    public static bool? VSync
    {
        get => File.HasSectionKey("display", "vsync") ? File.GetValue("display", "vsync").AsBool() : null;
        set
        {
            if (value is { } on) Set("display", "vsync", on);
        }
    }

    /// <summary>Frames per second at most (0 = no limit); null: never chosen (the command line's or none).</summary>
    public static int? MaxFps
    {
        get => File.HasSectionKey("display", "max_fps") ? File.GetValue("display", "max_fps").AsInt32() : null;
        set
        {
            if (value is { } fps) Set("display", "max_fps", fps);
        }
    }

    /// <summary>Whether the frame counter shows in the bottom right corner.</summary>
    public static bool ShowFps
    {
        get => Get("interface", "show_fps", false);
        set => Set("interface", "show_fps", value);
    }

    /// <summary>The interface's size in percent of the default; null: 100.</summary>
    public static int? UiScalePercent
    {
        get => File.HasSectionKey("interface", "scale") ? File.GetValue("interface", "scale").AsInt32() : null;
        set
        {
            if (value is { } percent) Set("interface", "scale", percent);
        }
    }

    /// <summary>The volume of the audio bus <paramref name="bus"/>, 0..1 (1 if never set).</summary>
    public static float Volume(string bus) => (float)File.GetValue("audio", bus, 1.0).AsDouble();

    public static void SetVolume(string bus, float volume) => Set("audio", bus, volume);

    public static bool Muted
    {
        get => Get("audio", "muted", false);
        set => Set("audio", "muted", value);
    }

    /// <summary>The key (a <see cref="Key"/> value) the player gave the shortcut <paramref name="action"/>, or null.</summary>
    public static long? KeyBinding(string action) =>
        File.HasSectionKey("keys", action) ? File.GetValue("keys", action).AsInt64() : null;

    public static void SetKeyBinding(string action, long key) => Set("keys", action, key);

    /// <summary>Forgets every changed shortcut: all keys are the defaults again.</summary>
    public static void ClearKeyBindings()
    {
        if (File.HasSection("keys")) File.EraseSection("keys");
        Save();
    }

    /// <summary>Whether the HUD window <paramref name="name"/> was left open (for windows that remember it).</summary>
    public static bool WindowOpen(string name, bool fallback) => Get("windows", $"{name}_open", fallback);

    public static void SetWindowOpen(string name, bool open) => Set("windows", $"{name}_open", open);

    /// <summary>Where the player dragged the HUD window <paramref name="name"/>, or null if never.</summary>
    public static Vector2? WindowPosition(string name) =>
        File.HasSectionKey("windows", $"{name}_position") ? File.GetValue("windows", $"{name}_position").AsVector2() : null;

    /// <summary>The size the player gave the resizable HUD window <paramref name="name"/>, or null if never.</summary>
    public static Vector2? PanelSize(string name) =>
        File.HasSectionKey("windows", $"{name}_size") ? File.GetValue("windows", $"{name}_size").AsVector2() : null;

    /// <summary>How big the screen (the room for windows) was when the place was kept, or null for places kept before that was.</summary>
    public static Vector2? WindowArea(string name) =>
        File.HasSectionKey("windows", $"{name}_area") ? File.GetValue("windows", $"{name}_area").AsVector2() : null;

    /// <summary>Keeps where the player put a HUD window, how big it is and how big the screen was.</summary>
    public static void SetWindowPlace(string name, Rect2 place, Vector2 area)
    {
        File.SetValue("windows", $"{name}_position", place.Position);
        File.SetValue("windows", $"{name}_size", place.Size);
        Set("windows", $"{name}_area", area);
    }

    /// <summary>The window is back at its first place and size.</summary>
    public static void ForgetWindowPlace(string name)
    {
        foreach (var key in new[] { "position", "size", "area" })
            if (File.HasSectionKey("windows", $"{name}_{key}")) File.EraseSectionKey("windows", $"{name}_{key}");
        Save();
    }

    /// <summary>A way the player set a HUD window: "pinned", "light" (see-through), "collapsed".</summary>
    public static bool WindowFlag(string name, string flag) => Get("windows", $"{name}_{flag}", false);

    public static void SetWindowFlag(string name, string flag, bool on)
    {
        if (WindowFlag(name, flag) != on) Set("windows", $"{name}_{flag}", on);
    }

    /// <summary>The HUD windows that share a place as tabs: one text for each place, the names in tab order with "|" between.</summary>
    public static string[] WindowStacks
    {
        get => File.GetValue("windows", "stacks", System.Array.Empty<string>()).AsStringArray();
        set => Set("windows", "stacks", value);
    }

    public static event System.Action? WindowOpacityChanged;

    /// <summary>How solid the HUD windows' backgrounds are, in percent of their usual.</summary>
    public static int WindowOpacityPercent
    {
        get => File.GetValue("interface", "window_opacity", 100).AsInt32();
        set
        {
            Set("interface", "window_opacity", value);
            WindowOpacityChanged?.Invoke();
        }
    }

    /// <summary>The window bar's icons in the player's order (window names), empty if never changed.</summary>
    public static string[] BarOrder
    {
        get => File.GetValue("windows", "bar_order", System.Array.Empty<string>()).AsStringArray();
        set => Set("windows", "bar_order", value);
    }

    /// <summary>The windows whose icons the player took off the window bar.</summary>
    public static string[] BarHidden
    {
        get => File.GetValue("windows", "bar_hidden", System.Array.Empty<string>()).AsStringArray();
        set => Set("windows", "bar_hidden", value);
    }

    /// <summary>The quick bar of pilot <paramref name="pilot"/>: an action id per slot ("" when empty), or null if never set.</summary>
    public static string[]? QuickBar(string pilot) =>
        File.HasSectionKey("quickbar", pilot) ? File.GetValue("quickbar", pilot).AsStringArray() : null;

    public static void SetQuickBar(string pilot, string[] slots) => Set("quickbar", pilot, slots);

    /// <summary>
    /// The quick purchases pilot <paramref name="pilot"/> added from the shop (quick bar action ids), shown in the
    /// palette's quick buy tab; empty if none.
    /// </summary>
    public static string[] QuickBuys(string pilot) =>
        File.HasSectionKey("quickbuy", pilot) ? File.GetValue("quickbuy", pilot).AsStringArray() : [];

    public static void SetQuickBuys(string pilot, string[] ids) => Set("quickbuy", pilot, ids);

    /// <summary>
    /// The weapons in the quick bar's slots while <paramref name="pilot"/> flies ship <paramref name="ship"/>
    /// (<see cref="UI.WeaponLayout"/>); empty if none were saved.
    /// </summary>
    public static string[] WeaponSlots(string pilot, int ship) =>
        File.HasSectionKey("weaponslots", $"{pilot}/{ship}") ? File.GetValue("weaponslots", $"{pilot}/{ship}").AsStringArray() : [];

    public static void SetWeaponSlots(string pilot, int ship, string[] slots) => Set("weaponslots", $"{pilot}/{ship}", slots);

    private static bool Get(string section, string key, bool fallback) =>
        File.GetValue(section, key, fallback).AsBool();

    private static void Set(string section, string key, Variant value)
    {
        File.SetValue(section, key, value);
        Save();
    }

    private static void Save()
    {
        var error = File.Save(FilePath);
        if (error != Error.Ok) GD.PushWarning($"[ClientSettings] Could not save {FilePath}: {error}");
    }

    private static ConfigFile LoadFile()
    {
        var file = new ConfigFile();
        if (FileAccess.FileExists(FilePath) && file.Load(FilePath) != Error.Ok)
            GD.PushWarning($"[ClientSettings] Could not read {FilePath}, using defaults.");
        return file;
    }
}
