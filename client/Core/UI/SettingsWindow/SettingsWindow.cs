using System.Collections.Generic;
using Godot;
using SpaceMMO.Client.Settings;

namespace SpaceMMO.Client.UI;

/// <summary>
/// Display settings: full screen or window, and the window size (the game's resolution). F11 switches full screen
/// anywhere in the game; the settings button and F10 open this window.
/// </summary>
[GlobalClass]
public partial class SettingsWindow : PanelContainer
{
    [Export] public Button CloseButton { get; set; } = null!;
    [Export] public OptionButton ModePicker { get; set; } = null!;
    [Export] public OptionButton SizePicker { get; set; } = null!;
    [Export] public Label NoteLabel { get; set; } = null!;

    private const int WindowedItem = 0;
    private const int FullscreenItem = 1;

    private IReadOnlyList<Vector2I> _sizes = [];
    private Vector2I _shownSize;
    private bool _shownFullscreen;

    public override void _Ready()
    {
        CloseButton.Pressed += Close;
        ModePicker.AddItem("Pencere", WindowedItem);
        ModePicker.AddItem("Tam ekran (F11)", FullscreenItem);
        ModePicker.ItemSelected += index => GameWindow.SetFullscreen(index == FullscreenItem);
        SizePicker.ItemSelected += index =>
        {
            if (index >= 0 && index < _sizes.Count) GameWindow.SetWindowSize(_sizes[(int)index]);
        };
        Visible = false;
    }

    public void Toggle()
    {
        if (Visible) Close();
        else Open();
    }

    public void Open()
    {
        Visible = true;
        Refresh();
    }

    public void Close() => Visible = false;

    public override void _Process(double delta)
    {
        // Follow changes made elsewhere: F11, or the player dragging the window's edges.
        if (Visible && (GameWindow.IsFullscreen != _shownFullscreen || GameWindow.Size != _shownSize)) Refresh();
    }

    private void Refresh()
    {
        _shownFullscreen = GameWindow.IsFullscreen;
        _shownSize = GameWindow.Size;
        ModePicker.Selected = _shownFullscreen ? FullscreenItem : WindowedItem;

        _sizes = GameWindow.SizeChoices();
        SizePicker.Clear();
        foreach (var size in _sizes) SizePicker.AddItem($"{size.X} x {size.Y}");
        SizePicker.Selected = _shownFullscreen ? -1 : IndexOf(_sizes, _shownSize);
        var embedded = GameWindow.IsEmbeddedInEditor;
        SizePicker.Disabled = _shownFullscreen || embedded;
        ModePicker.Disabled = embedded;
        if (_shownFullscreen) SizePicker.Text = $"{_shownSize.X} x {_shownSize.Y} (ekranın kendisi)";

        NoteLabel.Modulate = embedded ? new Color(1f, 0.75f, 0.45f) : Colors.White;
        NoteLabel.Text = embedded
            ? "Oyun editörün Oyun sekmesinin içinde çalışıyor; orada pencere boyutu ve tam ekran değişmez. "
              + "Oyun sekmesinin üstündeki menüden \"Embed Game on Next Play\" seçeneğini kapatıp F5'e yeniden bas: "
              + "oyun kendi penceresinde açılır."
            : GameWindow.UsesSavedSettings
                ? "Seçimin kaydedilir ve oyun bir dahaki açılışta da böyle başlar."
                : "Bu pencere komut satırından ayarlandı: seçimler yalnızca şimdilik geçerli, kaydedilmez.";
    }

    private static int IndexOf(IReadOnlyList<Vector2I> sizes, Vector2I size)
    {
        for (var i = 0; i < sizes.Count; i++)
            if (sizes[i] == size) return i;
        return -1;
    }
}
