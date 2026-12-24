using System.Collections.Generic;
using Godot;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The look of the game's interface in one place: colors, the frames of windows and panels, the theme every HUD and
/// login control inherits (buttons, tabs, fields, foldable sections, scroll bars) and the icons in
/// <c>Assets/Icons/&lt;Name&gt;/&lt;Name&gt;.svg</c>. Dark steel panels with blue edges; amber marks what is selected or active.
/// </summary>
public static class UiStyle
{
    public static readonly Color Text = new(0.86f, 0.91f, 0.98f);
    public static readonly Color TextDim = new(0.6f, 0.66f, 0.76f);
    public static readonly Color Heading = new(0.6f, 0.85f, 1f);
    public static readonly Color Accent = new(0.35f, 0.75f, 1f);
    public static readonly Color Amber = new(1f, 0.8f, 0.35f);
    public static readonly Color Good = new(0.55f, 1f, 0.55f);
    public static readonly Color Bad = new(1f, 0.55f, 0.5f);

    public static readonly Color WindowBack = new(0.05f, 0.07f, 0.1f);
    public static readonly Color Edge = new(0.3f, 0.42f, 0.58f);
    public static readonly Color TitleBack = new(0.1f, 0.14f, 0.2f);
    public static readonly Color Inset = new(0.03f, 0.04f, 0.06f);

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

    public static StyleBoxFlat Box(Color back, Color? border = null, int borderWidth = 1, int radius = 3,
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
    public static StyleBoxFlat WindowFrame(float alpha) => Box(WindowBack with { A = alpha }, Edge with { A = 0.9f }, radius: 4);

    /// <summary>The always-on HUD panels (pilot, hull and shield, target).</summary>
    public static StyleBoxFlat HudPanel() => Box(WindowBack with { A = 0.78f }, Edge with { A = 0.6f }, radius: 4, marginX: 10, marginY: 8);

    public static StyleBoxFlat TitleBar(float alpha) =>
        new()
        {
            BgColor = TitleBack with { A = alpha },
            BorderColor = Edge with { A = 0.8f },
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            ContentMarginLeft = 8,
            ContentMarginRight = 4,
            ContentMarginTop = 1,
            ContentMarginBottom = 1,
        };

    /// <summary>A sunken area inside a window (lists, grids, details).</summary>
    public static StyleBoxFlat InsetBox(float margin = 6) => Box(Inset with { A = 0.7f }, Edge with { A = 0.35f }, radius: 3, marginX: margin, marginY: margin);

    /// <summary>A button's frame in one of its states (normal, hover, pressed, hover_pressed, disabled).</summary>
    public static StyleBoxFlat ButtonBox(string state, int radius = 3) => state switch
    {
        "hover" => Box(new Color(0.15f, 0.21f, 0.3f), Accent with { A = 0.9f }, radius: radius, marginX: 10, marginY: 4),
        "pressed" or "hover_pressed" => Box(new Color(0.16f, 0.28f, 0.42f), Accent, radius: radius, marginX: 10, marginY: 4),
        "disabled" => Box(new Color(0.08f, 0.09f, 0.12f), new Color(0.2f, 0.23f, 0.28f), radius: radius, marginX: 10, marginY: 4),
        _ => Box(new Color(0.11f, 0.15f, 0.21f), Edge, radius: radius, marginX: 10, marginY: 4),
    };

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
            theme.SetColor("font_pressed_color", type, Amber);
            theme.SetColor("font_hover_pressed_color", type, Amber);
            theme.SetColor("font_disabled_color", type, new Color(0.45f, 0.5f, 0.58f));
        }

        // CheckBox would otherwise inherit the button frames above and look like a pressed button.
        var flat = new StyleBoxEmpty { ContentMarginLeft = 2, ContentMarginRight = 4, ContentMarginTop = 2, ContentMarginBottom = 2 };
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" })
            theme.SetStylebox(state, "CheckBox", flat);
        theme.SetColor("font_color", "CheckBox", Text);
        theme.SetColor("font_hover_color", "CheckBox", Colors.White);
        theme.SetColor("font_pressed_color", "CheckBox", Text);
        theme.SetColor("font_hover_pressed_color", "CheckBox", Colors.White);

        theme.SetStylebox("panel", "PanelContainer", Box(WindowBack with { A = 0.9f }, Edge with { A = 0.7f }, radius: 4, marginX: 10, marginY: 8));
        theme.SetStylebox("panel", "TooltipPanel", Box(new Color(0.06f, 0.08f, 0.12f, 0.97f), Accent with { A = 0.7f }, radius: 3, marginX: 8, marginY: 5));
        theme.SetColor("font_color", "TooltipLabel", Text);

        var field = Box(Inset with { A = 0.9f }, Edge with { A = 0.7f }, radius: 3, marginX: 8, marginY: 4);
        theme.SetStylebox("normal", "LineEdit", field);
        theme.SetStylebox("focus", "LineEdit", Box(Colors.Transparent, Accent, radius: 3));
        theme.SetStylebox("read_only", "LineEdit", field);
        theme.SetColor("font_color", "LineEdit", Text);
        theme.SetColor("font_placeholder_color", "LineEdit", TextDim with { A = 0.8f });

        var tabSelected = new StyleBoxFlat
        {
            BgColor = new Color(0.13f, 0.18f, 0.26f), BorderColor = Amber, BorderWidthTop = 2,
            ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 5, ContentMarginBottom = 5,
            CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3,
        };
        var tabUnselected = (StyleBoxFlat)tabSelected.Duplicate();
        tabUnselected.BgColor = new Color(0.07f, 0.09f, 0.13f);
        tabUnselected.BorderColor = Edge with { A = 0.6f };
        tabUnselected.BorderWidthTop = 1;
        var tabHovered = (StyleBoxFlat)tabUnselected.Duplicate();
        tabHovered.BgColor = new Color(0.11f, 0.15f, 0.22f);
        theme.SetStylebox("tab_selected", "TabContainer", tabSelected);
        theme.SetStylebox("tab_unselected", "TabContainer", tabUnselected);
        theme.SetStylebox("tab_hovered", "TabContainer", tabHovered);
        theme.SetStylebox("tab_focus", "TabContainer", new StyleBoxEmpty());
        theme.SetStylebox("panel", "TabContainer", Box(new Color(0.08f, 0.1f, 0.14f, 0.6f), Edge with { A = 0.5f }, radius: 0, marginX: 8, marginY: 8));
        theme.SetColor("font_selected_color", "TabContainer", Amber);
        theme.SetColor("font_unselected_color", "TabContainer", TextDim);
        theme.SetColor("font_hovered_color", "TabContainer", Text);

        var foldTitle = new StyleBoxFlat
        {
            BgColor = new Color(0.12f, 0.16f, 0.23f), BorderColor = Edge with { A = 0.7f },
            ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 4, ContentMarginBottom = 4,
        };
        foldTitle.SetBorderWidthAll(1);
        foldTitle.SetCornerRadiusAll(2);
        var foldHover = (StyleBoxFlat)foldTitle.Duplicate();
        foldHover.BgColor = new Color(0.16f, 0.22f, 0.31f);
        theme.SetStylebox("title_panel", "FoldableContainer", foldTitle);
        theme.SetStylebox("title_hover_panel", "FoldableContainer", foldHover);
        theme.SetStylebox("title_collapsed_panel", "FoldableContainer", foldTitle);
        theme.SetStylebox("title_collapsed_hover_panel", "FoldableContainer", foldHover);
        theme.SetStylebox("panel", "FoldableContainer", Box(Inset with { A = 0.55f }, Edge with { A = 0.3f }, radius: 2, marginX: 6, marginY: 6));
        theme.SetStylebox("focus", "FoldableContainer", new StyleBoxEmpty());
        theme.SetColor("font_color", "FoldableContainer", Amber);
        theme.SetColor("hover_font_color", "FoldableContainer", Colors.White);
        theme.SetColor("collapsed_font_color", "FoldableContainer", TextDim);

        foreach (var bar in new[] { "VScrollBar", "HScrollBar" })
        {
            theme.SetStylebox("scroll", bar, Box(Inset with { A = 0.6f }, radius: 3, marginX: 3, marginY: 3));
            theme.SetStylebox("grabber", bar, Box(Edge, radius: 3));
            theme.SetStylebox("grabber_highlight", bar, Box(Accent with { A = 0.8f }, radius: 3));
            theme.SetStylebox("grabber_pressed", bar, Box(Accent, radius: 3));
        }

        theme.SetStylebox("background", "ProgressBar", Box(new Color(0f, 0f, 0f, 0.6f), radius: 2));
        theme.SetStylebox("fill", "ProgressBar", Box(Accent, radius: 2));
        return theme;
    }
}
