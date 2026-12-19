using Godot;
using SpaceMMO.Client.Combat;
using SpaceMMO.Client.Net;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;
using GameVector = System.Numerics.Vector2;

namespace SpaceMMO.Client.Space;

/// <summary>
/// Turns pointer input in the space view into commands: press (or hold) on empty space to fly, click a ship to
/// lock onto it and click it again to open fire, wheel to zoom. Opening fire never moves the ship: the player keeps
/// flying it, and the ship turns its nose to the target (<see cref="ShipView"/>). Keys: Ctrl toggles laser fire
/// (when let go without another key or a click in between, so Ctrl shortcuts and Ctrl+click do not fire), Space
/// launches rockets, Escape drops the target (the quick bar's ammunition and rocket slots do the same on screen). The wheel zooms only over open space, never over a window
/// (a list scrolled to its end must not zoom the camera behind it).
/// <para>
/// While the button is held, the player's ship is steered toward the pointer every frame (a smooth curve), but the
/// server gets the target only every <see cref="HoldResendIntervalMs"/>; on release the last target is sent so both
/// end up at the same place. The direction is measured from the middle of the view, not from the ship. A press or
/// a held pointer on the player's own ship gives no course (see <see cref="PointerTarget"/>).
/// </para>
/// Touch arrives as mouse events (Godot's "emulate mouse from touch"), so one finger works the same way;
/// pinch zoom comes with the mobile phase. Uses unhandled input, so clicks on the HUD never move the ship.
/// </summary>
[GlobalClass]
public partial class SpaceInput : Node
{
    /// <summary>While the button is held, the target is sent to the server at most this often...</summary>
    private const double HoldResendIntervalMs = 100;
    /// <summary>...and only if it moved at least this far.</summary>
    private const float HoldResendMinDistance = 2f;
    /// <summary>While held, the ship's predicted course is redone when the target moved at least this far.</summary>
    private const float HoldSteerMinDistance = 0.05f;
    /// <summary>
    /// While held, the target is kept at least this many seconds of flight ahead of the ship, so the ship never
    /// reaches it and stops when the pointer is close to it.
    /// </summary>
    private const float HoldLeadSeconds = 0.4f;
    /// <summary>A held pointer closer than this to the middle of the view gives no direction.</summary>
    private const float MinHoldOffset = 0.5f;
    /// <summary>
    /// A press shorter than this is a click: the ship flies exactly to the clicked point and is never steered
    /// toward a lead target (at high speed that sent it tens of metres past the point).
    /// </summary>
    private const double HoldStartMs = 180;
    private const float ZoomStep = 1.15f;

    [Export] public SpaceCamera Camera { get; set; } = null!;
    [Export] public EntityManager Entities { get; set; } = null!;
    [Export] public PlayerCombat Combat { get; set; } = null!;

    private bool _held;
    private double _pressLocalMs;
    private bool _handCursor;
    private Vector2 _pointer;
    private double _lastSendLocalMs;
    private GameVector _lastSentTarget;
    private GameVector? _steerTarget; // latest target the ship was steered to while held
    private bool _ctrlClean; // Ctrl is down and nothing else was pressed since

    /// <summary>
    /// Watches Ctrl before anything else handles the input: a press of Ctrl alone, let go, toggles laser fire;
    /// any other key or button pressed meanwhile makes it a shortcut instead.
    /// </summary>
    public override void _Input(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventKey { Keycode: Key.Ctrl, Echo: false } ctrl:
                if (ctrl.Pressed) _ctrlClean = true;
                else if (_ctrlClean)
                {
                    _ctrlClean = false;
                    if (!Typing()) Combat.ToggleAttack();
                }
                break;
            case InputEventKey { Pressed: true }:
            case InputEventMouseButton { Pressed: true }:
                _ctrlClean = false;
                break;
        }
    }

    /// <summary>Whether a text box has the keyboard (chat, a window's field).</summary>
    private bool Typing() => GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit or SpinBox;

    public override void _UnhandledInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button:
                _pointer = button.Position;
                if (button.Pressed && Entities.PickAt(button.Position) is { } ship)
                {
                    Combat.OnShipClicked(ship.EntityId);
                    EndHold();
                }
                else if (button.Pressed && Entities.LootAt(button.Position) is { } loot
                         && NetworkClient.Instance.CurrentState == NetworkClient.State.InGame)
                {
                    // The ship flies right onto the box (or crystal); the server collects it there.
                    EndHold();
                    if (loot.OreId != 0) NetworkClient.Instance.Send(new CollectOrePacket(loot.OreId));
                    else NetworkClient.Instance.Send(new CollectLootPacket(loot.LootId));
                    Entities.PredictPlayerMove(loot.GamePosition);
                    LootBox.Claim(loot);
                    _lastSendLocalMs = NetworkClient.LocalNowMs;
                    _lastSentTarget = loot.GamePosition;
                }
                else if (button.Pressed)
                {
                    _held = true;
                    _pressLocalMs = NetworkClient.LocalNowMs;
                    _steerTarget = null;
                    if (PointerTarget(holding: false) is { } target) Send(target);
                }
                else EndHold();
                GetViewport().SetInputAsHandled();
                break;
            case InputEventKey { Keycode: Key.Space, Pressed: true, Echo: false }:
                Combat.LaunchRockets();
                GetViewport().SetInputAsHandled();
                break;
            case InputEventKey { Keycode: Key.Escape, Pressed: true, Echo: false }:
                Combat.ClearTarget();
                GetViewport().SetInputAsHandled();
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown }
                when GetViewport().GuiGetHoveredControl() is not null:
                GetViewport().SetInputAsHandled(); // over the interface: a window's list, not the camera
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp, Pressed: true }:
                Camera.Zoom(1f / ZoomStep);
                GetViewport().SetInputAsHandled();
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelDown, Pressed: true }:
                Camera.Zoom(ZoomStep);
                GetViewport().SetInputAsHandled();
                break;
            case InputEventMouseMotion motion:
                _pointer = motion.Position;
                break;
        }
    }

    public override void _Process(double delta)
    {
        UpdateCursor();
        if (!_held) return;
        if (!Input.IsMouseButtonPressed(MouseButton.Left))
        {
            EndHold(); // released outside the window
            return;
        }
        if (NetworkClient.LocalNowMs - _pressLocalMs < HoldStartMs) return; // still a click
        if (Entities.PlayerShip is { } ship) ship.Steering = true;
        if (PointerTarget(holding: true) is not { } target) return;

        // Steer locally every frame so the turn is one smooth curve...
        if (_steerTarget is not { } steered || GameVector.Distance(target, steered) >= HoldSteerMinDistance)
        {
            Entities.PredictPlayerMove(target);
            _steerTarget = target;
        }
        // ...and tell the server now and then.
        if (NetworkClient.LocalNowMs - _lastSendLocalMs >= HoldResendIntervalMs
            && GameVector.Distance(target, _lastSentTarget) >= HoldResendMinDistance)
            Send(target, predict: false);
    }

    /// <summary>A hand over what can be collected (not over the interface), as over a button.</summary>
    private void UpdateCursor()
    {
        var viewport = GetViewport();
        var hand = viewport.GuiGetHoveredControl() is null && Entities.LootAt(viewport.GetMousePosition()) is not null;
        if (hand == _handCursor) return;
        _handCursor = hand;
        Input.SetDefaultCursorShape(hand ? Input.CursorShape.PointingHand : Input.CursorShape.Arrow);
    }

    /// <summary>
    /// The button is up. After a hold the ship flies to the point under the pointer (the steering target ran ahead
    /// of it); when the pointer is on the ship itself, it keeps the course it was last steered on.
    /// </summary>
    private void EndHold()
    {
        if (Entities.PlayerShip is { } ship) ship.Steering = false;
        if (_held && _steerTarget is { } steered)
        {
            if (PointerTarget(holding: false) is { } pointed) Send(pointed);
            else if (steered != _lastSentTarget) Send(steered, predict: false);
        }
        _held = false;
        _steerTarget = null;
    }

    /// <summary>
    /// Where the pointer sends the ship, or null when it cannot (not in game, pointer off the plane, or on the
    /// player's own ship: there it never moves the ship, so a held course runs out and the ship stops).
    /// </summary>
    private GameVector? PointerTarget(bool holding)
    {
        if (NetworkClient.Instance.CurrentState != NetworkClient.State.InGame || Entities.PlayerShip is not { } ship)
            return null;
        if (Camera.ScreenToGround(_pointer) is not { } ground || Entities.IsOnPlayerShip(_pointer)) return null;

        var target = WorldCoords.ToGame(ground);
        if (holding)
        {
            // Measured from the camera's focus (right under the ship), so the direction stays put while the pointer does.
            var offset = target - WorldCoords.ToGame(Camera.Focus);
            var distance = offset.Length();
            if (distance < MinHoldOffset) return null;
            var lead = ship.MoveSpeed * HoldLeadSeconds;
            target = ship.GamePosition + offset / distance * Mathf.Max(distance, lead);
        }
        return WorldConfig.ClampToMap(target);
    }

    private void Send(GameVector target, bool predict = true)
    {
        NetworkClient.Instance.Send(new MoveToPacket(target.X, target.Y));
        if (predict) Entities.PredictPlayerMove(target);
        _lastSendLocalMs = NetworkClient.LocalNowMs;
        _lastSentTarget = target;
    }
}
