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
/// The ship always flies to the very point under the pointer, clicked or held. A press becomes a hold once the button
/// stays down for <see cref="HoldStartMs"/> or the pointer moves <see cref="HoldStartPixels"/>: then the ship is
/// steered toward the point under the pointer every frame (a smooth curve), the server gets it every
/// <see cref="HoldResendIntervalMs"/>, and on release the point under the pointer is sent so both end up there. A
/// press or a held pointer on the player's own ship gives no course (see <see cref="PointerTarget"/>); a held pointer
/// that came onto the ship stays on it until it is <see cref="LeaveShipAt"/> times the ship's size away.
/// Input is read after the ships and the camera have moved this frame: read in between, the ship showed one frame
/// of travel ahead of the camera, so near the ship the pointer flipped on and off it and the ship crept on in
/// small steps toward the pointer (and the point aimed at lagged a frame behind the pointer).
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
    /// <summary>A target that moved less than that is still sent after this long (ms).</summary>
    private const double HoldSettleResendMs = 250;
    /// <summary>While held, the ship's predicted course is redone when the target moved at least this far.</summary>
    private const float HoldSteerMinDistance = 0.05f;

    /// <summary>A press is a click until the button stays down this long (ms)...</summary>
    private const double HoldStartMs = 250;
    /// <summary>...or the pointer moves this far (px) with it down; then it is a hold.</summary>
    private const float HoldStartPixels = 12f;
    private const float ZoomStep = 1.15f;
    /// <summary>A held pointer on the ship counts as on it until this far out (relative to the ship's size).</summary>
    private const float LeaveShipAt = 1.2f;

    [Export] public SpaceCamera Camera { get; set; } = null!;
    [Export] public EntityManager Entities { get; set; } = null!;
    [Export] public PlayerCombat Combat { get; set; } = null!;
    /// <summary>Marks the point the ship was sent to (optional).</summary>
    [Export] public MoveGuide? Guide { get; set; }

    private bool _held;
    private double _pressLocalMs;
    private Vector2 _pressPointer;
    /// <summary>Whether the press became a hold (steering every frame).</summary>
    private bool _holding;
    private bool _handCursor;
    private Vector2 _pointer;
    private double _lastSendLocalMs;
    private GameVector _lastSentTarget;
    private GameVector? _steerTarget; // latest target the ship was steered to while held
    private bool _ctrlClean; // Ctrl is down and nothing else was pressed since
    private bool _pointerOnShip; // while held: the pointer is on the player's own ship

    public override void _Ready()
    {
        ProcessPriority = 105; // after the ships (0) and the camera (100), before the move guide (110)
    }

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
                    Guide?.Mark(loot.GamePosition);
                    LootBox.Claim(loot);
                    _lastSendLocalMs = NetworkClient.LocalNowMs;
                    _lastSentTarget = loot.GamePosition;
                }
                else if (button.Pressed)
                {
                    _held = true;
                    _holding = false;
                    _pressLocalMs = NetworkClient.LocalNowMs;
                    _pressPointer = button.Position;
                    _steerTarget = null;
                    _pointerOnShip = false;
                    if (PointerTarget() is { } target) Send(target);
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
        if (!_holding)
        {
            if (NetworkClient.LocalNowMs - _pressLocalMs < HoldStartMs && _pointer.DistanceTo(_pressPointer) < HoldStartPixels)
                return; // still a click: the ship flies to the clicked point
            _holding = true;
        }
        if (Entities.PlayerShip is { } ship) ship.Steering = true;
        if (PointerTarget() is not { } target)
        {
            // The pointer came onto the ship: the ship stops where it was last steered to. The server must end
            // there too, or once the prediction runs out the ship slides back to the last point it was sent.
            if (_steerTarget is { } last && last != _lastSentTarget) Send(last, predict: false);
            return;
        }

        // Steer locally every frame so the turn is one smooth curve...
        if (_steerTarget is not { } steered || GameVector.Distance(target, steered) >= HoldSteerMinDistance)
        {
            Entities.PredictPlayerMove(target);
            Guide?.Mark(target);
            _steerTarget = target;
        }
        // ...and tell the server now and then: when the point moved far enough, or, a little later, when it moved
        // at all (a pointer held still near the ship must not leave the server a little behind).
        var sinceSend = NetworkClient.LocalNowMs - _lastSendLocalMs;
        var moved = GameVector.Distance(target, _lastSentTarget);
        if ((sinceSend >= HoldResendIntervalMs && moved >= HoldResendMinDistance)
            || (sinceSend >= HoldSettleResendMs && moved > 0f))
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
        if (_held && _holding && _steerTarget is { } steered)
        {
            if (PointerTarget() is { } pointed) Send(pointed);
            else if (steered != _lastSentTarget) Send(steered, predict: false);
        }
        _held = false;
        _holding = false;
        _steerTarget = null;
    }

    /// <summary>
    /// The point under the pointer, where the ship goes, or null when there is none (not in game, pointer off the
    /// plane, or on the player's own ship: there it never moves the ship).
    /// </summary>
    private GameVector? PointerTarget()
    {
        if (NetworkClient.Instance.CurrentState != NetworkClient.State.InGame || Entities.PlayerShip is null) return null;
        _pointerOnShip = Entities.IsOnPlayerShip(_pointer, _held && _pointerOnShip ? LeaveShipAt : 1f);
        if (Camera.ScreenToGround(_pointer) is not { } ground || _pointerOnShip) return null;
        return WorldConfig.ClampToMap(WorldCoords.ToGame(ground));
    }

    private void Send(GameVector target, bool predict = true)
    {
        NetworkClient.Instance.Send(new MoveToPacket(target.X, target.Y));
        if (predict) Entities.PredictPlayerMove(target);
        Guide?.Mark(target);
        _lastSendLocalMs = NetworkClient.LocalNowMs;
        _lastSentTarget = target;
    }
}
