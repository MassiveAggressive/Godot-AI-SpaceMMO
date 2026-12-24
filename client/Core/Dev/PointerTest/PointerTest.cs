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
/// in the log (<c>[PointerTest]</c> lines). With <c>--pointer-test=stop</c> it steers the same way, then lets go away
/// from the ship and logs every frame until the ship has stood still for a while: once it stops at its destination,
/// any move after that is a slide (<c>[PointerTest] SLIDE</c>; at the end a summary line). Added by
/// <see cref="Autopilot"/>.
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

    /// <summary>The "stop" scenario: steer, let go away from the ship, watch it stop.</summary>
    public bool StopTest { get; set; }
    private double StopReleaseAt => 2.5 + HoldSeconds;
    private double StopQuitAt => 7.0 + HoldSeconds;
    /// <summary>How much longer the button is held in the stop scenario (<c>--hold=</c> seconds).</summary>
    public double HoldSeconds { get; set; }
    /// <summary>How fast the pointer circles the ship in the stop scenario (rad/s; set by <c>--circle=</c>).</summary>
    public float CircleRate { get; set; } = 1.5f;
    /// <summary>A frame that hangs this long (ms) just before the release (<c>--hitch=</c>): the frame clock falls behind.</summary>
    public int HitchMs { get; set; }
    private bool _hitched;
    /// <summary>
    /// With <c>--click=px</c>: 0.3 s after the release, while the ship still flies, a short click this many pixels
    /// ahead of it on screen (the way a player stops it); the slide is watched after that click.
    /// </summary>
    public float ClickPixels { get; set; }
    private int _clickStep; // 0 not yet, 1 pressed, 2 released
    /// <summary>Every frame's shown position (and time) since the ship was told to stop.</summary>
    private readonly System.Collections.Generic.List<(double T, GameVector Position)> _track = [];
    private GameVector? _stoppedAt;
    private double _stoppedFor;
    private float _slide;
    private int _slides;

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

        if (StopTest)
        {
            RunStopTest(ship, now, t);
            return;
        }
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

    private void RunStopTest(ShipView ship, double now, double t)
    {
        // The pointer circles the ship while held, so the ship flies a curve (as a player steering it around).
        var offset = StartOffset.Rotated((float)Mathf.Min(t, StopReleaseAt) * CircleRate);
        var pointer = GetViewport().GetScreenTransform() * (Camera.UnprojectPosition(ship.GlobalPosition) + offset);
        if (!_pressed)
        {
            _pressed = true;
            _lastPosition = ship.GamePosition;
            Post(new InputEventMouseButton
            {
                ButtonIndex = MouseButton.Left, Pressed = true, Position = pointer, GlobalPosition = pointer,
                ButtonMask = MouseButtonMask.Left,
            });
        }
        else if (t < StopReleaseAt)
        {
            if (pointer.DistanceTo(_from) > 0.01f)
                Post(new InputEventMouseMotion { Position = pointer, GlobalPosition = pointer, ButtonMask = MouseButtonMask.Left });
        }
        else if (HitchMs > 0 && !_hitched)
        {
            _hitched = true;
            OS.DelayMsec(HitchMs);
        }
        else if (!_released)
        {
            _released = true;
            Post(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = pointer, GlobalPosition = pointer });
            GD.Print($"[PointerTest] release, ship {ship.GamePosition}, dest {ship.Destination}");
        }
        _from = pointer;
        if (_released && ClickPixels > 0 && _clickStep < 2 && t >= StopReleaseAt + 0.3)
        {
            var onScreen = Camera.UnprojectPosition(ship.GlobalPosition);
            var ahead = Camera.UnprojectPosition(WorldCoords.ToGodot(ship.Destination));
            var click = GetViewport().GetScreenTransform() * (onScreen + (ahead - onScreen).Normalized() * ClickPixels);
            _clickStep++;
            Post(new InputEventMouseButton
            {
                ButtonIndex = MouseButton.Left, Pressed = _clickStep == 1, Position = click, GlobalPosition = click,
                ButtonMask = _clickStep == 1 ? MouseButtonMask.Left : 0,
            });
            if (_clickStep == 1) GD.Print($"[PointerTest] click {ClickPixels} px ahead, ship {ship.GamePosition}");
            _stoppedFor = 0;
            _stoppedAt = null;
            return;
        }
        if (ClickPixels > 0 && _clickStep < 2) return; // watch only after the click

        // After the release: every frame, the step; once the ship stood still for 0.2 s, any move is a slide.
        var position = ship.GamePosition;
        var step = (position - _lastPosition).Length();
        _lastPosition = position;
        if (_released)
        {
            _track.Add((t, position));
            if (_stoppedAt is { } stopped)
            {
                var off = GameVector.Distance(position, stopped);
                if (step > 0.001f)
                {
                    _slides++;
                    _slide = Mathf.Max(_slide, off);
                    GD.Print($"[PointerTest] SLIDE t={t:F3} step={step:F3} off={off:F3} pos=({position.X:F3},{position.Y:F3}) dest=({ship.Destination.X:F3},{ship.Destination.Y:F3})");
                }
            }
            else if (step < 0.0005f && (_stoppedFor += GetProcessDeltaTime()) >= 0.2)
            {
                _stoppedAt = position;
                GD.Print($"[PointerTest] stopped t={t:F3} pos=({position.X:F3},{position.Y:F3}) dest=({ship.Destination.X:F3},{ship.Destination.Y:F3})");
            }
            else if (step >= 0.0005f) _stoppedFor = 0;
            if (now >= _nextLog)
            {
                _nextLog = now + 0.1;
                GD.Print($"[PointerTest] t={t:F2} pos=({position.X:F2},{position.Y:F2}) dest=({ship.Destination.X:F2},{ship.Destination.Y:F2}) step={step:F3}");
            }
        }
        if (t >= StopQuitAt)
        {
            GD.Print(_stoppedAt is null ? "[PointerTest] RESULT never stopped"
                : $"[PointerTest] RESULT slides={_slides} worst={_slide:F3} m");
            ReportTrack();
            GetTree().Quit();
        }
    }

    /// <summary>
    /// Whether, on its way to where it came to rest, the ship ever moved away from that point (a step back) or moved
    /// again after reaching it.
    /// </summary>
    private void ReportTrack()
    {
        if (_track.Count < 2) return;
        var rest = _track[^1].Position;
        var back = 0f;
        var backAt = 0.0;
        var arrived = -1.0;
        var after = 0f;
        for (var i = 1; i < _track.Count; i++)
        {
            var before = GameVector.Distance(_track[i - 1].Position, rest);
            var now = GameVector.Distance(_track[i].Position, rest);
            if (now - before > back)
            {
                back = now - before;
                backAt = _track[i].T;
            }
            if (arrived < 0 && now < 0.002f) arrived = _track[i].T;
            else if (arrived >= 0) after = Mathf.Max(after, now);
        }
        GD.Print($"[PointerTest] TRACK frames={_track.Count} worstStepBack={back:F4} m at t={backAt:F3} " +
                 $"reachedRest={arrived:F3} movedAfterReaching={after:F4} m");
    }

    private static void Post(InputEvent @event) => Input.ParseInputEvent(@event);
}
