using System;
using Godot;

namespace SpaceMMO.Client.UI;

/// <summary>
/// One square of the <see cref="QuickBar"/>: a slot of the bar (with its key in the corner), or an action in the
/// open palette (<see cref="Index"/> -1). It draws the action's icon, its mark and what is left of it; a lit frame
/// shows the loaded ammunition, a red one firing with it. A launcher's slot shows boxes on a circle round its middle,
/// one per rocket it fires at once, filling as they load (<see cref="SetCharge"/>). A press (released over it) uses it; actions are dragged
/// from the palette onto the bar, between slots, and off the bar to empty a slot.
/// </summary>
[GlobalClass]
public partial class QuickSlot : Control
{
    private static readonly Color Back = new(0.07f, 0.09f, 0.13f, 0.95f);
    private static readonly Color EmptyBack = new(0.04f, 0.05f, 0.07f, 0.85f);
    private static readonly Color FiringColor = new(1f, 0.35f, 0.25f);

    /// <summary>The slot's place on the bar, or -1 in the palette.</summary>
    public int Index { get; private set; } = -1;
    public QuickAction? Action { get; private set; }
    /// <summary>Whether the action may be dragged out (bar slots only while the palette is open).</summary>
    public bool DragEnabled { get; set; }

    public event Action<QuickSlot>? Used;
    /// <summary>A right press: the bar empties the slot (in the palette: a quick purchase is removed).</summary>
    public event Action<QuickSlot>? Cleared;
    /// <summary>An action was dropped here: its id and the slot it came from (-1 from the palette).</summary>
    public event Action<QuickSlot, string, int>? Dropped;
    /// <summary>The action was dragged from this slot and let go somewhere that does not take it.</summary>
    public event Action<QuickSlot>? DraggedOff;

    private string _keyText = "";
    private string _count = "";
    private bool _lit;
    private bool _firing;
    private bool _hovered;
    private bool _dragging;
    private int _boxes;
    private float _charge;

    public static QuickSlot Create(int index, string keyText)
    {
        var slot = new QuickSlot { Index = index, _keyText = keyText };
        slot.CustomMinimumSize = new Vector2(WindowBar.ButtonSize, WindowBar.ButtonSize);
        slot.MouseFilter = MouseFilterEnum.Stop;
        slot.MouseDefaultCursorShape = CursorShape.PointingHand;
        return slot;
    }

    /// <summary>The key shown in the corner and the tooltip (the player can change it in the settings).</summary>
    public void SetKeyText(string keyText)
    {
        if (_keyText == keyText) return;
        _keyText = keyText;
        SetAction(Action);
    }

    public void SetAction(QuickAction? action)
    {
        if (action != Action) _boxes = 0;
        Action = action;
        TooltipText = action is null
            ? Index >= 0 ? $"Boş slot ({_keyText})" : ""
            : Index >= 0 ? $"{action.Name} ({_keyText})" : action.Name;
        QueueRedraw();
    }

    /// <summary>What the slot shows of its action's state: what is left, loaded, firing.</summary>
    public void SetState(string count, bool lit, bool firing)
    {
        if (count == _count && lit == _lit && firing == _firing) return;
        _count = count;
        _lit = lit;
        _firing = firing;
        QueueRedraw();
    }

    /// <summary>
    /// The boxes in the middle: <paramref name="boxes"/> of them (0 for none), <paramref name="charge"/> of them full
    /// (2.4: two full and the third 40%).
    /// </summary>
    public void SetCharge(int boxes, float charge)
    {
        charge = Mathf.Clamp(charge, 0f, boxes);
        if (boxes == _boxes && Mathf.Abs(charge - _charge) < 0.01f) return;
        _boxes = boxes;
        _charge = charge;
        QueueRedraw();
    }

    public override void _Ready()
    {
        MouseEntered += OnMouseEntered;
        MouseExited += OnMouseExited;
    }

    private void OnMouseEntered()
    {
        _hovered = true;
        QueueRedraw();
    }

    private void OnMouseExited()
    {
        _hovered = false;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var rect = new Rect2(Vector2.Zero, Size);
        var border = _firing ? FiringColor
            : _lit ? UiStyle.Amber
            : _hovered ? UiStyle.Accent
            : UiStyle.Edge with { A = 0.55f };
        var back = Action is null ? EmptyBack : _hovered ? Back.Lightened(0.08f) : Back;
        DrawStyleBox(UiStyle.Box(back, border, _lit || _firing ? 2 : 1, 0), rect);

        var font = GetThemeDefaultFont();
        if (Action is not null)
        {
            if (Action.Icon is { } icon)
            {
                var side = Size.X * (Action.Formation is null ? 0.5f : 0.84f); // a formation's dots need room
                DrawTextureRect(icon, new Rect2((Size - new Vector2(side, side)) / 2f - new Vector2(0, 2), new Vector2(side, side)),
                    false, Action.Tint);
            }
            DrawString(font, new Vector2(3, 11), Action.Badge, HorizontalAlignment.Left, -1, 10, UiStyle.Amber);
            DrawCharge();
            if (_count.Length > 0)
                DrawString(font, new Vector2(3, Size.Y - 3), _count, HorizontalAlignment.Left, Size.X - 14, 9, UiStyle.Text);
        }
        if (_keyText.Length > 0)
            DrawString(font, new Vector2(0, Size.Y - 3), _keyText, HorizontalAlignment.Right, Size.X - 3, 9, UiStyle.TextDim);
    }

    /// <summary>
    /// The boxes on a circle round the slot's centre, the first at the top and the others every 360°/n clockwise (2: top
    /// and bottom, 3: a triangle, 4: a diamond); each fills from the bottom as its rocket loads. Same size for any count.
    /// </summary>
    private void DrawCharge()
    {
        if (_boxes <= 0) return;
        const float side = 5f;
        const float radius = 8f;
        var centre = Size / 2f - new Vector2(0f, 2f); // clear of the count at the bottom
        for (var i = 0; i < _boxes; i++)
        {
            var angle = -Mathf.Pi / 2f + i * Mathf.Tau / _boxes;
            var at = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            var box = new Rect2(at - new Vector2(side, side) / 2f, new Vector2(side, side));
            DrawRect(box, new Color(0f, 0f, 0f, 0.75f));
            var fill = Mathf.Clamp(_charge - i, 0f, 1f);
            if (fill > 0f)
                DrawRect(new Rect2(box.Position.X, box.End.Y - side * fill, side, side * fill),
                    fill >= 1f ? UiStyle.Amber : UiStyle.Amber with { A = 0.45f });
            DrawRect(box, UiStyle.Edge, false, 1f);
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton button) return;
        switch (button.ButtonIndex)
        {
            // On release, so that dragging an action away does not use it.
            case MouseButton.Left when !button.Pressed && new Rect2(Vector2.Zero, Size).HasPoint(button.Position):
                if (Action is not null) Used?.Invoke(this);
                AcceptEvent();
                break;
            case MouseButton.Right when button.Pressed && Action is not null
                                        && (Index >= 0 || Action.Category == QuickCategory.QuickBuy):
                Cleared?.Invoke(this);
                AcceptEvent();
                break;
        }
    }

    public override Variant _GetDragData(Vector2 atPosition)
    {
        if (Action is null || !DragEnabled) return default;
        var preview = new TextureRect
        {
            Texture = Action.Icon,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Size = new Vector2(30, 30),
            Position = new Vector2(-15, -15),
            Modulate = Action.Tint with { A = 0.85f },
        };
        var holder = new Control();
        holder.AddChild(preview);
        SetDragPreview(holder);
        _dragging = true;
        return new Godot.Collections.Dictionary { ["quick"] = Action.Id, ["from"] = Index };
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data) => Index >= 0 && Dragged(data) is not null;

    public override void _DropData(Vector2 atPosition, Variant data)
    {
        if (Dragged(data) is { } dragged) Dropped?.Invoke(this, dragged.Id, dragged.From);
    }

    public override void _Notification(int what)
    {
        if (what != NotificationDragEnd || !_dragging) return;
        _dragging = false;
        if (!GetViewport().GuiIsDragSuccessful()) DraggedOff?.Invoke(this);
    }

    /// <summary>The action id and source slot in drag data made by <see cref="_GetDragData"/>.</summary>
    private static (string Id, int From)? Dragged(Variant data) =>
        data.VariantType == Variant.Type.Dictionary && data.AsGodotDictionary() is { } dict && dict.ContainsKey("quick")
            ? (dict["quick"].AsString(), dict["from"].AsInt32())
            : null;
}
