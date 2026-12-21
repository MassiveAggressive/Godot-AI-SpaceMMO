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
/// either, so test windows never overwrite the player's choice. With <c>--background</c> (debug builds, test runs) the
/// window is kept off every screen and never takes the focus, so a test does not cover or interrupt the user's work.
/// </summary>
public static class GameWindow
{
    public static readonly Vector2I DefaultSize = new(1280, 720);

    private static readonly Vector2I[] StandardSizes =
    {
        new(1280, 720), new(1366, 768), new(1600, 900), new(1920, 1080), new(2560, 1440), new(3200, 1800),
        new(3840, 2160),
    };

    /// <summary>False when the command line, the editor or a test sets the window (see the class summary).</summary>
    public static bool UsesSavedSettings { get; } = ComputeUsesSavedSettings();

    /// <summary>True when the game runs inside the editor's game view, which may ignore size and full screen.</summary>
    public static bool IsEmbeddedInEditor => Engine.IsEmbeddedInEditor();

    public static bool IsFullscreen =>
        DisplayServer.WindowGetMode() is DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen;

    public static Vector2I Size => DisplayServer.WindowGetSize();

    /// <summary>A test run kept off the screens, without the focus (<c>--background</c>, debug builds only).</summary>
    public static bool InBackground { get; } =
        OS.IsDebugBuild() && OS.GetCmdlineUserArgs().Contains("--background");

    /// <summary>
    /// Puts the window the way the player left it last time. Before the player chose anything, the window takes the
    /// largest standard size that fits the screen (1280x720 would look small on most screens).
    /// </summary>
    public static void ApplySaved()
    {
        if (InBackground) MoveOffScreens();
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

    /// <summary>
    /// Puts the window past the right edge of every screen and stops it taking the focus. It still renders (screenshots
    /// and movies work); start it with Godot's <c>--position</c> far away too, so it does not show for a moment.
    /// </summary>
    private static void MoveOffScreens()
    {
        DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true);
        var right = 0;
        for (var screen = 0; screen < DisplayServer.GetScreenCount(); screen++)
        {
            var rect = DisplayServer.ScreenGetUsableRect(screen);
            right = Mathf.Max(right, rect.Position.X + rect.Size.X);
        }
        DisplayServer.WindowSetPosition(new Vector2I(right + 200, 0));
        GD.Print($"[GameWindow] Kept off the screens at {DisplayServer.WindowGetPosition()}.");
    }

    private static Vector2I LargestFittingSize()
    {
        var usable = UsableScreenSize();
        var fitting = StandardSizes.Where(s => s.X <= usable.X && s.Y <= usable.Y).ToList();
        return fitting.Count > 0 ? fitting[^1] : DefaultSize;
    }

    /// <summary>Anti-aliasing of the 3D view (MSAA), as <see cref="Viewport.Msaa"/>.</summary>
    public static Viewport.Msaa Msaa
    {
        get => ((SceneTree)Engine.GetMainLoop()).Root.Msaa3D;
        set
        {
            ((SceneTree)Engine.GetMainLoop()).Root.Msaa3D = value;
            ClientSettings.Msaa = (int)value; // a quality choice, not a window one: saved even for test windows
        }
    }

    /// <summary>The render scale choices, in percent: above 100 the 3D view is drawn larger and scaled down
    /// (supersampling: finer detail and smoother edges, at a cost).</summary>
    public static readonly int[] RenderScaleChoices = { 100, 150, 200 };

    /// <summary>3D render scale in percent of the window's resolution.</summary>
    public static int RenderScalePercent
    {
        get => Mathf.RoundToInt(((SceneTree)Engine.GetMainLoop()).Root.Scaling3DScale * 100f);
        set
        {
            ((SceneTree)Engine.GetMainLoop()).Root.Scaling3DScale = value / 100f;
            ClientSettings.RenderScalePercent = value;
        }
    }

    public static bool VSync
    {
        get => DisplayServer.WindowGetVsyncMode() != DisplayServer.VSyncMode.Disabled;
        set
        {
            DisplayServer.WindowSetVsyncMode(value ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
            ClientSettings.VSync = value;
        }
    }

    /// <summary>The frame limit choices (0 = none).</summary>
    public static readonly int[] MaxFpsChoices = { 0, 30, 60, 120, 144, 165, 240 };

    public static int MaxFps
    {
        get => Engine.MaxFps;
        set
        {
            Engine.MaxFps = value;
            ClientSettings.MaxFps = value;
        }
    }

    /// <summary>The interface size choices, in percent (the window's size scales it too).</summary>
    public static readonly int[] UiScaleChoices = { 80, 90, 100, 110, 125, 150 };

    public static int UiScalePercent
    {
        get => Mathf.RoundToInt(((SceneTree)Engine.GetMainLoop()).Root.ContentScaleFactor * 100f);
        set
        {
            ((SceneTree)Engine.GetMainLoop()).Root.ContentScaleFactor = value / 100f;
            ClientSettings.UiScalePercent = value;
        }
    }

    /// <summary>
    /// Applies the saved anti-aliasing, render scale, V-Sync, frame limit and interface scale (the project's or
    /// the command line's otherwise).
    /// </summary>
    public static void ApplySavedQuality()
    {
        var root = ((SceneTree)Engine.GetMainLoop()).Root;
        if (ClientSettings.Msaa is { } msaa && msaa is >= 0 and <= 3) root.Msaa3D = (Viewport.Msaa)msaa;
        if (ClientSettings.RenderScalePercent is { } percent && RenderScaleChoices.Contains(percent))
            root.Scaling3DScale = percent / 100f;
        if (ClientSettings.UiScalePercent is { } scale && UiScaleChoices.Contains(scale)) root.ContentScaleFactor = scale / 100f;
        if (!UsesSavedSettings) return; // tests set the frame rate themselves (--max-fps, Movie Maker)
        if (ClientSettings.VSync is { } vsync)
            DisplayServer.WindowSetVsyncMode(vsync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        if (ClientSettings.MaxFps is { } fps && fps >= 0) Engine.MaxFps = fps;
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

    /// <summary>
    /// Godot takes its own options (<c>--resolution</c>, <c>--fullscreen</c>, ...) out of
    /// <see cref="OS.GetCmdlineArgs"/>, so a window set on the command line is recognised by its start: not the
    /// project's size, or not windowed. Read before <see cref="ApplySaved"/> changes anything.
    /// </summary>
    private static bool ComputeUsesSavedSettings()
    {
        if (DisplayServer.GetName() == "headless" || Engine.IsEmbeddedInEditor() || OS.HasFeature("movie")) return false;
        var args = OS.GetCmdlineUserArgs();
        if (args.Contains("--default-window") || args.Contains("--background")) return false;
        var projectSize = new Vector2I(
            ProjectSettings.GetSetting("display/window/size/viewport_width").AsInt32(),
            ProjectSettings.GetSetting("display/window/size/viewport_height").AsInt32());
        return DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Windowed && DisplayServer.WindowGetSize() == projectSize;
    }
}
