using Godot;

namespace SpaceMMO.Client.Settings;

/// <summary>
/// The player's local preferences, kept in <c>user://settings.cfg</c>: the window (full screen or its size), the
/// picture quality, the HUD windows (which are open, where they were dragged) and each pilot's quick bar. Every
/// change is saved at once.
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

    /// <summary>Whether the HUD window <paramref name="name"/> was left open (for windows that remember it).</summary>
    public static bool WindowOpen(string name, bool fallback) => Get("windows", $"{name}_open", fallback);

    public static void SetWindowOpen(string name, bool open) => Set("windows", $"{name}_open", open);

    /// <summary>Where the player dragged the HUD window <paramref name="name"/>, or null if never.</summary>
    public static Vector2? WindowPosition(string name) =>
        File.HasSectionKey("windows", $"{name}_position") ? File.GetValue("windows", $"{name}_position").AsVector2() : null;

    public static void SetWindowPosition(string name, Vector2 position) => Set("windows", $"{name}_position", position);

    /// <summary>The size the player gave the resizable HUD window <paramref name="name"/>, or null if never.</summary>
    public static Vector2? PanelSize(string name) =>
        File.HasSectionKey("windows", $"{name}_size") ? File.GetValue("windows", $"{name}_size").AsVector2() : null;

    public static void SetPanelSize(string name, Vector2 size) => Set("windows", $"{name}_size", size);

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
