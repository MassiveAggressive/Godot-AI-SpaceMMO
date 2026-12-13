using Godot;

namespace SpaceMMO.Client.Settings;

/// <summary>
/// The player's local preferences, kept in <c>user://settings.cfg</c>: the window (full screen or its size) and
/// which HUD panels are shown. Every change is saved at once.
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

    public static bool MinimapShown
    {
        get => Get("hud", "minimap", true);
        set => Set("hud", "minimap", value);
    }

    public static bool ChatShown
    {
        get => Get("hud", "chat", true);
        set => Set("hud", "chat", value);
    }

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
