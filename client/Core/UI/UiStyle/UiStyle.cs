using System.Collections.Generic;
using Godot;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The look of the game's interface in one place: colors, the frames of windows and panels, the theme every HUD and
/// login control inherits (buttons, tabs, fields, foldable sections, scroll bars) and the icons in
/// <c>Assets/Icons/&lt;Name&gt;/&lt;Name&gt;.svg</c>. Plain and quiet: flat, near-black neutral panels, thin grey lines only where
/// something ends, light grey text; amber marks what is selected or active, and nothing else is colored but the icons.
/// </summary>
public static class UiStyle
{
    public static readonly Color Text = new(0.84f, 0.84f, 0.84f);
    public static readonly Color TextDim = new(0.56f, 0.57f, 0.58f);
    public static readonly Color Heading = new(0.95f, 0.95f, 0.95f);
    public static readonly Color Accent = new(0.68f, 0.74f, 0.79f);
    public static readonly Color Amber = new(0.95f, 0.77f, 0.4f);
    public static readonly Color Good = new(0.55f, 0.83f, 0.55f);
    public static readonly Color Bad = new(0.94f, 0.47f, 0.42f);

    public static readonly Color WindowBack = new(0.066f, 0.067f, 0.07f);
    public static readonly Color Edge = new(0.36f, 0.37f, 0.38f);
    public static readonly Color TitleBack = new(0.1f, 0.101f, 0.105f);
    public static readonly Color Inset = new(0.035f, 0.036f, 0.038f);
    /// <summary>The back of a square that holds something (an item, an action), and of an empty one.</summary>
    public static readonly Color Cell = new(0.13f, 0.132f, 0.137f, 0.95f);
    public static readonly Color CellEmpty = new(0.05f, 0.051f, 0.054f, 0.8f);
    /// <summary>The edge of such a square while nothing is going on with it.</summary>
    public static readonly Color CellEdge = new(0.36f, 0.37f, 0.38f, 0.45f);

    private static readonly Dictionary<string, Texture2D?> Icons = new();

    /// <summary><c>Assets/Icons/&lt;name&gt;/&lt;name&gt;.svg</c> (white, tint it with <c>Modulate</c>), or null if missing.</summary>
    public static Texture2D? Icon(string name)
    {
        if (name.Length == 0) return null;
        if (Icons.TryGetValue(name, out var cached)) return cached;
        var path = $"res://Assets/Icons/{name}/{name}.svg";
        var icon = ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
        if (icon is null) GD.PushWarning($"[UiStyle] Missing icon {path}");
        Icons[name] = icon;
        return icon;
    }

    /// <summary>Icon of an item's kind.</summary>
    public static Texture2D? ItemIcon(ItemCategory category) => Icon(IconName(category));

    public static string IconName(ItemCategory category) => category switch
    {
        ItemCategory.Laser => "Laser",
        ItemCategory.MiningLaser => "MiningLaser",
        ItemCategory.CrystalCutter => "CrystalCutter",
        _ => "RocketLauncher",
    };

    /// <summary>Tint of an item by its tier (the digit in its name: gray-blue, green, blue, violet, red); amber for Eter.</summary>
    public static Color TierColor(ItemType type)
    {
        var item = ItemCatalog.Get(type);
        if (item.Currency == Currency.Eter) return new Color(1f, 0.78f, 0.35f);
        var name = item.Name;
        var dash = name.IndexOf('-');
        var tier = dash >= 0 && dash + 1 < name.Length ? name[dash + 1] - '0' : 1;
        return tier switch
        {
            >= 5 => new Color(1f, 0.5f, 0.45f),
            4 => new Color(0.8f, 0.6f, 1f),
            3 => new Color(0.4f, 0.75f, 1f),
            2 => new Color(0.5f, 1f, 0.6f),
            _ => new Color(0.7f, 0.85f, 1f),
        };
    }

    public static StyleBoxFlat Box(Color back, Color? border = null, int borderWidth = 1, int radius = 2,
        float marginX = 0, float marginY = 0)
    {
        var box = new StyleBoxFlat
        {
            BgColor = back,
            BorderColor = border ?? Colors.Transparent,
            ContentMarginLeft = marginX,
            ContentMarginRight = marginX,
            ContentMarginTop = marginY,
            ContentMarginBottom = marginY,
        };
        if (border is not null) box.SetBorderWidthAll(borderWidth);
        box.SetCornerRadiusAll(radius);
        return box;
    }

    /// <summary>A window's outer frame (its title bar and body sit inside without margins).</summary>
    public static StyleBoxFlat WindowFrame(float alpha) => Box(WindowBack with { A = alpha }, Edge with { A = 0.7f });

    /// <summary>The always-on HUD panels (pilot, hull and shield, target).</summary>
    public static StyleBoxFlat HudPanel() => Box(WindowBack with { A = 0.78f }, Edge with { A = 0.45f }, marginX: 10, marginY: 8);

    public static StyleBoxFlat TitleBar(float alpha) =>
        new()
        {
            BgColor = TitleBack with { A = alpha },
            CornerRadiusTopLeft = 2,
            CornerRadiusTopRight = 2,
            ContentMarginLeft = 8,
            ContentMarginRight = 4,
            ContentMarginTop = 1,
            ContentMarginBottom = 1,
        };

    /// <summary>A sunken area inside a window (lists, grids, details): only a shade darker, without a frame.</summary>
    public static StyleBoxFlat InsetBox(float margin = 6) => Box(Inset with { A = 0.6f }, marginX: margin, marginY: margin);

    /// <summary>A button's frame in one of its states (normal, hover, pressed, hover_pressed, disabled).</summary>
    public static StyleBoxFlat ButtonBox(string state, int radius = 2) => state switch
    {
        "hover" => Box(Grey(0.22f), Grey(0.5f), radius: radius, marginX: 10, marginY: 4),
        "pressed" or "hover_pressed" => Box(Grey(0.27f), Grey(0.62f), radius: radius, marginX: 10, marginY: 4),
        "disabled" => Box(Grey(0.09f), Grey(0.17f), radius: radius, marginX: 10, marginY: 4),
        _ => Box(Grey(0.15f), Grey(0.27f), radius: radius, marginX: 10, marginY: 4),
    };

    /// <summary>A neutral grey, a touch cold.</summary>
    private static Color Grey(float value) => new(value, value * 1.01f, value * 1.03f);

    /// <summary>The theme of the HUD and the login screen; their controls inherit it.</summary>
    public static Theme CreateTheme()
    {
        var theme = new Theme();

        theme.SetColor("font_color", "Label", Text);

        var buttonNormal = ButtonBox("normal");
        var buttonHover = ButtonBox("hover");
        var buttonPressed = ButtonBox("pressed");
        var buttonDisabled = ButtonBox("disabled");
        foreach (var type in new[] { "Button", "OptionButton" })
        {
            theme.SetStylebox("normal", type, buttonNormal);
            theme.SetStylebox("hover", type, buttonHover);
            theme.SetStylebox("pressed", type, buttonPressed);
            theme.SetStylebox("hover_pressed", type, buttonPressed);
            theme.SetStylebox("disabled", type, buttonDisabled);
            theme.SetStylebox("focus", type, new StyleBoxEmpty());
            theme.SetColor("font_color", type, Text);
            theme.SetColor("font_hover_color", type, Colors.White);
            theme.SetColor("font_pressed_color", type, Colors.White);
            theme.SetColor("font_hover_pressed_color", type, Colors.White);
            theme.SetColor("font_disabled_color", type, Grey(0.4f));
        }

        // CheckBox would otherwise inherit the button frames above and look like a pressed button.
        var flat = new StyleBoxEmpty { ContentMarginLeft = 2, ContentMarginRight = 4, ContentMarginTop = 2, ContentMarginBottom = 2 };
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" })
            theme.SetStylebox(state, "CheckBox", flat);
        theme.SetColor("font_color", "CheckBox", Text);
        theme.SetColor("font_hover_color", "CheckBox", Colors.White);
        theme.SetColor("font_pressed_color", "CheckBox", Text);
        theme.SetColor("font_hover_pressed_color", "CheckBox", Colors.White);

        theme.SetStylebox("panel", "PanelContainer", Box(WindowBack with { A = 0.9f }, Edge with { A = 0.6f }, marginX: 10, marginY: 8));
        var popup = Box(Grey(0.085f) with { A = 0.98f }, Edge with { A = 0.8f }, marginX: 8, marginY: 5);
        theme.SetStylebox("panel", "TooltipPanel", popup);
        theme.SetColor("font_color", "TooltipLabel", Text);
        theme.SetStylebox("panel", "PopupPanel", popup);
        theme.SetStylebox("panel", "PopupMenu", popup);
        theme.SetStylebox("hover", "PopupMenu", Box(Grey(0.22f)));
        theme.SetColor("font_color", "PopupMenu", Text);
        theme.SetColor("font_hover_color", "PopupMenu", Colors.White);
        theme.SetColor("font_disabled_color", "PopupMenu", Grey(0.4f));
        theme.SetStylebox("panel", "AcceptDialog", Box(WindowBack, marginX: 10, marginY: 10));
        theme.SetStylebox("embedded_border", "Window", DialogFrame(Edge));
        theme.SetStylebox("embedded_unfocused_border", "Window", DialogFrame(Edge with { A = 0.6f }));
        theme.SetColor("title_color", "Window", Heading);

        var field = Box(Inset with { A = 0.9f }, Edge with { A = 0.55f }, marginX: 8, marginY: 4);
        theme.SetStylebox("normal", "LineEdit", field);
        theme.SetStylebox("focus", "LineEdit", Box(Colors.Transparent, Grey(0.7f)));
        theme.SetStylebox("read_only", "LineEdit", field);
        theme.SetColor("font_color", "LineEdit", Text);
        theme.SetColor("font_placeholder_color", "LineEdit", TextDim with { A = 0.8f });

        // Tabs are plain words; the chosen one is underlined.
        var tabUnselected = new StyleBoxFlat
        {
            BgColor = Colors.Transparent, BorderColor = Edge with { A = 0.35f }, BorderWidthBottom = 1,
            ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 5, ContentMarginBottom = 5,
        };
        var tabSelected = (StyleBoxFlat)tabUnselected.Duplicate();
        tabSelected.BorderColor = Text;
        tabSelected.BorderWidthBottom = 2;
        var tabHovered = (StyleBoxFlat)tabUnselected.Duplicate();
        tabHovered.BgColor = Grey(0.16f) with { A = 0.6f };
        foreach (var type in new[] { "TabContainer", "TabBar" })
        {
            theme.SetStylebox("tab_selected", type, tabSelected);
            theme.SetStylebox("tab_unselected", type, tabUnselected);
            theme.SetStylebox("tab_hovered", type, tabHovered);
            theme.SetStylebox("tab_focus", type, new StyleBoxEmpty());
            theme.SetColor("font_selected_color", type, Colors.White);
            theme.SetColor("font_unselected_color", type, TextDim);
            theme.SetColor("font_hovered_color", type, Text);
        }
        theme.SetStylebox("panel", "TabContainer", new StyleBoxEmpty { ContentMarginLeft = 2, ContentMarginRight = 2, ContentMarginTop = 8, ContentMarginBottom = 2 });

        // Foldable sections: the title on a strip a shade lighter, the content under it without a frame.
        var foldTitle = Box(Grey(0.105f) with { A = 0.9f }, marginX: 8, marginY: 3);
        var foldHover = Box(Grey(0.17f), marginX: 8, marginY: 3);
        theme.SetStylebox("title_panel", "FoldableContainer", foldTitle);
        theme.SetStylebox("title_hover_panel", "FoldableContainer", foldHover);
        theme.SetStylebox("title_collapsed_panel", "FoldableContainer", foldTitle);
        theme.SetStylebox("title_collapsed_hover_panel", "FoldableContainer", foldHover);
        theme.SetStylebox("panel", "FoldableContainer", new StyleBoxEmpty { ContentMarginTop = 6, ContentMarginBottom = 4 });
        theme.SetStylebox("focus", "FoldableContainer", new StyleBoxEmpty());
        theme.SetColor("font_color", "FoldableContainer", Text);
        theme.SetColor("hover_font_color", "FoldableContainer", Colors.White);
        theme.SetColor("collapsed_font_color", "FoldableContainer", TextDim);

        foreach (var bar in new[] { "VScrollBar", "HScrollBar" })
        {
            theme.SetStylebox("scroll", bar, Box(Colors.Transparent, marginX: 3, marginY: 3));
            theme.SetStylebox("grabber", bar, Box(Grey(0.27f)));
            theme.SetStylebox("grabber_highlight", bar, Box(Grey(0.42f)));
            theme.SetStylebox("grabber_pressed", bar, Box(Grey(0.55f)));
        }

        // The bar does not touch what it scrolls.
        theme.SetConstant("scrollbar_v_separation", "ScrollContainer", 6);
        theme.SetConstant("scrollbar_h_separation", "ScrollContainer", 6);

        foreach (var line in new[] { "HSeparator", "VSeparator" })
            theme.SetStylebox("separator", line, new StyleBoxLine { Color = Edge with { A = 0.4f }, Vertical = line == "VSeparator" });

        theme.SetStylebox("background", "ProgressBar", Box(Grey(0.16f) with { A = 0.9f }, radius: 1));
        theme.SetStylebox("fill", "ProgressBar", Box(Accent, radius: 1));
        return theme;
    }

    /// <summary>The frame of a dialog, with room for its title on top.</summary>
    private static StyleBoxFlat DialogFrame(Color edge)
    {
        var box = Box(TitleBack, edge, marginX: 8, marginY: 8);
        box.ExpandMarginTop = 30;
        box.ExpandMarginLeft = box.ExpandMarginRight = box.ExpandMarginBottom = 2;
        return box;
    }
}
