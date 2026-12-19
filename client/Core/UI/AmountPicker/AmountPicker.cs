using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SpaceMMO.Client.UI;

/// <summary>
/// An amount box used wherever an amount is set (buying, selling, boosting). A press opens a list of the usual
/// amounts under it, one above the other (<see cref="Presets"/>); pressing the box again lets the amount be typed
/// (Enter or leaving the box takes it); the next press opens the list again, and so on: every press switches. Nothing above <see cref="Max"/> is offered or taken. With
/// <see cref="UpToMax"/> (selling or using what is held) the max itself is the list's last entry: 15 held with
/// 1, 5, 10, 20 offers 1, 5, 10, 15.
/// </summary>
[GlobalClass]
public partial class AmountPicker : LineEdit
{
    /// <summary>The usual amounts: ammunition, items, selling and boosting.</summary>
    public static readonly int[] AmmoAmounts = [100, 1_000, 10_000];
    public static readonly int[] ItemAmounts = [1, 5, 10];
    public static readonly int[] SellAmounts = [1, 10, 50, 100];
    public static readonly int[] BoostAmounts = [1, 5, 10, 50, 100, 1_000];

    private PopupMenu? _list;
    private bool _picked;
    private int _value = 1;
    private int[] _presets = ItemAmounts;
    private int _max = int.MaxValue;
    private bool _disabled;

    /// <summary>The amount changed (picked, typed, or cut down to a new max).</summary>
    public event Action<int>? AmountChanged;

    public int[] Presets
    {
        get => _presets;
        set => _presets = value;
    }

    /// <summary>The most that can be taken (at least 1).</summary>
    public int Max
    {
        get => _max;
        set
        {
            _max = Math.Max(1, value);
            if (_value > _max) Value = _max;
        }
    }

    /// <summary>Whether the max is offered as the list's last entry (what is held).</summary>
    public bool UpToMax { get; set; }

    public int Value
    {
        get => _value;
        set
        {
            var clamped = Math.Clamp(value, 1, _max);
            var changed = clamped != _value;
            _value = clamped;
            if (!Editable) ShowValue();
            if (changed) AmountChanged?.Invoke(_value);
        }
    }

    public bool Disabled
    {
        get => _disabled;
        set
        {
            _disabled = value;
            Modulate = value ? new Color(1, 1, 1, 0.45f) : Colors.White;
            MouseDefaultCursorShape = value ? CursorShape.Arrow : CursorShape.PointingHand;
        }
    }

    /// <summary>The amounts offered: the presets up to the max, and the max itself with <see cref="UpToMax"/>.</summary>
    public IReadOnlyList<int> Offered()
    {
        var offered = _presets.Where(amount => UpToMax ? amount < _max : amount <= _max).ToList();
        if (UpToMax || offered.Count == 0) offered.Add(_max);
        return offered;
    }

    public override void _Ready()
    {
        Editable = false;
        SelectingEnabled = false;
        ContextMenuEnabled = false;
        Alignment = HorizontalAlignment.Center;
        CustomMinimumSize = new Vector2(Math.Max(CustomMinimumSize.X, 80), Math.Max(CustomMinimumSize.Y, 28));
        MouseDefaultCursorShape = CursorShape.PointingHand;
        TooltipText = "Bas: hazır miktarlar / miktarı yaz (her basış değiştirir)";
        TextSubmitted += _ => StopEditing();
        FocusExited += StopEditing;
        ShowValue();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (_disabled) return;
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) return;
        AcceptEvent();
        if (Editable)
        {
            // Typing: this press takes what was typed and opens the list again.
            StopEditing();
            OpenList();
        }
        else if (_list is { Visible: true })
        {
            _list.Hide();
            StartEditing();
        }
        else OpenList();
    }

    private void OpenList()
    {
        if (_list is null)
        {
            _list = new PopupMenu();
            _list.IdPressed += id =>
            {
                _picked = true;
                Value = (int)id;
            };
            // Pressing the box while the list is open closes the list first: that press means "type".
            _list.PopupHide += () =>
            {
                if (!_picked && GetGlobalRect().HasPoint(GetGlobalMousePosition())) CallDeferred(MethodName.StartEditing);
            };
            AddChild(_list);
        }
        _picked = false;
        _list.Clear();
        foreach (var amount in Offered())
            _list.AddItem(amount == _max && UpToMax ? $"{amount:N0} (hepsi)" : amount.ToString("N0"), amount);
        var at = GetScreenPosition() + new Vector2(0, Size.Y);
        _list.Position = new Vector2I((int)at.X, (int)at.Y);
        _list.MinSize = new Vector2I((int)Size.X, 0);
        _list.ResetSize();
        _list.Popup();
    }

    private void StartEditing()
    {
        if (_disabled || Editable) return;
        Editable = true;
        SelectingEnabled = true;
        Text = _value.ToString();
        GrabFocus();
        SelectAll();
        CaretColumn = Text.Length;
    }

    private void StopEditing()
    {
        if (!Editable) return;
        var digits = new string(Text.Where(char.IsDigit).ToArray());
        Editable = false;
        SelectingEnabled = false;
        Deselect();
        if (digits.Length > 0 && long.TryParse(digits, out var typed))
            Value = (int)Math.Min(typed, int.MaxValue);
        ShowValue();
        if (HasFocus()) ReleaseFocus();
    }

    /// <summary>The amount being typed counts too (a buy pressed while typing takes it).</summary>
    public int Current()
    {
        if (!Editable) return _value;
        var digits = new string(Text.Where(char.IsDigit).ToArray());
        return digits.Length > 0 && long.TryParse(digits, out var typed) ? (int)Math.Clamp(typed, 1, _max) : _value;
    }

    private void ShowValue() => Text = _value.ToString("N0");
}
