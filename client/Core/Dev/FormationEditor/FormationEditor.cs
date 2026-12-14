using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.Dev;

/// <summary>
/// Development tool for laying out drone formations by hand (opened from the editor's "Sunucu" panel). Pick a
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
    private readonly List<(FormationEntry Entry, int Count, Vector2[]? Places)> _undo = new();
    private readonly List<FormationEntry> _entries = new();
    private OptionButton _formations = null!;
    private OptionButton _counts = null!;
    private OptionButton _pivot = null!;
    private Button _rename = null!;
    private Button _delete = null!;
    private Button _reset = null!;
    private readonly Dictionary<FormationTool, Button> _tools = new();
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
    private Label _status = null!;
    private ConfirmationDialog _nameDialog = null!;
    private LineEdit _nameEdit = null!;
    private ConfirmationDialog _deleteDialog = null!;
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
        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 10);
        AddChild(margin);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 6);
        margin.AddChild(column);

        // Which formation and count.
        var formation = Row(column);
        formation.AddChild(new Label { Text = "Formasyon" });
        _formations = new OptionButton { CustomMinimumSize = new Vector2(220, 0) };
        _formations.ItemSelected += _ => ShowLayout();
        formation.AddChild(_formations);
        formation.AddChild(Action("Yeni", "Gösterilen formasyonun kopyası olarak yeni bir taslak formasyon açar (oyuna eklenmez)", AskNewName));
        _rename = Action("Ad Değiştir", "Taslak formasyonun adını değiştirir", AskRename);
        formation.AddChild(_rename);
        _delete = Action("Sil", "Taslak formasyonu siler (oyunun kendi formasyonları silinemez)", () => _deleteDialog.PopupCentered());
        formation.AddChild(_delete);
        formation.AddChild(new VSeparator());
        formation.AddChild(new Label { Text = "Dron sayısı" });
        _counts = new OptionButton();
        for (var i = 1; i <= HangarRules.MaxDrones; i++) _counts.AddItem(i.ToString());
        _counts.Selected = HangarRules.MaxDrones - 1;
        _counts.ItemSelected += _ => ShowLayout();
        formation.AddChild(_counts);
        formation.AddChild(new VSeparator());
        formation.AddChild(Check("Ayna", "Taşınan dronun öbür taraftaki eşi de aynalı olarak gelir", on => _canvas.Mirror = on));
        formation.AddChild(Check("Hizalama",
            "Sürüklenen dron, başka dronlarla ya da gemi merkeziyle aynı hizaya (aynı X, aynı Y ya da iki noktanın doğrusu) gelince oraya yapışır",
            on => _canvas.Align = on));
        _status = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, HorizontalAlignment = HorizontalAlignment.Right, ClipText = true, MouseFilter = MouseFilterEnum.Stop };
        formation.AddChild(_status);

        // Tool and pivot.
        var tools = Row(column);
        tools.AddChild(new Label { Text = "Araç" });
        var group = new ButtonGroup();
        foreach (var (tool, name, tip) in new[]
                 {
                     (FormationTool.Move, "Taşı (G)", "Seçilen dronları sürükleyerek taşır"),
                     (FormationTool.Rotate, "Döndür (R)", "Seçilen dronları pivot çevresinde döndürür"),
                     (FormationTool.Scale, "Ölçekle (S)", "Seçilen dronların pivota uzaklığını büyütür ya da küçültür"),
                 })
        {
            var button = new Button { Text = name, ToggleMode = true, ButtonGroup = group, TooltipText = tip, ButtonPressed = tool == FormationTool.Move };
            button.Pressed += () => _canvas.Tool = tool;
            _tools[tool] = button;
            tools.AddChild(button);
        }
        tools.AddChild(new VSeparator());
        tools.AddChild(new Label { Text = "Pivot" });
        _pivot = new OptionButton
        {
            CustomMinimumSize = new Vector2(150, 0),
            TooltipText = "Döndürme ve ölçeklemenin merkezi; sabit bir pivot tek dronun açı ve uzaklığının da ölçüldüğü noktadır. " +
                          "Tuvalde sağ tıkla da seçilir: dron, gemi merkezi ya da boş bir yer (serbest nokta)",
        };
        _pivot.ItemSelected += index => _canvas.Pivot = ItemToPivot((int)index);
        tools.AddChild(_pivot);
        tools.AddChild(new Label { Text = "X" });
        _pivotX = Number(0.01, "m", 0.25);
        _pivotX.ValueChanged += _ => OnPivotTyped();
        tools.AddChild(_pivotX);
        tools.AddChild(new Label { Text = "Y" });
        _pivotY = Number(0.01, "m", 0.25);
        _pivotY.ValueChanged += _ => OnPivotTyped();
        tools.AddChild(_pivotY);

        // Steps.
        var steps = Row(column);
        steps.AddChild(new Label { Text = "Izgara" });
        steps.AddChild(Step(0.25, "m", 0.05, "Taşırken yapışılan ızgara adımı; 0 serbest", value => _canvas.Snap = value));
        steps.AddChild(new Label { Text = "Açı adımı" });
        steps.AddChild(Step(15, "°", 5, "Döndürürken ve sabit pivot çevresinde taşırken açı adımı; 0 serbest", value => _canvas.AngleStep = value));
        steps.AddChild(new Label { Text = "Uzaklık adımı" });
        steps.AddChild(Step(0.5, "m", 0.25, "Tek dronu sabit pivot çevresinde taşırken uzaklık adımı; 0 serbest", value => _canvas.DistanceStep = value));
        steps.AddChild(new Label { Text = "Ölçek adımı" });
        steps.AddChild(Step(5, "%", 5, "Ölçeklerken adım (yüzde); 0 serbest", value => _canvas.ScaleStep = value));

        // The selection: where it is, typed changes.
        var selection = Row(column);
        _selected = new Label { CustomMinimumSize = new Vector2(120, 0) };
        selection.AddChild(_selected);
        selection.AddChild(new Label { Text = "X (sağ)" });
        _x = Number(0.01, "m", 0.25);
        _x.ValueChanged += _ => OnCoordinateTyped();
        selection.AddChild(_x);
        selection.AddChild(new Label { Text = "Y (ileri)" });
        _y = Number(0.01, "m", 0.25);
        _y.ValueChanged += _ => OnCoordinateTyped();
        selection.AddChild(_y);
        selection.AddChild(new VSeparator());
        selection.AddChild(new Label { Text = "Açı" });
        _angle = Number(0.01, "°", 5);
        _angle.TooltipText = "Pivottan açı: tam önü (gemi burnu yönü) 0°, saat yönünde artar";
        _angle.ValueChanged += _ => OnPolarTyped();
        selection.AddChild(_angle);
        selection.AddChild(new Label { Text = "Uzaklık" });
        _distance = Number(0.01, "m", 0.25);
        _distance.ValueChanged += _ => OnPolarTyped();
        selection.AddChild(_distance);

        var actions = Row(column);
        actions.AddChild(new Label { Text = "Döndür" });
        _turn = Number(0.01, "°", 5);
        _turn.Value = 15;
        actions.AddChild(_turn);
        actions.AddChild(Action("Uygula", "Seçilen dronları pivot çevresinde bu açı kadar saat yönünde döndürür (eksi değer tersine)",
            () => _canvas.TurnSelection((float)_turn.Value)));
        actions.AddChild(new Label { Text = "Ölçekle" });
        _scale = Number(0.01, "%", 5);
        _scale.Value = 110;
        actions.AddChild(_scale);
        actions.AddChild(Action("Uygula", "Seçilen dronların pivota uzaklığını bu yüzdeye getirir (100 değişmez, 200 iki katı)",
            () => _canvas.ScaleSelection((float)_scale.Value / 100f)));
        actions.AddChild(new VSeparator());
        actions.AddChild(Action("Geri Al (Ctrl+Z)", "Son değişikliği geri alır", Undo));
        _reset = Action("Yerleşiğe Döndür", "Bu formasyonun bu dron sayısı için elle yapılmış dizilimini siler; oyunun yerleşik dizilimi geri gelir", Reset);
        actions.AddChild(_reset);
        actions.AddChild(Action("Görünümü Ortala (Home)", "Görünümü gemiye ortalar ve yakınlığı sıfırlar", () => _canvas.ResetView()));

        _canvas = new FormationCanvas { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _canvas.SelectionChanged += ShowSelection;
        _canvas.PivotChanged += ShowPivot;
        _canvas.ToolChanged += () => _tools[_canvas.Tool].ButtonPressed = true;
        _canvas.Edited += OnEdited;
        column.AddChild(_canvas);

        var help = new Label
        {
            Text = "Seç: tıkla · Ctrl+tık ekle/çıkar · Shift+tık ekle · boşlukta sürükle: kutuyla seç · Ctrl+A hepsi · Esc hiçbiri. " +
                   "Sürükle: araca göre taşı/döndür/ölçekle (Alt: serbest). Sağ tık: pivot (dron, gemi merkezi ya da boş yerde serbest nokta; " +
                   "serbest nokta sürüklenir). Oklar: taşı (seçim yoksa görünümü kaydır) · Shift+sol/sağ: döndür · Shift+yukarı/aşağı: " +
                   "ölçekle. Tekerlek: yakınlaştır · Shift+tekerlek: yukarı/aşağı kaydır · orta tuş ya da Space+sürükle: kaydır. " +
                   "Pembe çizgi: hizalı. Açı tam önden saat yönünde. Gemi goliath_solace boyunda (6 x 7,9 m).",
            Modulate = new Color(1, 1, 1, 0.6f),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        help.AddThemeFontSizeOverride("font_size", 12);
        column.AddChild(help);

        BuildDialogs();
        FillFormations(new FormationEntry(FormationType.Default, null));
        ShowPivot();
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Keycode: Key.Z, CtrlPressed: true })
        {
            Undo();
            GetViewport().SetInputAsHandled();
        }
    }

    // ---- Building ----

    private static HBoxContainer Row(VBoxContainer column)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        column.AddChild(row);
        return row;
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
            CustomMinimumSize = new Vector2(110, 0),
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
    }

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
            FormationDrafts.Add(name, Enumerable.Range(1, HangarRules.MaxDrones).ToDictionary(n => n, n => Layout(source, n)));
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
        _rename.Disabled = _delete.Disabled = !Entry.IsDraft;
        _delete.TooltipText = Entry.IsDraft ? "Taslak formasyonu siler" : "Oyunun kendi formasyonları silinemez";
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
        _reset.Disabled = Entry.IsDraft || FormationLayouts.Get(Entry.Type, Count) is null;
        _status.Text = problem ?? (Entry.IsDraft
            ? "Taslak (oyunda yok)"
            : FormationLayouts.Get(Entry.Type, Count) is null ? "Yerleşik dizilim" : "Elle yapılmış, kaydedildi");
        _status.TooltipText = Entry.IsDraft
            ? $"Taslaklar {FormationDrafts.Path} dosyasında; oyun bu dosyayı okumaz"
            : $"Elle yapılmış dizilimler {FormationLayouts.Path} dosyasında; yerleşik dizilime dokununca elle yapılmış olur";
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
