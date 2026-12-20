using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Space;
using GameVector = System.Numerics.Vector2;

namespace SpaceMMO.Client.Dev;

/// <summary>
/// Test helper: with <c>--pointer-test</c> (debug builds) plays a held mouse press with synthetic input events, the
/// way a player steers: presses <see cref="StartOffset"/> pixels beside the ship and holds the pointer there (the ship
/// chases it), then moves it onto the ship and keeps holding, then lets go. Logs the ship's shown position, where it
/// heads and how far it moved toward or away from the pointer every 50 ms, so a stop, a creep or a slide back shows
/// in the log (<c>[PointerTest]</c> lines). Added by <see cref="Autopilot"/>.
/// </summary>
public partial class PointerTest : Node
{
    private static readonly Vector2 StartOffset = new(220f, 40f);
    /// <summary>Where the pointer ends up, relative to the ship's middle on screen (on the ship).</summary>
    private static readonly Vector2 EndOffset = new(18f, 10f);
    private const double ChaseUntil = 1.5;
    private const double MoveUntil = 2.0;
    private const double ReleaseAt = 6.0;
    private const double QuitAt = 8.0;

    public EntityManager Entities { get; set; } = null!;
    public SpaceCamera Camera { get; set; } = null!;

    private double? _startedAt;
    private bool _pressed;
    private bool _released;
    private Vector2 _from;
    private Vector2 _to;
    private double _nextLog;
    private GameVector _lastPosition;
    private GameVector _direction;

    public override void _Ready() => ProcessPriority = 104; // after the camera, just before the input reads the pointer

    public override void _Process(double delta)
    {
        if (NetworkClient.Instance.CurrentState != NetworkClient.State.InGame || Entities.PlayerShip is not { } ship) return;
        var now = Time.GetTicksMsec() / 1000.0;
        _startedAt ??= now + 1.5; // let the scene settle first
        var t = now - _startedAt.Value;
        if (t < 0) return;

        var shipOnScreen = Camera.UnprojectPosition(ship.GlobalPosition);
        Vector2 pointer;
        if (t < ChaseUntil) pointer = shipOnScreen + StartOffset;
        else if (t < MoveUntil)
        {
            var share = (float)((t - ChaseUntil) / (MoveUntil - ChaseUntil));
            pointer = (shipOnScreen + StartOffset).Lerp(shipOnScreen + EndOffset, share);
        }
        else pointer = shipOnScreen + EndOffset;

        // Input events come in window coordinates; the pointer above is in the viewport's.
        var viewportPointer = pointer;
        pointer = GetViewport().GetScreenTransform() * pointer;

        if (!_pressed)
        {
            _pressed = true;
            _lastPosition = ship.GamePosition;
            Post(new InputEventMouseButton
            {
                ButtonIndex = MouseButton.Left, Pressed = true, Position = pointer, GlobalPosition = pointer,
                ButtonMask = MouseButtonMask.Left,
            });
            GD.Print($"[PointerTest] press at {pointer}, ship {ship.GamePosition}");
        }
        else if (t < ReleaseAt)
        {
            // A real held pointer that does not move sends no events; one that moves does. Send one whenever the
            // pointer's screen point changes (it follows the ship on screen while chasing).
            if (pointer.DistanceTo(_from) > 0.01f)
                Post(new InputEventMouseMotion { Position = pointer, GlobalPosition = pointer, ButtonMask = MouseButtonMask.Left });
        }
        else if (!_released)
        {
            _released = true;
            Post(new InputEventMouseButton
            {
                ButtonIndex = MouseButton.Left, Pressed = false, Position = pointer, GlobalPosition = pointer,
            });
            GD.Print($"[PointerTest] release at {pointer}");
        }
        _from = pointer;

        if (now >= _nextLog)
        {
            _nextLog = now + 0.05;
            var position = ship.GamePosition;
            var step = position - _lastPosition;
            if (t < ChaseUntil && step.LengthSquared() > 0.01f) _direction = GameVector.Normalize(step);
            var along = GameVector.Dot(step, _direction);
            var phase = t < ChaseUntil ? "chase" : t < MoveUntil ? "move" : t < ReleaseAt ? "hold" : "released";
            var seen = GetViewport().GetMousePosition();
            GD.Print($"[PointerTest] t={t:F2} {phase} aim={viewportPointer.X:F0},{viewportPointer.Y:F0} seen={seen.X:F0},{seen.Y:F0} " +
                     $"onShip={Entities.IsOnPlayerShip(viewportPointer)} pos=({position.X:F2},{position.Y:F2}) " +
                     $"dest=({ship.Destination.X:F2},{ship.Destination.Y:F2}) step={step.Length():F2} along={along:F2}");
            _lastPosition = position;
        }
        if (t >= QuitAt) GetTree().Quit();
    }

    private static void Post(InputEvent @event) => Input.ParseInputEvent(@event);
}
