using System.Collections.Generic;
using Godot;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Industry;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The look of the game's interface in one place, plain and thin like EVE Online's windows: colors, the frames of
/// windows and panels, the font, the theme every HUD and login control inherits (buttons, tabs, fields, foldable
/// sections, scroll bars) and the icons in <c>Assets/Icons/&lt;Name&gt;/&lt;Name&gt;.svg</c>.
/// <para>
/// The rules: nearly black, neutral, slightly see-through windows with square corners; areas inside a window are told
/// apart by a faint fill, not by a frame; one accent color marks what is selected, active or can be pressed; lines are
/// one pixel. <see cref="Amber"/> is for amounts and warnings, never for a selection.
/// </para>
/// </summary>
public static class UiStyle
{
    public static readonly Color Text = new(0.8f, 0.83f, 0.84f);
    public static readonly Color TextDim = new(0.53f, 0.57f, 0.59f);
    public static readonly Color Heading = new(0.92f, 0.95f, 0.96f);
    public static readonly Color Accent = new(0.42f, 0.74f, 0.82f);
    public static readonly Color Amber = new(0.88f, 0.74f, 0.47f);
    public static readonly Color Good = new(0.49f, 0.79f, 0.57f);
    public static readonly Color Bad = new(0.89f, 0.45f, 0.4f);

    public static readonly Color WindowBack = new(0.024f, 0.03f, 0.034f);
    private static readonly Color MenuBack = new(0.05f, 0.06f, 0.066f);
    private static readonly Color MenuEdge = new(0.2f, 0.23f, 0.24f);
    /// <summary>Lines and frames; used faintly.</summary>
    public static readonly Color Edge = new(0.62f, 0.7f, 0.73f);
    /// <summary>The faint fill that lifts an area, a row or a cell off the window; its alpha is the strength.</summary>
    public static readonly Color Lift = new(0.8f, 0.9f, 0.94f);
    public static readonly Color Inset = new(0f, 0f, 0f);

    /// <summary>Theme variation of a button that is a row or card to choose from: a faint fill, the accent when chosen.</summary>
    public const string RowButton = "RowButton";
    /// <summary>Theme variation of a button that is one of a row of tabs: text only, underlined when chosen.</summary>
    public const string TabButton = "TabButton";

    /// <summary>Theme variation of a button that is a line of an open menu: bare, the accent under the mouse.</summary>
    public const string MenuRow = "MenuRow";

    /// <summary>The text size of controls that do not set their own.</summary>
    public const int FontSize = 14;

    private static Font? _font;

    /// <summary>The interface's font; symbols it lacks (arrows, check marks) come from Godot's own.</summary>
    public static Font Font => _font ??= new FontVariation
    {
        BaseFont = GD.Load<Font>("res://Assets/Fonts/SairaSemiCondensed/SairaSemiCondensed-Regular.ttf"),
        Fallbacks = [ThemeDB.FallbackFont],
        // The font's own lines are very tall; these keep rows as low as the text needs.
        SpacingTop = -2,
        SpacingBottom = -2,
    };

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

    /// <summary>The colour energy is shown in.</summary>
    public static readonly Color EnergyColor = new(1f, 0.85f, 0.3f);

    /// <summary>Blueprints, originals and copies.</summary>
    public static readonly Color BlueprintColor = new(0.5f, 0.75f, 1f);

    /// <summary>The parts made in the refinery.</summary>
    public static Color PartColor(PartType type) => type switch
    {
        PartType.HullPlate => new Color(0.72f, 0.78f, 0.9f),
        PartType.CableLoom => new Color(0.95f, 0.55f, 0.3f),
        PartType.PowerCell => new Color(0.55f, 1f, 0.6f),
        PartType.FocusLens => new Color(0.6f, 0.85f, 1f),
        PartType.ControlCircuit => new Color(0.4f, 0.95f, 0.85f),
        _ => new Color(1f, 0.6f, 0.9f),
    };

    /// <summary>The colour a material is drawn in (boxes, crystals, the gains feed).</summary>
    public static Color MaterialColor(MaterialType type) => type switch
    {
        MaterialType.Lumen => new Color(1f, 0.45f, 0.35f),
        MaterialType.Pyrox => new Color(1f, 0.72f, 0.3f),
        MaterialType.Aegit => new Color(0.72f, 0.78f, 0.9f),
        MaterialType.Velox => new Color(0.45f, 0.7f, 1f),
        MaterialType.Quartz => new Color(0.85f, 0.92f, 1f),
        MaterialType.Amethyst => new Color(0.75f, 0.45f, 1f),
        MaterialType.Iridium => new Color(1f, 0.35f, 0.55f),
        MaterialType.Helium3 => new Color(0.6f, 1f, 0.85f),
        MaterialType.Iron => new Color(0.62f, 0.5f, 0.45f),
        MaterialType.Copper => new Color(0.95f, 0.5f, 0.25f),
        MaterialType.Nickel => new Color(0.65f, 0.75f, 0.6f),
        MaterialType.Gold => new Color(1f, 0.82f, 0.2f),
        MaterialType.Platinum => new Color(0.9f, 0.9f, 0.95f),
        MaterialType.Rhodium => new Color(1f, 0.4f, 0.9f),
        _ => new Color(0.55f, 1f, 0.45f),
    };

    /// <summary>Tint of an ammunition's or a rocket's icon.</summary>
    public static Color AmmoColor(AmmoType type) => type switch
    {
        AmmoType.Dense => new Color(0.45f, 0.9f, 0.5f),
        AmmoType.Plasma => new Color(0.8f, 0.55f, 1f),
        AmmoType.Rocket1 => new Color(0.75f, 0.85f, 1f),
        AmmoType.Rocket2 => new Color(0.5f, 1f, 0.6f),
        AmmoType.Rocket3 => new Color(1f, 0.78f, 0.35f),
        _ => new Color(0.85f, 0.88f, 0.95f),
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

    public static StyleBoxFlat Box(Color back, Color? border = null, int borderWidth = 1, int radius = 0,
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
    public static StyleBoxFlat WindowFrame(float alpha) => Box(WindowBack with { A = alpha }, Edge with { A = 0.16f });

    /// <summary>Small panels that float over space on their own (invitations, info boxes, the login form).</summary>
    public static StyleBoxFlat Floating(float marginX = 10, float marginY = 8, Color? edge = null) =>
        Box(WindowBack with { A = 0.95f }, edge ?? Edge with { A = 0.22f }, marginX: marginX, marginY: marginY);

    /// <summary>The bars of icon buttons over space (windows, quick access).</summary>
    public static StyleBoxFlat BarBack() => Box(WindowBack with { A = 0.75f }, Colors.Transparent);

    /// <summary>A title bar: no fill of its own, only room for its content.</summary>
    public static StyleBoxEmpty TitleBar() =>
        new() { ContentMarginLeft = 8, ContentMarginRight = 4, ContentMarginTop = 1, ContentMarginBottom = 1 };

    /// <summary>An area inside a window (lists, grids, details): a faint fill without a frame.</summary>
    public static StyleBoxFlat InsetBox(float margin = 6) => Box(Lift with { A = 0.03f }, marginX: margin, marginY: margin);

    /// <summary>
    /// The square of an item, material or quick access slot. Its frame shows only what matters: the
    /// <paramref name="mark"/> (chosen, firing, off), or a hint of the accent under the mouse.
    /// </summary>
    public static StyleBoxFlat CellBox(bool filled, bool hovered, Color? mark = null)
    {
        var lift = (filled ? 0.075f : 0.03f) + (hovered ? 0.05f : 0f);
        var back = mark is { } color ? new Color(color, 0.13f + (hovered ? 0.05f : 0f)) : Lift with { A = lift };
        return Box(back, mark ?? (hovered ? Accent with { A = 0.55f } : Edge with { A = 0.09f }));
    }

    /// <summary>
    /// A button's frame in one of its states (normal, hover, pressed, hover_pressed, disabled): tinted with the accent,
    /// a thin edge and the lower right corner cut off.
    /// </summary>
    public static StyleBoxFlat ButtonBox(string state)
    {
        var (fill, edge) = state switch
        {
            "hover" => (0.24f, 0.75f),
            "pressed" or "hover_pressed" => (0.36f, 0.95f),
            "disabled" => (0f, 0f),
            _ => (0.11f, 0.34f),
        };
        var box = state == "disabled"
            ? Box(Lift with { A = 0.025f }, Edge with { A = 0.12f }, marginX: 10, marginY: 3)
            : Box(Accent with { A = fill }, Accent with { A = edge }, marginX: 10, marginY: 3);
        box.CornerRadiusBottomRight = 6;
        box.CornerDetail = 1; // a straight cut, not a round corner
        return box;
    }

    /// <summary>A frameless icon button's box (window bar, quick access); lit ones have a line under them.</summary>
    public static StyleBoxFlat IconButtonBox(string state, float margin = 4)
    {
        var box = state switch
        {
            "hover" => Box(Lift with { A = 0.1f }),
            "pressed" => Box(Accent with { A = 0.13f }, Accent),
            "hover_pressed" => Box(Accent with { A = 0.22f }, Accent),
            _ => Box(Colors.Transparent),
        };
        box.SetBorderWidthAll(0);
        if (state is "pressed" or "hover_pressed") box.BorderWidthBottom = 1;
        box.SetContentMarginAll(margin);
        return box;
    }

    /// <summary>An icon of the window bar along the left edge; an open window's has a line on its outer side.</summary>
    public static StyleBoxFlat BarButtonBox(string state)
    {
        var box = IconButtonBox(state);
        if (state is not ("pressed" or "hover_pressed")) return box;
        (box.BorderWidthBottom, box.BorderWidthLeft) = (0, 2);
        return box;
    }

    /// <summary>A row or card to choose from (<see cref="RowButton"/>); the chosen one has the accent and a line on its left.</summary>
    private static StyleBoxFlat RowBox(string state)
    {
        var box = state switch
        {
            "hover" => Box(Lift with { A = 0.11f }),
            "pressed" => Box(Accent with { A = 0.24f }, Accent),
            "hover_pressed" => Box(Accent with { A = 0.3f }, Accent),
            "disabled" => Box(Lift with { A = 0.02f }),
            _ => Box(Lift with { A = 0.045f }),
        };
        box.SetBorderWidthAll(0);
        if (state is "pressed" or "hover_pressed") box.BorderWidthLeft = 2;
        box.ContentMarginLeft = box.ContentMarginRight = 8;
        box.ContentMarginTop = box.ContentMarginBottom = 3;
        return box;
    }

    /// <summary>A line of an open menu (<see cref="MenuRow"/>); "hover" also marks the one whose side panel is open.</summary>
    public static StyleBoxFlat MenuRowBox(string state) =>
        Box(state is "hover" or "pressed" or "hover_pressed" ? Accent with { A = state == "hover" ? 0.22f : 0.32f } : Colors.Transparent);

    /// <summary>The panel of an open menu: solid, nothing may show through it.</summary>
    public static StyleBoxFlat MenuBox(float margin) => Box(MenuBack, MenuEdge, marginX: margin, marginY: margin);

    /// <summary>A tab: only a line under it, faint, or in the accent when chosen.</summary>
    private static StyleBoxFlat TabBox(bool selected, bool hovered)
    {
        var box = Box(hovered ? Lift with { A = 0.05f } : Colors.Transparent, selected ? Accent : Edge with { A = 0.16f },
            marginX: 12, marginY: 4);
        box.SetBorderWidthAll(0);
        box.BorderWidthBottom = selected ? 2 : 1;
        return box;
    }

    /// <summary>A line <paramref name="line"/> px thick along the bottom of a box <paramref name="height"/> px high.</summary>
    public static StyleBoxFlat BottomLine(Color color, float height, int line)
    {
        var box = Box(color, Colors.Transparent);
        box.SetBorderWidthAll(0);
        box.BorderWidthTop = Mathf.Max(0, (int)height - line);
        return box;
    }

    /// <summary>The theme of the HUD and the login screen; their controls inherit it.</summary>
    public static Theme CreateTheme()
    {
        var theme = new Theme { DefaultFont = Font, DefaultFontSize = FontSize };

        theme.SetColor("font_color", "Label", Text);
        theme.SetColor("default_color", "RichTextLabel", Text);

        SetButton(theme, "Button", ButtonBox);
        theme.SetTypeVariation(RowButton, "Button");
        SetButton(theme, RowButton, RowBox);
        theme.SetTypeVariation(MenuRow, "Button");
        SetButton(theme, MenuRow, MenuRowBox);
        theme.SetTypeVariation(TabButton, "Button");
        SetButton(theme, TabButton, state => TabBox(state is "pressed" or "hover_pressed", state is "hover" or "hover_pressed"));
        theme.SetColor("font_color", TabButton, TextDim);

        // A list to pick from is a field, not an action.
        SetButton(theme, "OptionButton", state => FieldBox(state is "hover" or "hover_pressed" ? 0.34f : 0.16f));
        theme.SetIcon("arrow", "OptionButton", Icon("PickerArrow"));

        // CheckBox and CheckButton would otherwise inherit the button frames above and look like a pressed button.
        var flat = new StyleBoxEmpty { ContentMarginLeft = 2, ContentMarginRight = 4, ContentMarginTop = 2, ContentMarginBottom = 2 };
        foreach (var type in new[] { "CheckBox", "CheckButton" })
        {
            SetButton(theme, type, _ => flat);
            var (on, off) = type == "CheckBox" ? ("CheckOn", "CheckOff") : ("SwitchOn", "SwitchOff");
            foreach (var suffix in new[] { "", "_disabled" })
            {
                theme.SetIcon("checked" + suffix, type, Icon(on));
                theme.SetIcon("unchecked" + suffix, type, Icon(off));
            }
        }

        theme.SetStylebox("panel", "PanelContainer", Floating());
        theme.SetStylebox("panel", "PopupPanel", Floating(8, 8));
        theme.SetStylebox("panel", "TooltipPanel", Floating(9, 6));
        theme.SetColor("font_color", "TooltipLabel", Text);
        theme.SetFontSize("font_size", "TooltipLabel", 13);

        // Menus open over other texts: nothing may show through them.
        theme.SetStylebox("panel", "PopupMenu", MenuBox(5));
        theme.SetStylebox("hover", "PopupMenu", Box(Accent with { A = 0.22f }));
        theme.SetStylebox("separator", "PopupMenu", Line(vertical: false));
        theme.SetColor("font_color", "PopupMenu", Text);
        theme.SetColor("font_hover_color", "PopupMenu", Heading);
        theme.SetColor("font_disabled_color", "PopupMenu", TextDim with { A = 0.7f });
        theme.SetConstant("v_separation", "PopupMenu", 5);
        foreach (var suffix in new[] { "", "_disabled" })
        {
            theme.SetIcon("checked" + suffix, "PopupMenu", Icon("CheckOn"));
            theme.SetIcon("unchecked" + suffix, "PopupMenu", Icon("CheckOff"));
        }
        theme.SetStylebox("panel", "AcceptDialog", Floating(12, 10, Colors.Transparent)); // the window has the frame
        var dialog = Floating(0, 0);
        dialog.ExpandMarginTop = 28; // the dialog's own title bar
        theme.SetStylebox("embedded_border", "Window", dialog);
        theme.SetStylebox("embedded_unfocused_border", "Window", dialog);
        theme.SetColor("title_color", "Window", Heading);
        theme.SetFont("title_font", "Window", Font);
        theme.SetFontSize("title_font_size", "Window", FontSize);
        theme.SetConstant("title_height", "Window", 28);
        theme.SetIcon("close", "Window", Icon("DialogClose"));
        theme.SetIcon("close_pressed", "Window", Icon("DialogClose"));
        theme.SetConstant("close_h_offset", "Window", 22);
        theme.SetConstant("close_v_offset", "Window", 22);
        theme.SetStylebox("separator", "HSeparator", Line(vertical: false));
        theme.SetStylebox("separator", "VSeparator", Line(vertical: true));

        theme.SetStylebox("normal", "LineEdit", FieldBox(0.16f));
        theme.SetStylebox("focus", "LineEdit", Box(Colors.Transparent, Accent with { A = 0.8f }));
        theme.SetStylebox("read_only", "LineEdit", FieldBox(0.16f));
        theme.SetColor("font_color", "LineEdit", Text);
        theme.SetColor("font_uneditable_color", "LineEdit", Text);
        theme.SetColor("font_placeholder_color", "LineEdit", TextDim with { A = 0.8f });
        theme.SetColor("caret_color", "LineEdit", Accent);
        theme.SetColor("selection_color", "LineEdit", Accent with { A = 0.35f });

        foreach (var type in new[] { "TabContainer", "TabBar" })
        {
            theme.SetStylebox("tab_selected", type, TabBox(true, false));
            theme.SetStylebox("tab_unselected", type, TabBox(false, false));
            theme.SetStylebox("tab_hovered", type, TabBox(false, true));
            theme.SetStylebox("tab_disabled", type, TabBox(false, false));
            theme.SetStylebox("tab_focus", type, new StyleBoxEmpty());
            theme.SetColor("font_selected_color", type, Heading);
            theme.SetColor("font_unselected_color", type, TextDim);
            theme.SetColor("font_hovered_color", type, Text);
        }
        theme.SetConstant("side_margin", "TabContainer", 0);
        theme.SetStylebox("tabbar_background", "TabContainer", new StyleBoxEmpty());
        theme.SetStylebox("panel", "TabContainer", new StyleBoxEmpty { ContentMarginTop = 8 });

        theme.SetStylebox("panel", "Tree", InsetBox(4));
        theme.SetStylebox("focus", "Tree", new StyleBoxEmpty());
        foreach (var state in new[] { "selected", "selected_focus" }) theme.SetStylebox(state, "Tree", Box(Accent with { A = 0.24f }));
        foreach (var state in new[] { "hovered", "hovered_dimmed" }) theme.SetStylebox(state, "Tree", Box(Lift with { A = 0.08f }));
        foreach (var state in new[] { "hovered_selected", "hovered_selected_focus" }) theme.SetStylebox(state, "Tree", Box(Accent with { A = 0.3f }));
        foreach (var state in new[] { "normal", "hover", "pressed" })
            theme.SetStylebox($"title_button_{state}", "Tree", Box(Colors.Transparent, marginX: 4, marginY: 2));
        theme.SetIcon("arrow", "Tree", Icon("FoldOpen"));
        theme.SetIcon("arrow_collapsed", "Tree", Icon("FoldClosed"));
        theme.SetColor("font_color", "Tree", Text);
        theme.SetColor("font_hovered_color", "Tree", Heading);
        theme.SetColor("font_selected_color", "Tree", Heading);
        theme.SetColor("title_button_color", "Tree", TextDim);
        theme.SetColor("guide_color", "Tree", Colors.Transparent);
        theme.SetConstant("draw_relationship_lines", "Tree", 0);
        theme.SetConstant("v_separation", "Tree", 2);
        theme.SetConstant("item_margin", "Tree", 16);
        theme.SetFontSize("font_size", "Tree", 13);
        theme.SetFontSize("title_button_font_size", "Tree", 12);

        var foldTitle = Box(Lift with { A = 0.06f }, marginX: 6, marginY: 2);
        var foldHover = Box(Lift with { A = 0.12f }, marginX: 6, marginY: 2);
        theme.SetStylebox("title_panel", "FoldableContainer", foldTitle);
        theme.SetStylebox("title_hover_panel", "FoldableContainer", foldHover);
        theme.SetStylebox("title_collapsed_panel", "FoldableContainer", foldTitle);
        theme.SetStylebox("title_collapsed_hover_panel", "FoldableContainer", foldHover);
        theme.SetStylebox("panel", "FoldableContainer",
            new StyleBoxEmpty { ContentMarginLeft = 0, ContentMarginRight = 0, ContentMarginTop = 4, ContentMarginBottom = 4 });
        theme.SetStylebox("focus", "FoldableContainer", new StyleBoxEmpty());
        theme.SetIcon("expanded_arrow", "FoldableContainer", Icon("FoldOpen"));
        theme.SetIcon("folded_arrow", "FoldableContainer", Icon("FoldClosed"));
        theme.SetFontSize("font_size", "FoldableContainer", 13);
        theme.SetColor("font_color", "FoldableContainer", Text);
        theme.SetColor("hover_font_color", "FoldableContainer", Heading);
        theme.SetColor("collapsed_font_color", "FoldableContainer", TextDim);

        // Thin bars: the grabber is drawn 3 px wide in the middle of a wider strip that is easier to catch.
        foreach (var bar in new[] { "VScrollBar", "HScrollBar" })
        {
            var vertical = bar == "VScrollBar";
            var strip = new StyleBoxEmpty { ContentMarginLeft = vertical ? 4 : 0, ContentMarginRight = vertical ? 4 : 0,
                ContentMarginTop = vertical ? 0 : 4, ContentMarginBottom = vertical ? 0 : 4 };
            theme.SetStylebox("scroll", bar, strip);
            theme.SetStylebox("scroll_focus", bar, new StyleBoxEmpty());
            theme.SetStylebox("grabber", bar, Grabber(Edge with { A = 0.35f }, vertical));
            theme.SetStylebox("grabber_highlight", bar, Grabber(Edge with { A = 0.7f }, vertical));
            theme.SetStylebox("grabber_pressed", bar, Grabber(Accent, vertical));
        }

        var rail = Box(Lift with { A = 0.15f });
        rail.ContentMarginTop = rail.ContentMarginBottom = 1;
        var filled = Box(Accent);
        filled.ContentMarginTop = filled.ContentMarginBottom = 1;
        theme.SetStylebox("slider", "HSlider", rail);
        theme.SetStylebox("grabber_area", "HSlider", filled);
        theme.SetStylebox("grabber_area_highlight", "HSlider", filled);
        foreach (var icon in new[] { "grabber", "grabber_highlight", "grabber_disabled" })
            theme.SetIcon(icon, "HSlider", Icon("SliderGrabber"));

        theme.SetStylebox("background", "ProgressBar", Box(Lift with { A = 0.1f }));
        theme.SetStylebox("fill", "ProgressBar", Box(Accent));
        return theme;
    }

    /// <summary>The boxes and text colors of a kind of button.</summary>
    private static void SetButton(Theme theme, string type, System.Func<string, StyleBox> boxOf)
    {
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
            theme.SetStylebox(state, type, boxOf(state));
        theme.SetStylebox("focus", type, new StyleBoxEmpty());
        theme.SetColor("font_color", type, Text);
        theme.SetColor("font_hover_color", type, Heading);
        theme.SetColor("font_pressed_color", type, Heading);
        theme.SetColor("font_hover_pressed_color", type, Heading);
        theme.SetColor("font_disabled_color", type, TextDim with { A = 0.7f });
    }

    /// <summary>Something to type in or pick from: a dark hollow with a thin edge.</summary>
    private static StyleBoxFlat FieldBox(float edge) =>
        Box(Inset with { A = 0.45f }, Edge with { A = edge }, marginX: 8, marginY: 3);

    private static StyleBoxLine Line(bool vertical) =>
        new() { Color = Edge with { A = 0.16f }, Thickness = 1, Vertical = vertical };

    private static StyleBoxFlat Grabber(Color color, bool vertical)
    {
        var box = Box(color, Colors.Transparent);
        box.SetBorderWidthAll(0);
        if (vertical) (box.BorderWidthLeft, box.BorderWidthRight) = (3, 2);
        else (box.BorderWidthTop, box.BorderWidthBottom) = (3, 2);
        return box;
    }
}
