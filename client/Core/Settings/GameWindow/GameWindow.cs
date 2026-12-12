using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SpaceMMO.Client.Settings;

/// <summary>
/// The game window: full screen (borderless, at the screen's own resolution) or a window of a chosen size. The
/// 3D view renders at the window's real resolution; the HUD scales with the window height (stretch mode
/// <c>canvas_items</c>, base 1280x720), so it keeps its look at any size.
/// The choice is saved in <see cref="ClientSettings"/> and applied at start, except when the command line sets the
/// window itself (<c>--resolution</c>, <c>--fullscreen</c>, a movie, headless), when the game runs inside the
/// editor, or with <c>--default-window</c> (the dev panel's extra player windows). Then changes are not saved
/// either, so test windows never overwrite the player's choice.
/// </summary>
public static class GameWindow
{
    public static readonly Vector2I DefaultSize = new(1280, 720);

    private static readonly Vector2I[] StandardSizes =
    {
        new(1280, 720), new(1366, 768), new(1600, 900), new(1920, 1080), new(2560, 1440), new(3200, 1800),
        new(3840, 2160),
    };

    private static readonly string[] WindowFlags =
        { "--resolution", "--fullscreen", "-f", "--windowed", "-w", "--maximized", "-m", "--write-movie", "--headless" };

    /// <summary>False when the command line, the editor or a test sets the window (see the class summary).</summary>
    public static bool UsesSavedSettings { get; } = ComputeUsesSavedSettings();

    /// <summary>True when the game runs inside the editor's game view, which may ignore size and full screen.</summary>
    public static bool IsEmbeddedInEditor => Engine.IsEmbeddedInEditor();

    public static bool IsFullscreen =>
        DisplayServer.WindowGetMode() is DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen;

    public static Vector2I Size => DisplayServer.WindowGetSize();

    /// <summary>
    /// Puts the window the way the player left it last time. Before the player chose anything, the window takes the
    /// largest standard size that fits the screen (1280x720 would look small on most screens).
    /// </summary>
    public static void ApplySaved()
    {
        if (!UsesSavedSettings)
        {
            GD.Print($"[GameWindow] Window set by {(IsEmbeddedInEditor ? "the editor (embedded)" : "the command line")}: {Size.X}x{Size.Y}.");
            return;
        }
        if (ClientSettings.Fullscreen) DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
        else ResizeAndCenter(ClientSettings.WindowSize ?? LargestFittingSize());
        GD.Print($"[GameWindow] {(IsFullscreen ? "Full screen" : "Window")} {Size.X}x{Size.Y} "
            + $"(screen {DisplayServer.ScreenGetSize(DisplayServer.WindowGetCurrentScreen()).X}x{DisplayServer.ScreenGetSize(DisplayServer.WindowGetCurrentScreen()).Y}).");
    }

    private static Vector2I LargestFittingSize()
    {
        var usable = UsableScreenSize();
        var fitting = StandardSizes.Where(s => s.X <= usable.X && s.Y <= usable.Y).ToList();
        return fitting.Count > 0 ? fitting[^1] : DefaultSize;
    }

    public static void ToggleFullscreen() => SetFullscreen(!IsFullscreen);

    public static void SetFullscreen(bool fullscreen)
    {
        if (fullscreen == IsFullscreen) return;
        if (fullscreen)
            DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
        else
        {
            DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
            ResizeAndCenter(ClientSettings.WindowSize ?? LargestFittingSize());
        }
        if (UsesSavedSettings) ClientSettings.Fullscreen = fullscreen;
    }

    /// <summary>Leaves full screen if needed and sizes the window (never larger than the screen's free area).</summary>
    public static void SetWindowSize(Vector2I size)
    {
        if (IsFullscreen) DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
        ResizeAndCenter(size);
        if (!UsesSavedSettings) return;
        ClientSettings.Fullscreen = false;
        ClientSettings.WindowSize = size;
    }

    /// <summary>The window sizes that fit on the current screen, plus the current size, smallest first.</summary>
    public static IReadOnlyList<Vector2I> SizeChoices()
    {
        var usable = UsableScreenSize();
        var sizes = StandardSizes.Where(s => s.X <= usable.X && s.Y <= usable.Y).ToList();
        if (sizes.Count == 0) sizes.Add(StandardSizes[0]);
        if (!IsFullscreen && !sizes.Contains(Size)) sizes.Add(Size);
        return sizes.OrderBy(s => s.X * s.Y).ThenBy(s => s.X).ToList();
    }

    private static void ResizeAndCenter(Vector2I size)
    {
        var usable = DisplayServer.ScreenGetUsableRect(DisplayServer.WindowGetCurrentScreen());
        // Sizes and positions are the client area's; leave room for the title bar and borders.
        var room = UsableScreenSize();
        var frame = usable.Size - room;
        size = new Vector2I(Mathf.Min(size.X, room.X), Mathf.Min(size.Y, room.Y));
        DisplayServer.WindowSetSize(size);
        var position = usable.Position + (room - size) / 2 + new Vector2I(frame.X / 2, frame.Y - frame.X / 2);
        DisplayServer.WindowSetPosition(position);
    }

    /// <summary>The largest client area a window can have on the current screen (without taskbar and frame).</summary>
    private static Vector2I UsableScreenSize()
    {
        var frame = DisplayServer.WindowGetSizeWithDecorations() - DisplayServer.WindowGetSize();
        return DisplayServer.ScreenGetUsableRect(DisplayServer.WindowGetCurrentScreen()).Size
            - new Vector2I(Mathf.Max(frame.X, 0), Mathf.Max(frame.Y, 0));
    }

    private static bool ComputeUsesSavedSettings()
    {
        if (DisplayServer.GetName() == "headless" || Engine.IsEmbeddedInEditor()) return false;
        var args = OS.GetCmdlineArgs();
        if (args.Any(a => WindowFlags.Any(f => a == f || a.StartsWith(f + "=")))) return false;
        return !OS.GetCmdlineUserArgs().Contains("--default-window");
    }
}
