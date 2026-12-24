using System;
using Godot;

namespace SpaceMMO.Client.UI;

/// <summary>
/// One square of the <see cref="QuickBar"/>: a slot of the bar (with its key in the corner), or an action in the
/// open palette (<see cref="Index"/> -1). It draws the action's icon, its mark and what is left of it; a lit frame
/// shows the loaded ammunition, a red one firing with it. The chosen rockets' slot shows small round boxes on a circle
/// round its middle, one per launcher, full once it is loaded (<see cref="SetCharge"/>). A press (released over it) uses it; actions are dragged
/// from the palette onto the bar, between slots, and off the bar to empty a slot.
/// </summary>
[GlobalClass]
public partial class QuickSlot : Control
{
    private static readonly Color FiringColor = new(1f, 0.35f, 0.25f);

    /// <summary>The slot's place on the bar, or -1 in the palette.</summary>
    public int Index { get; private set; } = -1;
    public QuickAction? Action { get; private set; }
    /// <summary>Whether the action may be dragged out (bar slots only while the palette is open; weapons always, to group them).</summary>
    public bool DragEnabled { get; set; }

    public event Action<QuickSlot>? Used;
    /// <summary>A right press: the bar empties the slot (in the palette a quick purchase is removed); weapons open their menu.</summary>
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
    private int _loaded;
    private bool _dim;
    /// <summary>A weapon is being dragged and would join the one here.</summary>
    private bool _joins;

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
        if (action != Action)
        {
            _boxes = 0;
            _dim = false;
        }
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

    /// <summary>The boxes in the middle: <paramref name="boxes"/> of them (0 for none); a bit of <paramref name="loaded"/> each, set when full.</summary>
    public void SetCharge(int boxes, int loaded)
    {
        if (boxes == _boxes && loaded == _loaded) return;
        _boxes = boxes;
        _loaded = loaded;
        QueueRedraw();
    }

    /// <summary>Dim: the action cannot be used now (a weapon the ship's power does not feed).</summary>
    public void SetDim(bool dim)
    {
        if (dim == _dim) return;
        _dim = dim;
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
        var border = _joins ? UiStyle.Good
            : _firing ? FiringColor
            : _lit ? UiStyle.Amber
            : _hovered ? UiStyle.Accent
            : UiStyle.CellEdge;
        var back = Action is null ? UiStyle.CellEmpty : _hovered ? UiStyle.Cell.Lightened(0.08f) : UiStyle.Cell;
        DrawStyleBox(UiStyle.Box(back, border, 1, 0), rect);

        var font = GetThemeDefaultFont();
        if (Action is not null)
        {
            if (Action.Icon is { } icon)
            {
                var side = Size.X * (Action.Formation is null ? 0.5f : 0.84f); // a formation's dots need room
                DrawTextureRect(icon, new Rect2((Size - new Vector2(side, side)) / 2f - new Vector2(0, 2), new Vector2(side, side)),
                    false, _dim ? Action.Tint with { A = 0.3f } : Action.Tint);
            }
            DrawString(font, new Vector2(3, 11), Action.Badge, HorizontalAlignment.Left, -1, Action.Badge.Length > 3 ? 9 : 10,
                _dim ? UiStyle.TextDim : UiStyle.Amber);
            DrawCharge();
            if (_count.Length > 0)
                DrawString(font, new Vector2(3, Size.Y - 3), _count, HorizontalAlignment.Left, Size.X - 14, 9, UiStyle.Text);
        }
        if (_keyText.Length > 0)
            DrawString(font, new Vector2(0, Size.Y - 3), _keyText, HorizontalAlignment.Right, Size.X - 3, 9, UiStyle.TextDim);
    }

    /// <summary>
    /// The boxes, small circles on a circle round the slot's centre: the first at the top and the others every 360°/n
    /// clockwise (2: top and bottom, 3: a triangle, 4: a diamond). Full once the launcher is loaded, empty before: no
    /// filling up. More than eight (large ships) are a little smaller and farther out.
    /// </summary>
    private void DrawCharge()
    {
        if (_boxes <= 0) return;
        var boxRadius = _boxes > 8 ? 2.1f : 2.6f;
        var radius = _boxes > 8 ? 10f : 8f;
        var centre = Size / 2f - new Vector2(0f, 2f); // clear of the count at the bottom
        for (var i = 0; i < _boxes; i++)
        {
            var angle = -Mathf.Pi / 2f + i * Mathf.Tau / _boxes;
            // A single one stands at the right, clear of the weapon's name.
            var at = _boxes == 1
                ? new Vector2(Size.X - 6f, Size.Y / 2f)
                : centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            DrawCircle(at, boxRadius, (_loaded & (1 << i)) != 0 ? UiStyle.Amber : new Color(0f, 0f, 0f, 0.75f), true, -1f, true);
            DrawArc(at, boxRadius, 0f, Mathf.Tau, 16, UiStyle.Edge with { A = 0.6f }, 0.6f, true);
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
            case MouseButton.Right when button.Pressed && (Index < 0 || Action is not null):
                Cleared?.Invoke(this);
                AcceptEvent();
                break;
        }
    }

    public override Variant _GetDragData(Vector2 atPosition)
    {
        if (Action is null || !(DragEnabled || IsWeapons)) return default;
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

    public override bool _CanDropData(Vector2 atPosition, Variant data) =>
        Index >= 0 && Dragged(data) is not null;

    private bool IsWeapons => Action is { Weapons.Count: > 0 };

    public override void _DropData(Vector2 atPosition, Variant data)
    {
        if (Dragged(data) is { } dragged) Dropped?.Invoke(this, dragged.Id, dragged.From);
    }

    public override void _Notification(int what)
    {
        if (what is not (int)NotificationDragBegin and not (int)NotificationDragEnd) return;
        // While a weapon is dragged, the slots it would make a group with are framed.
        var joins = what == NotificationDragBegin && Index >= 0 && IsWeapons && !_dragging
                    && Dragged(GetViewport().GuiGetDragData()) is { } dragged && QuickAction.Find(dragged.Id) is { Weapons.Count: > 0 };
        if (joins != _joins)
        {
            _joins = joins;
            QueueRedraw();
        }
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
