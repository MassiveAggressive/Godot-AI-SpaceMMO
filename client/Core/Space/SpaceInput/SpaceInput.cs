using Godot;
using SpaceMMO.Client.Combat;
using SpaceMMO.Client.Net;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;
using GameVector = System.Numerics.Vector2;

namespace SpaceMMO.Client.Space;

/// <summary>
/// Turns pointer input in the space view into commands: press (or hold) on empty space to fly, click a ship to
/// lock onto it and click it again to open fire, wheel to zoom. Keys: Space toggles firing, Escape drops the
/// target (both also have HUD buttons).
/// Touch arrives as mouse events (Godot's "emulate mouse from touch"), so one finger works the same way;
/// pinch zoom comes with the mobile phase. Uses unhandled input, so clicks on the HUD never move the ship.
/// </summary>
[GlobalClass]
public partial class SpaceInput : Node
{
    /// <summary>While the button is held, the target is resent at most this often...</summary>
    private const double HoldResendIntervalMs = 100;
    /// <summary>...and only if it moved at least this far.</summary>
    private const float HoldResendMinDistance = 2f;
    /// <summary>
    /// While held, the target is kept at least this many seconds of flight ahead of the ship, so the ship never
    /// reaches it and stops between two resends when the pointer is close to it.
    /// </summary>
    private const float HoldLeadSeconds = 0.4f;
    /// <summary>A held pointer this close to the ship gives no direction: the ship keeps its course.</summary>
    private const float HoldDeadZone = 1.5f;
    private const float ZoomStep = 1.15f;

    [Export] public SpaceCamera Camera { get; set; } = null!;
    [Export] public EntityManager Entities { get; set; } = null!;
    [Export] public PlayerCombat Combat { get; set; } = null!;

    private bool _held;
    private Vector2 _pointer;
    private double _lastSendLocalMs;
    private GameVector _lastSentTarget;

    public override void _UnhandledInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button:
                _pointer = button.Position;
                if (button.Pressed && Entities.PickAt(button.Position) is { } ship)
                {
                    Combat.OnShipClicked(ship.EntityId);
                    _held = false;
                }
                else
                {
                    _held = button.Pressed;
                    if (button.Pressed) SendMove(force: true, holding: false);
                }
                GetViewport().SetInputAsHandled();
                break;
            case InputEventKey { Keycode: Key.Space, Pressed: true, Echo: false }:
                Combat.ToggleAttack();
                GetViewport().SetInputAsHandled();
                break;
            case InputEventKey { Keycode: Key.Escape, Pressed: true, Echo: false }:
                Combat.ClearTarget();
                GetViewport().SetInputAsHandled();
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
        if (!_held) return;
        if (!Input.IsMouseButtonPressed(MouseButton.Left))
        {
            _held = false; // released outside the window
            return;
        }
        if (NetworkClient.LocalNowMs - _lastSendLocalMs >= HoldResendIntervalMs)
            SendMove(force: false, holding: true);
    }

    private void SendMove(bool force, bool holding)
    {
        var net = NetworkClient.Instance;
        if (net.CurrentState != NetworkClient.State.InGame || Entities.PlayerShip is not { } ship) return;
        if (Camera.ScreenToGround(_pointer) is not { } ground) return;

        var target = WorldCoords.ToGame(ground);
        if (holding)
        {
            var from = ship.GamePosition;
            var offset = target - from;
            var distance = offset.Length();
            if (distance < HoldDeadZone) return;
            var lead = ship.Stats.Speed * HoldLeadSeconds;
            if (distance < lead) target = from + offset / distance * lead;
        }
        target = WorldConfig.ClampToMap(target);
        if (!force && GameVector.Distance(target, _lastSentTarget) < HoldResendMinDistance) return;

        net.Send(new MoveToPacket(target.X, target.Y));
        Entities.PredictPlayerMove(target);
        _lastSendLocalMs = NetworkClient.LocalNowMs;
        _lastSentTarget = target;
    }
}
