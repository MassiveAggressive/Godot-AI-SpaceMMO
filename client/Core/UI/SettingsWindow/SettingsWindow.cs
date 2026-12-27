using System.Collections.Generic;
using Godot;
using SpaceMMO.Client.Settings;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The settings (F10, or its icon in the window bar), in tabs:
/// <list type="bullet">
/// <item><b>Grafik</b>: full screen or window, the window size, edge smoothing (MSAA), the 3D render scale
/// (supersampling), V-Sync and a frame limit.</item>
/// <item><b>Ses</b>: the master, music and effects volumes and muting (<see cref="GameAudio"/>).</item>
/// <item><b>Kısayollar</b>: every changeable key (<see cref="KeyBindings"/>): press its button, then the new key (Esc
/// gives up); a key taken from another action gives that one the old key. The fixed keys are listed below them.</item>
/// <item><b>Arayüz</b>: the interface's size, how solid the windows are, the frame counter and putting every window back.</item>
/// </list>
/// Every choice is kept at once.
/// </summary>
[GlobalClass]
public partial class SettingsWindow : HudWindow
{
    private const int WindowedItem = 0;
    private const int FullscreenItem = 1;
    private const float RowHeight = 32;

    private TabContainer _tabs = null!;

    private OptionButton _mode = null!;
    private OptionButton _size = null!;
    private OptionButton _msaa = null!;
    private OptionButton _scale = null!;
    private CheckButton _vsync = null!;
    private OptionButton _maxFps = null!;
    private Label _note = null!;

    private readonly Dictionary<string, HSlider> _volumes = new();
    private readonly Dictionary<string, Label> _volumeTexts = new();
    private CheckButton _mute = null!;

    private readonly Dictionary<KeyAction, Button> _keyButtons = new();
    private KeyAction? _listening;
    private Label _keyNote = null!;

    private OptionButton _uiScale = null!;
    private OptionButton _opacity = null!;
    private static readonly int[] OpacityChoices = [100, 90, 80, 70, 60, 50];
    private CheckButton _showFps = null!;

    private IReadOnlyList<Vector2I> _sizes = [];
    private Vector2I _shownSize;
    private bool _shownFullscreen;

    public override void _Ready()
    {
        base._Ready();
        _tabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        _tabs.TabChanged += _ => StopListening();
        Frame.GetNode<Control>("Body").AddChild(_tabs);
        BuildGraphics();
        BuildSound();
        BuildKeys();
        BuildInterface();
        KeyBindings.Changed += ShowKeys;
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        KeyBindings.Changed -= ShowKeys;
    }

    protected override void OnOpened() => Refresh();

    protected override void OnClosed() => StopListening();

    public override void _Process(double delta)
    {
        // Follow changes made elsewhere: F11, or the player dragging the window's edges.
        if (Visible && (GameWindow.IsFullscreen != _shownFullscreen || GameWindow.Size != _shownSize)) Refresh();
    }

    public override void _Input(InputEvent @event)
    {
        base._Input(@event);
        if (_listening is not { } action || @event is not InputEventKey { Pressed: true, Echo: false } key) return;
        GetViewport().SetInputAsHandled(); // the key is being chosen: it must not also open a window
        if (key.Keycode == Key.Escape)
        {
            StopListening();
            return;
        }
        if (!KeyBindings.CanUse(key.Keycode))
        {
            _keyNote.Text = $"{KeyBindings.KeyLabel(key.Keycode)} kullanılamaz; başka bir tuşa bas (Esc: vazgeç).";
            return;
        }
        var taken = KeyBindings.ActionFor(key.Keycode);
        _listening = null;
        KeyBindings.Set(action, key.Keycode);
        _keyNote.Text = taken is { } other && other != action
            ? $"{KeyBindings.KeyLabel(key.Keycode)} artık \"{KeyBindings.Name(action)}\"; \"{KeyBindings.Name(other)}\" {KeyBindings.Label(other)} oldu."
            : "";
        ShowKeys();
    }

    // ---- Graphics ----

    private void BuildGraphics()
    {
        var tab = Tab("Grafik");
        var grid = Grid(tab);

        _mode = Picker(grid, "Görüntü", "");
        _mode.AddItem("Pencere", WindowedItem);
        _mode.AddItem("Tam ekran", FullscreenItem);
        _mode.ItemSelected += index => GameWindow.SetFullscreen(index == FullscreenItem);

        _size = Picker(grid, "Çözünürlük", "Pencerenin boyutu. Tam ekranda ekranın kendi çözünürlüğü kullanılır.");
        _size.ItemSelected += index =>
        {
            if (index >= 0 && index < _sizes.Count) GameWindow.SetWindowSize(_sizes[(int)index]);
        };

        _msaa = Picker(grid, "Kenar yumuşatma", "Gemi kenarlarındaki tırtıkları yumuşatır (MSAA). Yüksek değer daha net ama daha ağır.");
        _msaa.AddItem("Kapalı", (int)Viewport.Msaa.Disabled);
        _msaa.AddItem("2x", (int)Viewport.Msaa.Msaa2X);
        _msaa.AddItem("4x (önerilen)", (int)Viewport.Msaa.Msaa4X);
        _msaa.AddItem("8x", (int)Viewport.Msaa.Msaa8X);
        _msaa.ItemSelected += index => GameWindow.Msaa = (Viewport.Msaa)_msaa.GetItemId((int)index);

        _scale = Picker(grid, "3D çözünürlük",
            "Uzay görüntüsünü pencereden büyük çizip küçültür: ince detaylar ve kenarlar daha net olur, ekran kartını daha çok yorar.");
        foreach (var percent in GameWindow.RenderScaleChoices)
            _scale.AddItem(percent == 100 ? "%100 (pencere)" : $"%{percent} (daha net, daha ağır)", percent);
        _scale.ItemSelected += index => GameWindow.RenderScalePercent = _scale.GetItemId((int)index);

        _vsync = Toggle(grid, "Dikey senkron (V-Sync)", "Kareleri ekranın yenilenmesine bağlar: yırtılma olmaz, kare sayısı ekranınkini aşmaz.");
        _vsync.Toggled += on => GameWindow.VSync = on;

        _maxFps = Picker(grid, "Kare sınırı", "Saniyede en fazla bu kadar kare çizilir; ekran kartını ve pili korur.");
        foreach (var fps in GameWindow.MaxFpsChoices) _maxFps.AddItem(fps == 0 ? "Sınırsız" : $"{fps} FPS", fps);
        _maxFps.ItemSelected += index => GameWindow.MaxFps = _maxFps.GetItemId((int)index);

        _note = UiKit.Label("", 13, UiStyle.TextDim, wrap: true);
        _note.CustomMinimumSize = new Vector2(440, 0);
        tab.AddChild(_note);
    }

    // ---- Sound ----

    private void BuildSound()
    {
        var tab = Tab("Ses");
        var grid = Grid(tab);
        AddVolume(grid, GameAudio.Master, "Ana ses");
        AddVolume(grid, GameAudio.Music, "Müzik");
        AddVolume(grid, GameAudio.Effects, "Efektler");
        _mute = Toggle(grid, "Sesi kapat", "Bütün sesleri kapatır; seviyeler kalır.");
        _mute.Toggled += on => GameAudio.Muted = on;
    }

    private void AddVolume(GridContainer grid, string bus, string name)
    {
        grid.AddChild(UiKit.Label(name));
        var row = UiKit.Row(8);
        row.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var slider = new HSlider
        {
            MinValue = 0, MaxValue = 100, Step = 1,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            FocusMode = FocusModeEnum.None,
        };
        var text = UiKit.Label("", 13, UiStyle.TextDim);
        text.CustomMinimumSize = new Vector2(44, 0);
        text.HorizontalAlignment = HorizontalAlignment.Right;
        slider.ValueChanged += value =>
        {
            GameAudio.SetVolume(bus, (float)value / 100f);
            text.Text = $"%{value:0}";
        };
        row.AddChild(slider);
        row.AddChild(text);
        row.CustomMinimumSize = new Vector2(0, RowHeight);
        grid.AddChild(row);
        _volumes[bus] = slider;
        _volumeTexts[bus] = text;
    }

    // ---- Keys ----

    private void BuildKeys()
    {
        var tab = Tab("Kısayollar");
        var list = UiKit.Column(4);
        var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 12);
        grid.AddThemeConstantOverride("v_separation", 4);
        foreach (var action in KeyBindings.All)
        {
            var name = UiKit.Label(KeyBindings.Name(action));
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            grid.AddChild(name);
            var button = UiKit.Button("", () => Listen(action), 28);
            button.CustomMinimumSize = new Vector2(150, 28);
            button.TooltipText = "Bas, sonra yeni tuşa bas (Esc: vazgeç).";
            grid.AddChild(button);
            _keyButtons[action] = button;
        }
        foreach (var (key, does) in KeyBindings.Fixed)
        {
            var name = UiKit.Label(does, 14, UiStyle.TextDim);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            grid.AddChild(name);
            var button = UiKit.Button(key, null, 28);
            button.CustomMinimumSize = new Vector2(150, 28);
            button.Disabled = true;
            button.TooltipText = "Bu tuş değiştirilemez.";
            grid.AddChild(button);
        }
        list.AddChild(grid);
        var scroll = UiKit.Scroll(list);
        scroll.SizeFlagsVertical = SizeFlags.ExpandFill;
        tab.AddChild(scroll);

        var bottom = UiKit.Row(8);
        _keyNote = UiKit.Label("", 13, UiStyle.Amber, wrap: true);
        _keyNote.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        bottom.AddChild(_keyNote);
        bottom.AddChild(UiKit.Button("Varsayılanlar", () =>
        {
            StopListening();
            KeyBindings.ResetAll();
            _keyNote.Text = "Bütün tuşlar varsayılana döndü.";
        }, 30));
        tab.AddChild(bottom);
        ShowKeys();
    }

    private void Listen(KeyAction action)
    {
        _listening = action;
        _keyNote.Text = $"\"{KeyBindings.Name(action)}\" için bir tuşa bas (Esc: vazgeç).";
        ShowKeys();
    }

    private void StopListening()
    {
        if (_listening is null) return;
        _listening = null;
        _keyNote.Text = "";
        ShowKeys();
    }

    private void ShowKeys()
    {
        foreach (var (action, button) in _keyButtons)
            button.Text = action == _listening ? "Bir tuşa bas..." : KeyBindings.Label(action);
    }

    // ---- Interface ----

    private void BuildInterface()
    {
        var tab = Tab("Arayüz");
        var grid = Grid(tab);
        _uiScale = Picker(grid, "Arayüz boyutu", "Pencerelerin, yazıların ve düğmelerin boyutu (pencere büyüdükçe arayüz de büyür).");
        foreach (var percent in GameWindow.UiScaleChoices) _uiScale.AddItem($"%{percent}", percent);
        _uiScale.ItemSelected += index => GameWindow.UiScalePercent = _uiScale.GetItemId((int)index);
        _opacity = Picker(grid, "Pencere zemini", "Pencerelerin arkasındaki uzayın ne kadar görüneceği. Tek bir pencere, menüsündeki \"Saydam zemin\" ile daha da saydam olur.");
        foreach (var percent in OpacityChoices) _opacity.AddItem(percent == 100 ? "%100 (koyu)" : $"%{percent}", percent);
        _opacity.ItemSelected += index => ClientSettings.WindowOpacityPercent = _opacity.GetItemId((int)index);
        _showFps = Toggle(grid, "FPS göster", "Saniyedeki kare sayısını sağ alt köşede gösterir.");
        _showFps.Toggled += on => ClientSettings.ShowFps = on;
        var reset = UiKit.Button("Pencereleri ilk yerlerine getir", () => Layer.ResetAll(), 30);
        reset.TooltipText = "Bütün pencerelerin yerini ve boyutunu sıfırlar, sekmeleri ayırır, kilitleri açar.";
        reset.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        tab.AddChild(reset);
    }

    // ---- All ----

    private void Refresh()
    {
        _shownFullscreen = GameWindow.IsFullscreen;
        _shownSize = GameWindow.Size;
        _mode.Selected = _shownFullscreen ? FullscreenItem : WindowedItem;
        _msaa.Selected = _msaa.GetItemIndex((int)GameWindow.Msaa);
        _scale.Selected = _scale.GetItemIndex(GameWindow.RenderScalePercent);
        _vsync.SetPressedNoSignal(GameWindow.VSync);
        _maxFps.Selected = _maxFps.GetItemIndex(GameWindow.MaxFps); // -1: a limit set on the command line

        _sizes = GameWindow.SizeChoices();
        _size.Clear();
        foreach (var size in _sizes) _size.AddItem($"{size.X} x {size.Y}");
        _size.Selected = _shownFullscreen ? -1 : IndexOf(_sizes, _shownSize);
        var embedded = GameWindow.IsEmbeddedInEditor;
        _size.Disabled = _shownFullscreen || embedded;
        _mode.Disabled = embedded;
        if (_shownFullscreen) _size.Text = $"{_shownSize.X} x {_shownSize.Y} (ekranın kendisi)";
        _mode.SetItemText(FullscreenItem, $"Tam ekran ({KeyBindings.Label(KeyAction.Fullscreen)})");

        _note.Modulate = embedded ? new Color(1f, 0.75f, 0.45f) : Colors.White;
        _note.Text = embedded
            ? "Oyun editörün Oyun sekmesinin içinde çalışıyor; orada pencere boyutu ve tam ekran değişmez. "
              + "Oyun sekmesinin üstündeki menüden \"Embed Game on Next Play\" seçeneğini kapatıp F5'e yeniden bas: "
              + "oyun kendi penceresinde açılır."
            : GameWindow.UsesSavedSettings
                ? "Seçimin kaydedilir ve oyun bir dahaki açılışta da böyle başlar."
                : "Bu pencere komut satırından ayarlandı: pencere seçimleri yalnızca şimdilik geçerli, kaydedilmez.";

        foreach (var (bus, slider) in _volumes)
        {
            var percent = Mathf.Round(GameAudio.Volume(bus) * 100f);
            slider.SetValueNoSignal(percent);
            _volumeTexts[bus].Text = $"%{percent:0}";
        }
        _mute.SetPressedNoSignal(GameAudio.Muted);

        _uiScale.Selected = _uiScale.GetItemIndex(GameWindow.UiScalePercent);
        _opacity.Selected = _opacity.GetItemIndex(ClientSettings.WindowOpacityPercent);
        _showFps.SetPressedNoSignal(ClientSettings.ShowFps);
        ShowKeys();
    }

    private VBoxContainer Tab(string name)
    {
        var tab = UiKit.Column(10);
        tab.Name = name;
        _tabs.AddChild(tab);
        return tab;
    }

    private static GridContainer Grid(Control tab)
    {
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 12);
        grid.AddThemeConstantOverride("v_separation", 8);
        tab.AddChild(grid);
        return grid;
    }

    private static OptionButton Picker(GridContainer grid, string name, string tooltip)
    {
        grid.AddChild(UiKit.Label(name));
        var picker = new OptionButton
        {
            CustomMinimumSize = new Vector2(0, RowHeight + 2),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            FocusMode = FocusModeEnum.None,
            TooltipText = tooltip,
        };
        grid.AddChild(picker);
        return picker;
    }

    private static CheckButton Toggle(GridContainer grid, string name, string tooltip)
    {
        grid.AddChild(UiKit.Label(name));
        var toggle = new CheckButton
        {
            CustomMinimumSize = new Vector2(0, RowHeight),
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
            FocusMode = FocusModeEnum.None,
            TooltipText = tooltip,
        };
        grid.AddChild(toggle);
        return toggle;
    }

    private static int IndexOf(IReadOnlyList<Vector2I> sizes, Vector2I size)
    {
        for (var i = 0; i < sizes.Count; i++)
            if (sizes[i] == size) return i;
        return -1;
    }
}
