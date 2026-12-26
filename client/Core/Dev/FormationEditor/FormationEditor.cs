using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.Dev;

/// <summary>
/// Development tool for laying out drone formations by hand (opened from the editor's "Sunucu" screen). Pick a
/// formation and a drone count, then move, turn and scale drones on the board (<see cref="FormationCanvas"/>) or type
/// their coordinates (metres, X to the right, Y forward from the ship's centre, for a ship of goliath_solace's size).
/// The game's own formations are written to <see cref="FormationLayouts.Path"/> at once, so a game running beside it
/// shows each change within a second; "Yerleşiğe Döndür" brings back a count's built-in places. New formations are
/// drafts (<see cref="FormationDrafts"/>): they can be renamed and deleted, and the game never sees them. The game's
/// own formations cannot be deleted. Ctrl+Z undoes. Steps and values are typed freely, without limits.
/// </summary>
[GlobalClass]
public partial class FormationEditor : Control
{
    private const string Icons = "res://Assets/Icons";
    private static readonly Color Panel = new(0.105f, 0.115f, 0.15f);
    private static readonly Color Bar = new(0.13f, 0.14f, 0.18f);
    private static readonly Color Line = new(0.22f, 0.24f, 0.3f);
    private static readonly Color Heading = new(0.55f, 0.75f, 1f);
    private static readonly Color Dim = new(1f, 1f, 1f, 0.55f);

    // Menu item ids.
    private const int NewDraft = 0, RenameDraft = 1, DeleteDraftItem = 2, Quit = 3;
    private const int UndoItem = 10, SelectAllItem = 11, SelectNoneItem = 12, ResetItem = 13;
    private const int MoveItem = 20, RotateItem = 21, ScaleItem = 22, MirrorItem = 23, AlignItem = 24;
    private const int CentreView = 30, ZoomIn = 31, ZoomOut = 32;
    private const int ShortcutsItem = 40;

    private readonly List<(FormationEntry Entry, int Count, Vector2[]? Places)> _undo = new();
    private readonly List<FormationEntry> _entries = new();
    private readonly Dictionary<FormationTool, Button> _tools = new();
    /// <summary>The tool options bar's step boxes, each shown for the tools that use it.</summary>
    private readonly List<(Control Group, FormationTool[] Tools)> _toolOptions = new();
    private PopupMenu _fileMenu = null!;
    private PopupMenu _editMenu = null!;
    private PopupMenu _toolMenu = null!;
    private OptionButton _formations = null!;
    private OptionButton _counts = null!;
    private OptionButton _pivot = null!;
    private CheckBox _mirror = null!;
    private CheckBox _align = null!;
    private Label _toolName = null!;
    private FormationCanvas _canvas = null!;
    private SpinBox _x = null!;
    private SpinBox _y = null!;
    private SpinBox _angle = null!;
    private SpinBox _distance = null!;
    private SpinBox _pivotX = null!;
    private SpinBox _pivotY = null!;
    private SpinBox _turn = null!;
    private SpinBox _scale = null!;
    private Label _selected = null!;
    private Label _kind = null!;
    private Label _hint = null!;
    private Label _status = null!;
    private Label _zoom = null!;
    private ConfirmationDialog _nameDialog = null!;
    private LineEdit _nameEdit = null!;
    private ConfirmationDialog _deleteDialog = null!;
    private AcceptDialog _shortcutsDialog = null!;
    private bool _renaming;
    private bool _showing;
    /// <summary>The layout as it was before the edit going on now (for undo).</summary>
    private Vector2[]? _before;

    private FormationEntry Entry => _entries[_formations.Selected];
    private int Count => _counts.Selected + 1;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var back = new ColorRect { Color = new Color(0.08f, 0.09f, 0.12f) };
        back.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(back);
        var root = new VBoxContainer();
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        root.AddThemeConstantOverride("separation", 0);
        AddChild(root);

        _canvas = new FormationCanvas { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        root.AddChild(BuildMenus());
        root.AddChild(BuildToolOptions());
        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 0);
        root.AddChild(body);
        body.AddChild(BuildToolbox());
        body.AddChild(_canvas);
        body.AddChild(BuildInspector());
        root.AddChild(BuildStatusBar());
        BuildDialogs();

        _canvas.SelectionChanged += ShowSelection;
        _canvas.PivotChanged += ShowPivot;
        _canvas.ToolChanged += ShowTool;
        _canvas.ViewChanged += ShowZoom;
        _canvas.Edited += OnEdited;

        FillFormations(new FormationEntry(FormationType.Default, null));
        ShowPivot();
        ShowTool();
        ShowZoom();
    }

    // ---- Building: menus ----

    private Control BuildMenus()
    {
        var bar = Strip(Bar, bottom: true);
        var menus = new MenuBar { Flat = true };
        ((Container)bar.GetChild(0)).AddChild(menus);

        _fileMenu = Menu(menus, "Dosya");
        _fileMenu.AddItem("Yeni Taslak Formasyon…", NewDraft, Ctrl(Key.N));
        _fileMenu.AddItem("Taslağın Adını Değiştir…", RenameDraft, Key.F2);
        _fileMenu.AddItem("Taslağı Sil…", DeleteDraftItem);
        _fileMenu.AddSeparator();
        _fileMenu.AddItem("Çık", Quit, Ctrl(Key.Q));

        _editMenu = Menu(menus, "Düzen");
        _editMenu.AddItem("Geri Al", UndoItem, Ctrl(Key.Z));
        _editMenu.AddSeparator();
        _editMenu.AddItem("Hepsini Seç", SelectAllItem, Ctrl(Key.A));
        _editMenu.AddItem("Seçimi Kaldır", SelectNoneItem, Key.Escape);
        _editMenu.AddSeparator();
        _editMenu.AddItem("Yerleşik Dizilime Döndür", ResetItem);

        _toolMenu = Menu(menus, "Araç");
        _toolMenu.AddRadioCheckItem("Taşı", MoveItem, Key.G);
        _toolMenu.AddRadioCheckItem("Döndür", RotateItem, Key.R);
        _toolMenu.AddRadioCheckItem("Ölçekle", ScaleItem, Key.S);
        _toolMenu.AddSeparator();
        _toolMenu.AddCheckItem("Ayna", MirrorItem);
        _toolMenu.AddCheckItem("Hizalama", AlignItem);

        var view = Menu(menus, "Görünüm");
        view.AddItem("Ortala", CentreView, Key.Home);
        view.AddItem("Yakınlaştır", ZoomIn);
        view.AddItem("Uzaklaştır", ZoomOut);

        var help = Menu(menus, "Yardım");
        help.AddItem("Kısayollar ve Fare", ShortcutsItem, Key.F1);
        return bar;
    }

    private PopupMenu Menu(MenuBar bar, string title)
    {
        var menu = new PopupMenu { Name = title };
        menu.IdPressed += id => OnMenu((int)id);
        bar.AddChild(menu);
        return menu;
    }

    private static Key Ctrl(Key key) => (Key)((long)KeyModifierMask.MaskCtrl | (long)key);

    private void OnMenu(int id)
    {
        switch (id)
        {
            case NewDraft: AskNewName(); break;
            case RenameDraft: AskRename(); break;
            case DeleteDraftItem: if (Entry.IsDraft) _deleteDialog.PopupCentered(); break;
            case Quit: GetTree().Quit(); break;
            case UndoItem: Undo(); break;
            case SelectAllItem: _canvas.SelectAll(); break;
            case SelectNoneItem: _canvas.SelectOnly(-1); break;
            case ResetItem: Reset(); break;
            case MoveItem: _canvas.Tool = FormationTool.Move; break;
            case RotateItem: _canvas.Tool = FormationTool.Rotate; break;
            case ScaleItem: _canvas.Tool = FormationTool.Scale; break;
            case MirrorItem: SetMirror(!_canvas.Mirror); break;
            case AlignItem: SetAlign(!_canvas.Align); break;
            case CentreView: _canvas.ResetView(); break;
            case ZoomIn: _canvas.ZoomBy(0.8f); break;
            case ZoomOut: _canvas.ZoomBy(1.25f); break;
            case ShortcutsItem: _shortcutsDialog.PopupCentered(); break;
        }
    }

    // ---- Building: tool options, toolbox, inspector, status bar ----

    /// <summary>The bar under the menus: the tool's name, the steps it uses, and the snapping switches.</summary>
    private Control BuildToolOptions()
    {
        var strip = Strip(Panel, bottom: true);
        var row = (HBoxContainer)strip.GetChild(0);
        _toolName = new Label { CustomMinimumSize = new Vector2(80, 0) };
        _toolName.AddThemeColorOverride("font_color", Heading);
        row.AddChild(_toolName);
        row.AddChild(new VSeparator());
        Option(row, "Izgara", Step(0.25, "m", 0.05, "Taşırken yapışılan ızgara adımı; 0 serbest", v => _canvas.Snap = v),
            FormationTool.Move);
        Option(row, "Açı adımı", Step(15, "°", 5, "Döndürürken ve tek dronu sabit pivot çevresinde taşırken açı adımı; 0 serbest",
            v => _canvas.AngleStep = v), FormationTool.Move, FormationTool.Rotate);
        Option(row, "Uzaklık adımı", Step(0.5, "m", 0.25, "Tek dronu sabit pivot çevresinde taşırken uzaklık adımı; 0 serbest",
            v => _canvas.DistanceStep = v), FormationTool.Move);
        Option(row, "Ölçek adımı", Step(5, "%", 5, "Ölçeklerken adım (yüzde); 0 serbest", v => _canvas.ScaleStep = v),
            FormationTool.Scale);
        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _mirror = Check("Ayna", "Taşınan dronların öbür taraftaki eşleri de aynalı olarak gelir", SetMirror);
        row.AddChild(_mirror);
        _align = Check("Hizalama",
            "Sürüklenen dron, başka dronlarla ya da gemi merkeziyle aynı hizaya (aynı X, aynı Y ya da iki noktanın doğrusu) gelince oraya yapışır",
            SetAlign);
        row.AddChild(_align);
        return strip;
    }

    private void Option(HBoxContainer row, string label, SpinBox box, params FormationTool[] tools)
    {
        var group = new HBoxContainer();
        group.AddThemeConstantOverride("separation", 6);
        group.AddChild(new Label { Text = label });
        box.CustomMinimumSize = new Vector2(100, 0);
        group.AddChild(box);
        row.AddChild(group);
        _toolOptions.Add((group, tools));
    }

    /// <summary>The tools down the left side, as icons.</summary>
    private Control BuildToolbox()
    {
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", Box(Panel, right: true, margin: 6));
        var tools = new VBoxContainer();
        tools.AddThemeConstantOverride("separation", 4);
        panel.AddChild(tools);
        var group = new ButtonGroup();
        foreach (var (tool, icon, tip) in new[]
                 {
                     (FormationTool.Move, "ToolMove", "Taşı (G)\nSeçilen dronları sürükleyerek taşır"),
                     (FormationTool.Rotate, "ToolRotate", "Döndür (R)\nSeçilen dronları pivot çevresinde döndürür"),
                     (FormationTool.Scale, "ToolScale", "Ölçekle (S)\nSeçilen dronların pivota uzaklığını büyütür ya da küçültür"),
                 })
        {
            var button = new Button
            {
                Icon = GD.Load<Texture2D>($"{Icons}/{icon}/{icon}.svg"),
                ToggleMode = true,
                ButtonGroup = group,
                TooltipText = tip,
                IconAlignment = HorizontalAlignment.Center,
                ExpandIcon = true,
                CustomMinimumSize = new Vector2(40, 40),
            };
            button.AddThemeConstantOverride("icon_max_width", 24);
            button.AddThemeStyleboxOverride("normal", ToolBox(new Color(0, 0, 0, 0)));
            button.AddThemeStyleboxOverride("hover", ToolBox(new Color(1, 1, 1, 0.08f)));
            button.AddThemeStyleboxOverride("pressed", ToolBox(Heading with { A = 0.35f }, Heading));
            button.AddThemeStyleboxOverride("hover_pressed", ToolBox(Heading with { A = 0.45f }, Heading));
            button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
            button.Pressed += () => _canvas.Tool = tool;
            _tools[tool] = button;
            tools.AddChild(button);
        }
        return panel;
    }

    private static StyleBoxFlat ToolBox(Color fill, Color? border = null)
    {
        var box = new StyleBoxFlat { BgColor = fill };
        box.SetCornerRadiusAll(4);
        if (border is { } edge)
        {
            box.BorderColor = edge;
            box.SetBorderWidthAll(1);
        }
        return box;
    }

    /// <summary>The panel on the right: the formation, the selection, typed changes, and the pivot.</summary>
    private Control BuildInspector()
    {
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(280, 0) };
        panel.AddThemeStyleboxOverride("panel", Box(Panel, left: true, margin: 10));
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        panel.AddChild(scroll);
        var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(column);

        var formation = Section(column, "FORMASYON");
        _formations = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true };
        _formations.ItemSelected += _ => ShowLayout();
        Field(formation, "Ad", _formations);
        _counts = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        for (var i = 1; i <= HangarRules.MaxDronesPerShip; i++) _counts.AddItem(i.ToString());
        _counts.Selected = HangarRules.MaxDronesPerShip - 1;
        _counts.ItemSelected += _ => ShowLayout();
        Field(formation, "Dron sayısı", _counts);
        _kind = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = MouseFilterEnum.Stop };
        _kind.AddThemeColorOverride("font_color", Dim);
        _kind.AddThemeFontSizeOverride("font_size", 12);
        column.AddChild(_kind);

        var selection = Section(column, "SEÇİM");
        _selected = new Label();
        Field(selection, "Seçili", _selected);
        _x = Number(0.01, "m", 0.25);
        _x.ValueChanged += _ => OnCoordinateTyped();
        Field(selection, "X (sağ)", _x);
        _y = Number(0.01, "m", 0.25);
        _y.ValueChanged += _ => OnCoordinateTyped();
        Field(selection, "Y (ileri)", _y);
        _angle = Number(0.01, "°", 5);
        _angle.TooltipText = "Sabit pivottan açı: tam önü (gemi burnu yönü) 0°, saat yönünde artar";
        _angle.ValueChanged += _ => OnPolarTyped();
        Field(selection, "Açı", _angle);
        _distance = Number(0.01, "m", 0.25);
        _distance.TooltipText = "Sabit pivottan uzaklık";
        _distance.ValueChanged += _ => OnPolarTyped();
        Field(selection, "Uzaklık", _distance);

        var transform = Section(column, "DÖNÜŞTÜR");
        _turn = Number(0.01, "°", 5);
        _turn.Value = 15;
        Field(transform, "Döndür", _turn, Action("Uygula",
            "Seçilen dronları pivot çevresinde bu açı kadar saat yönünde döndürür (eksi değer tersine)",
            () => _canvas.TurnSelection((float)_turn.Value)));
        _scale = Number(0.01, "%", 5);
        _scale.Value = 110;
        Field(transform, "Ölçekle", _scale, Action("Uygula",
            "Seçilen dronların pivota uzaklığını bu yüzdeye getirir (100 değişmez, 200 iki katı)",
            () => _canvas.ScaleSelection((float)_scale.Value / 100f)));

        var pivot = Section(column, "PİVOT");
        _pivot = new OptionButton
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            TooltipText = "Döndürme ve ölçeklemenin merkezi; sabit bir pivot, tek dronun açı ve uzaklığının ölçüldüğü noktadır. " +
                          "Tuvalde sağ tıkla da seçilir: dron, gemi merkezi ya da boş bir yer (serbest nokta)",
        };
        _pivot.ItemSelected += index => _canvas.Pivot = ItemToPivot((int)index);
        Field(pivot, "Merkez", _pivot);
        _pivotX = Number(0.01, "m", 0.25);
        _pivotX.ValueChanged += _ => OnPivotTyped();
        Field(pivot, "X", _pivotX);
        _pivotY = Number(0.01, "m", 0.25);
        _pivotY.ValueChanged += _ => OnPivotTyped();
        Field(pivot, "Y", _pivotY);
        return panel;
    }

    private Control BuildStatusBar()
    {
        var strip = Strip(Bar, top: true);
        var row = (HBoxContainer)strip.GetChild(0);
        _hint = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true };
        _hint.AddThemeColorOverride("font_color", Dim);
        _hint.AddThemeFontSizeOverride("font_size", 12);
        row.AddChild(_hint);
        _status = new Label { MouseFilter = MouseFilterEnum.Stop };
        _status.AddThemeFontSizeOverride("font_size", 12);
        row.AddChild(_status);
        row.AddChild(new VSeparator());
        _zoom = new Label { CustomMinimumSize = new Vector2(70, 0), HorizontalAlignment = HorizontalAlignment.Right };
        _zoom.AddThemeColorOverride("font_color", Dim);
        _zoom.AddThemeFontSizeOverride("font_size", 12);
        row.AddChild(_zoom);
        return strip;
    }

    // ---- Building: pieces ----

    /// <summary>A full-width strip with a row inside (menu bar, tool options, status bar).</summary>
    private static PanelContainer Strip(Color color, bool top = false, bool bottom = false)
    {
        var strip = new PanelContainer();
        strip.AddThemeStyleboxOverride("panel", Box(color, top: top, bottom: bottom, margin: 4, sideMargin: 8));
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        strip.AddChild(row);
        return strip;
    }

    private static StyleBoxFlat Box(Color color, bool left = false, bool right = false, bool top = false, bool bottom = false,
        int margin = 6, int sideMargin = -1)
    {
        var box = new StyleBoxFlat
        {
            BgColor = color,
            BorderColor = Line,
            BorderWidthLeft = left ? 1 : 0,
            BorderWidthRight = right ? 1 : 0,
            BorderWidthTop = top ? 1 : 0,
            BorderWidthBottom = bottom ? 1 : 0,
        };
        box.SetContentMarginAll(margin);
        if (sideMargin >= 0)
        {
            box.ContentMarginLeft = sideMargin;
            box.ContentMarginRight = sideMargin;
        }
        return box;
    }

    /// <summary>A heading with a line under it, and the two-column grid of its fields.</summary>
    private static GridContainer Section(VBoxContainer column, string title)
    {
        var spacer = new Control { CustomMinimumSize = new Vector2(0, 4) };
        column.AddChild(spacer);
        var heading = new Label { Text = title };
        heading.AddThemeColorOverride("font_color", Heading);
        heading.AddThemeFontSizeOverride("font_size", 12);
        column.AddChild(heading);
        column.AddChild(new HSeparator());
        var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 6);
        column.AddChild(grid);
        return grid;
    }

    /// <summary>A labelled row in a section: the label, then the control (and a button beside it).</summary>
    private static void Field(GridContainer grid, string label, Control control, Button? button = null)
    {
        grid.AddChild(new Label { Text = label, CustomMinimumSize = new Vector2(80, 0) });
        control.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        if (button is null)
        {
            grid.AddChild(control);
            return;
        }
        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddChild(control);
        row.AddChild(button);
        grid.AddChild(row);
    }

    private static Button Action(string text, string tip, System.Action pressed)
    {
        var button = new Button { Text = text, TooltipText = tip };
        button.Pressed += pressed;
        return button;
    }

    private static CheckBox Check(string text, string tip, System.Action<bool> toggled)
    {
        var check = new CheckBox { Text = text, ButtonPressed = true, TooltipText = tip };
        check.Toggled += on => toggled(on);
        return check;
    }

    /// <summary>A number box without limits (typed values are kept as they are).</summary>
    private static SpinBox Number(double step, string suffix, double arrowStep)
    {
        return new SpinBox
        {
            MinValue = -100,
            MaxValue = 100,
            AllowGreater = true,
            AllowLesser = true,
            Step = step,
            CustomArrowStep = arrowStep,
            Suffix = suffix,
            SelectAllOnFocus = true,
            CustomMinimumSize = new Vector2(90, 0),
        };
    }

    /// <summary>A step box: 0 or more, as large as wanted.</summary>
    private static SpinBox Step(double value, string suffix, double arrowStep, string tip, System.Action<float> changed)
    {
        var box = Number(0.001, suffix, arrowStep);
        box.MinValue = 0;
        box.AllowLesser = false;
        box.Value = value;
        box.TooltipText = tip;
        box.ValueChanged += v => changed((float)v);
        return box;
    }

    private void BuildDialogs()
    {
        _nameEdit = new LineEdit { CustomMinimumSize = new Vector2(280, 0) };
        _nameDialog = new ConfirmationDialog { Title = "Formasyon adı", OkButtonText = "Tamam", CancelButtonText = "Vazgeç" };
        _nameDialog.AddChild(_nameEdit);
        _nameDialog.RegisterTextEnter(_nameEdit);
        _nameDialog.Confirmed += OnNameConfirmed;
        AddChild(_nameDialog);

        _deleteDialog = new ConfirmationDialog { Title = "Formasyonu sil", OkButtonText = "Sil", CancelButtonText = "Vazgeç" };
        _deleteDialog.AboutToPopup += () => _deleteDialog.DialogText = $"\"{Entry.Draft}\" taslak formasyonu silinsin mi? Bu geri alınamaz.";
        _deleteDialog.Confirmed += DeleteDraft;
        AddChild(_deleteDialog);

        _shortcutsDialog = new AcceptDialog
        {
            Title = "Kısayollar ve Fare",
            OkButtonText = "Kapat",
            DialogText =
                "SEÇİM\n" +
                "  Tık: seç  ·  Ctrl+tık: ekle/çıkar  ·  Shift+tık: ekle\n" +
                "  Boşlukta sürükle: kutuyla seç (Ctrl/Shift ile ekler)\n" +
                "  Ctrl+A: hepsi  ·  Esc: hiçbiri\n\n" +
                "ARAÇLAR\n" +
                "  G: Taşı  ·  R: Döndür  ·  S: Ölçekle\n" +
                "  Seçilen bir dronu sürükle: araca göre taşı, döndür ya da ölçekle\n" +
                "  Alt basılı: adımlara ve hizalamaya yapışmadan serbest\n" +
                "  Sürüklerken X / Y: yalnızca o eksende taşı ya da ölçekle (yeniden basınca kalkar)\n" +
                "  Sürüklerken Esc: sürüklemeyi iptal et\n" +
                "  Oklar: ızgara adımı kadar taşı\n" +
                "  Shift+sol/sağ: pivot çevresinde döndür  ·  Shift+yukarı/aşağı: ölçekle\n" +
                "  (tek dron ve sabit pivotta Shift+yukarı/aşağı uzaklaştırır/yaklaştırır)\n\n" +
                "PİVOT\n" +
                "  Sağ tık: drona, gemi merkezine ya da boş yere (serbest nokta) pivot koyar\n" +
                "  Aynı yere yeniden sağ tık: pivotu seçimin merkezine döndürür\n" +
                "  Serbest nokta sürüklenebilir\n\n" +
                "GÖRÜNÜM\n" +
                "  Tekerlek: yakınlaştır  ·  Shift+tekerlek: yukarı/aşağı kaydır\n" +
                "  Orta tuş ya da Space+sürükle: kaydır  ·  Seçim yokken oklar: kaydır\n" +
                "  Home: ortala\n\n" +
                "Pembe çizgi: dron başka bir dronla, gemi merkeziyle ya da pivotla aynı hizada.\n" +
                "Açılar tam önden (gemi burnu yönü) saat yönünde ölçülür. Ölçüler metre;\n" +
                "gemi goliath_solace boyunda (6 x 7,9 m).",
        };
        AddChild(_shortcutsDialog);
    }

    // ---- Switches ----

    private void SetMirror(bool on)
    {
        _canvas.Mirror = on;
        _mirror.SetPressedNoSignal(on);
        _toolMenu.SetItemChecked(_toolMenu.GetItemIndex(MirrorItem), on);
    }

    private void SetAlign(bool on)
    {
        _canvas.Align = on;
        _align.SetPressedNoSignal(on);
        _toolMenu.SetItemChecked(_toolMenu.GetItemIndex(AlignItem), on);
    }

    private void ShowTool()
    {
        var tool = _canvas.Tool;
        _tools[tool].SetPressedNoSignal(true);
        _toolMenu.SetItemChecked(_toolMenu.GetItemIndex(MoveItem), tool == FormationTool.Move);
        _toolMenu.SetItemChecked(_toolMenu.GetItemIndex(RotateItem), tool == FormationTool.Rotate);
        _toolMenu.SetItemChecked(_toolMenu.GetItemIndex(ScaleItem), tool == FormationTool.Scale);
        _toolMenu.SetItemChecked(_toolMenu.GetItemIndex(MirrorItem), _canvas.Mirror);
        _toolMenu.SetItemChecked(_toolMenu.GetItemIndex(AlignItem), _canvas.Align);
        foreach (var (group, tools) in _toolOptions) group.Visible = tools.Contains(tool);
        _toolName.Text = tool switch { FormationTool.Rotate => "Döndür", FormationTool.Scale => "Ölçekle", _ => "Taşı" };
        _hint.Text = tool switch
        {
            FormationTool.Rotate => "Sürükle: pivot çevresinde döndür  ·  Alt: serbest  ·  Shift+sol/sağ: adım adım  ·  Sağ tık: pivot  ·  F1: kısayollar",
            FormationTool.Scale => "Sürükle: pivottan ölçekle  ·  X/Y: tek eksende  ·  Alt: serbest  ·  Shift+yukarı/aşağı: adım adım  ·  Sağ tık: pivot  ·  F1: kısayollar",
            _ => "Sürükle: taşı  ·  X/Y: eksene kilitle  ·  Alt: serbest  ·  Oklar: kaydır  ·  Ctrl/Shift+tık: çoklu seçim  ·  Sağ tık: pivot  ·  F1: kısayollar",
        };
    }

    private void ShowZoom() => _zoom.Text = $"{_canvas.ViewSize:0.#} m";

    // ---- Formations ----

    private void FillFormations(FormationEntry select)
    {
        _entries.Clear();
        _entries.AddRange(FormationCatalog.All.Select(type => new FormationEntry(type, null)));
        _entries.AddRange(FormationDrafts.Names.Select(name => new FormationEntry(FormationType.Default, name)));
        _formations.Clear();
        foreach (var entry in _entries)
            _formations.AddItem(entry.IsDraft ? $"{entry.Draft} (taslak)" : FormationCatalog.Get(entry.Type).Name);
        _formations.Selected = Mathf.Max(0, _entries.IndexOf(select));
        ShowLayout();
    }

    /// <summary>The layout a formation shows for a count: its stored one, or the built-in places.</summary>
    private static Vector2[] Layout(FormationEntry entry, int count) =>
        entry.IsDraft
            ? FormationDrafts.Get(entry.Draft!, count) ?? DroneFormation.Layout(FormationType.Default, count)
            : DroneFormation.Layout(entry.Type, count);

    /// <summary>The layout stored for a formation and count (hand-made or draft), if any.</summary>
    private static Vector2[]? Stored(FormationEntry entry, int count) =>
        entry.IsDraft ? FormationDrafts.Get(entry.Draft!, count) : FormationLayouts.Get(entry.Type, count);

    private void Store(FormationEntry entry, int count, Vector2[]? places)
    {
        Error error;
        if (entry.IsDraft)
        {
            FormationDrafts.Set(entry.Draft!, count, places);
            error = FormationDrafts.Save();
        }
        else
        {
            FormationLayouts.Set(entry.Type, count, places);
            error = FormationLayouts.Save();
        }
        ShowStatus(error == Error.Ok ? null : $"Kaydedilemedi: {error}");
    }

    private void AskNewName()
    {
        _renaming = false;
        var number = 1;
        while (!IsFreeName($"Yeni formasyon {number}")) number++;
        _nameEdit.Text = $"Yeni formasyon {number}";
        _nameDialog.Title = "Yeni taslak formasyon";
        _nameDialog.PopupCentered();
        _nameEdit.GrabFocus();
        _nameEdit.SelectAll();
    }

    private void AskRename()
    {
        if (!Entry.IsDraft) return;
        _renaming = true;
        _nameEdit.Text = Entry.Draft!;
        _nameDialog.Title = "Formasyonun adını değiştir";
        _nameDialog.PopupCentered();
        _nameEdit.GrabFocus();
        _nameEdit.SelectAll();
    }

    private bool IsFreeName(string name) =>
        !FormationDrafts.Exists(name) && FormationCatalog.All.All(type => FormationCatalog.Get(type).Name != name);

    private void OnNameConfirmed()
    {
        var name = _nameEdit.Text.Trim();
        if (_renaming && name == Entry.Draft) return;
        if (name.Length == 0 || !IsFreeName(name))
        {
            ShowStatus(name.Length == 0 ? "Ad boş olamaz" : $"\"{name}\" adı zaten var");
            return;
        }
        if (_renaming)
        {
            var old = Entry.Draft!;
            FormationDrafts.Rename(old, name);
            for (var i = 0; i < _undo.Count; i++)
                if (_undo[i].Entry.Draft == old) _undo[i] = (new FormationEntry(FormationType.Default, name), _undo[i].Count, _undo[i].Places);
        }
        else
        {
            var source = Entry;
            FormationDrafts.Add(name, Enumerable.Range(1, HangarRules.MaxDronesPerShip).ToDictionary(n => n, n => Layout(source, n)));
        }
        var error = FormationDrafts.Save();
        FillFormations(new FormationEntry(FormationType.Default, name));
        if (error != Error.Ok) ShowStatus($"Kaydedilemedi: {error}");
    }

    private void DeleteDraft()
    {
        if (!Entry.IsDraft) return;
        var name = Entry.Draft!;
        FormationDrafts.Remove(name);
        _undo.RemoveAll(step => step.Entry.Draft == name);
        var error = FormationDrafts.Save();
        FillFormations(new FormationEntry(FormationType.Default, null));
        ShowStatus(error == Error.Ok ? $"\"{name}\" silindi" : $"Kaydedilemedi: {error}");
    }

    // ---- Showing ----

    /// <summary>Shows the chosen formation and count: the stored layout, or the built-in places to start from.</summary>
    private void ShowLayout()
    {
        _canvas.Places = (Vector2[])Layout(Entry, Count).Clone();
        _canvas.SelectOnly(-1);
        _before = (Vector2[])_canvas.Places.Clone();
        FillPivots();
        _fileMenu.SetItemDisabled(_fileMenu.GetItemIndex(RenameDraft), !Entry.IsDraft);
        _fileMenu.SetItemDisabled(_fileMenu.GetItemIndex(DeleteDraftItem), !Entry.IsDraft);
        _fileMenu.SetItemTooltip(_fileMenu.GetItemIndex(DeleteDraftItem), Entry.IsDraft ? "" : "Oyunun kendi formasyonları silinemez");
        ShowStatus();
    }

    /// <summary>The pivot choices: the selection's centre, the ship's centre, a free point, and each drone of this count.</summary>
    private void FillPivots()
    {
        _pivot.Clear();
        _pivot.AddItem("Seçimin merkezi");
        _pivot.AddItem("Gemi merkezi");
        _pivot.AddItem("Serbest nokta");
        for (var i = 1; i <= Count; i++) _pivot.AddItem($"Dron {i}");
        _pivot.Selected = PivotToItem(_canvas.Pivot);
    }

    private static int PivotToItem(int pivot) => pivot switch
    {
        FormationCanvas.SelectionPivot => 0,
        FormationCanvas.CentrePivot => 1,
        FormationCanvas.PointPivot => 2,
        _ => pivot + 3,
    };

    private static int ItemToPivot(int item) => item switch
    {
        0 => FormationCanvas.SelectionPivot,
        1 => FormationCanvas.CentrePivot,
        2 => FormationCanvas.PointPivot,
        _ => item - 3,
    };

    private void ShowPivot()
    {
        _showing = true;
        if (PivotToItem(_canvas.Pivot) < _pivot.ItemCount) _pivot.Selected = PivotToItem(_canvas.Pivot);
        _pivotX.Editable = _pivotY.Editable = _canvas.Pivot == FormationCanvas.PointPivot;
        _pivotX.Value = _canvas.PivotPoint.X;
        _pivotY.Value = _canvas.PivotPoint.Y;
        _showing = false;
        ShowSelection();
    }

    private void ShowSelection()
    {
        var selection = _canvas.Selection;
        var index = _canvas.Selected;
        _showing = true;
        _x.Editable = _y.Editable = index >= 0;
        _selected.Text = selection.Count switch
        {
            0 => "Dron seç",
            1 => $"Dron {index + 1}",
            _ => $"{selection.Count} dron (Dron {index + 1})",
        };
        if (index >= 0)
        {
            _x.Value = _canvas.Places[index].X;
            _y.Value = _canvas.Places[index].Y;
        }
        var origin = _canvas.ReferencePoint;
        _angle.Editable = _distance.Editable = origin is not null;
        if (origin is null) _angle.Value = _distance.Value = 0;
        if (origin is { } from && index >= 0)
        {
            var offset = _canvas.Places[index] - from;
            _angle.Value = FormationGuides.Compass(offset);
            _distance.Value = offset.Length();
        }
        _showing = false;
    }

    private void ShowStatus(string? problem = null)
    {
        var handMade = !Entry.IsDraft && FormationLayouts.Get(Entry.Type, Count) is not null;
        _editMenu.SetItemDisabled(_editMenu.GetItemIndex(ResetItem), !handMade);
        _kind.Text = Entry.IsDraft
            ? "Taslak: oyunda yok, yalnızca editörde durur."
            : handMade ? "Oyunun formasyonu: elle yapılmış dizilim." : "Oyunun formasyonu: yerleşik dizilim (dokununca elle yapılmış olur).";
        _kind.TooltipText = Entry.IsDraft
            ? $"Taslaklar {FormationDrafts.Path} dosyasında; oyun bu dosyayı okumaz. Oyuna eklemek için FormationType ve FormationCatalog elle düzenlenir."
            : $"Elle yapılmış dizilimler {FormationLayouts.Path} dosyasında; açık oyun bir saniye içinde gösterir.";
        _status.Text = problem ?? (Entry.IsDraft ? FormationDrafts.Path : FormationLayouts.Path).GetFile();
        _status.Modulate = problem is null ? Colors.White with { A = 0.55f } : new Color(1f, 0.6f, 0.4f);
    }

    // ---- Typed values ----

    private void OnCoordinateTyped()
    {
        if (_showing || _canvas.Selected < 0) return;
        _canvas.MovePrimaryTo(new Vector2((float)_x.Value, (float)_y.Value));
    }

    /// <summary>An angle or distance was typed: puts the selected drone there from the pivot.</summary>
    private void OnPolarTyped()
    {
        if (_showing || _canvas.ReferencePoint is not { } origin) return;
        _canvas.MovePrimaryTo(origin + FormationGuides.Direction((float)_angle.Value) * (float)_distance.Value);
    }

    private void OnPivotTyped()
    {
        if (_showing) return;
        _canvas.PivotPoint = new Vector2((float)_pivotX.Value, (float)_pivotY.Value);
    }

    // ---- Changes ----

    /// <summary>Drones were moved: keep the old layout for undo and write the new one.</summary>
    private void OnEdited()
    {
        _undo.Add((Entry, Count, Stored(Entry, Count) is null ? null : _before));
        Store(Entry, Count, _canvas.Places);
        _before = (Vector2[])_canvas.Places.Clone();
    }

    private void Reset()
    {
        if (Entry.IsDraft || FormationLayouts.Get(Entry.Type, Count) is not { } made) return;
        _undo.Add((Entry, Count, (Vector2[])made.Clone()));
        Store(Entry, Count, null);
        ShowLayout();
    }

    private void Undo()
    {
        if (_undo.Count == 0) return;
        var (entry, count, places) = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        _formations.Selected = Mathf.Max(0, _entries.IndexOf(entry));
        _counts.Selected = count - 1;
        Store(entry, count, places);
        ShowLayout();
    }
}
