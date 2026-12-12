using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.World;
using GameVector = System.Numerics.Vector2;

namespace SpaceMMO.Client.Space;

/// <summary>
/// Shows one ship. Its position comes from a <see cref="MoveState"/> evaluated at the estimated server time.
/// When the course changes, the jump between the old and the new position is spread over a few frames
/// (<see cref="_errorOffset"/>) instead of snapping.
/// <para>
/// The player's own ship is predicted: a click starts moving it at once, and server courses that are older than
/// the latest click are skipped until the server catches up.
/// </para>
/// </summary>
[GlobalClass]
public partial class ShipView : Node3D
{
    /// <summary>A course change farther than this from the shown position snaps instead of smoothing.</summary>
    private const float SnapDistance = 30f;
    private const float ErrorDecayPerSecond = 8f;
    private const float TurnSharpness = 10f;
    private const float SameTargetTolerance = 0.5f;

    private static readonly Color PlayerColor = new(0.35f, 0.8f, 1f);
    private static readonly Color OtherColor = new(1f, 0.55f, 0.3f);

    /// <summary>Turns toward the direction of travel; the ship's 3D model goes under it.</summary>
    [Export] public Node3D Model { get; set; } = null!;
    [Export] public MeshInstance3D Hull { get; set; } = null!;
    [Export] public Label3D NameLabel { get; set; } = null!;

    public int EntityId { get; private set; }
    public bool IsPlayer { get; private set; }

    private MoveState _move;          // course being shown
    private MoveState _serverMove;    // latest course from the server
    private GameVector _errorOffset;
    private float _yaw;
    private GameVector? _predictedTarget;
    private double _predictionExpiresLocalMs;

    private static double ServerNow => NetworkClient.Instance.ServerNowMs;

    public void Setup(int entityId, string shipName, bool isPlayer, MoveState move)
    {
        EntityId = entityId;
        IsPlayer = isPlayer;
        Name = $"Ship{entityId}";
        NameLabel.Text = shipName;
        var color = isPlayer ? PlayerColor : OtherColor;
        Hull.MaterialOverride = new StandardMaterial3D
        {
            AlbedoColor = color,
            Metallic = 0.4f,
            Roughness = 0.5f,
            EmissionEnabled = true, // placeholder hull: keep it readable from any angle
            Emission = color,
            EmissionEnergyMultiplier = 0.35f,
        };

        _move = _serverMove = move;
        _errorOffset = GameVector.Zero;
        if (move.Direction != GameVector.Zero) _yaw = YawOf(move.Direction);
        UpdateTransform(0.0);
    }

    /// <summary>A course from the server (spawn update or move).</summary>
    public void SetServerMove(MoveState move)
    {
        _serverMove = move;

        if (_predictedTarget is { } predicted && NetworkClient.LocalNowMs < _predictionExpiresLocalMs
            && GameVector.Distance(move.To, predicted) > SameTargetTolerance)
            return; // answer to an older click; the answer to the latest one is on its way

        _predictedTarget = null;
        Adopt(move);
    }

    /// <summary>Starts flying toward <paramref name="target"/> before the server confirms it.</summary>
    public void PredictMoveTo(GameVector target, double confirmWithinMs)
    {
        var now = ServerNow;
        var clamped = WorldConfig.ClampToMap(target);
        _move = new MoveState(ShownPosition(now), clamped, ShipCatalog.Get(ShipType.Starter).Speed, (long)now);
        _errorOffset = GameVector.Zero;
        _predictedTarget = clamped;
        _predictionExpiresLocalMs = NetworkClient.LocalNowMs + confirmWithinMs;
    }

    public override void _Process(double delta)
    {
        // The server never confirmed the prediction (e.g. the command was dropped): follow the server.
        if (_predictedTarget is not null && NetworkClient.LocalNowMs >= _predictionExpiresLocalMs)
        {
            _predictedTarget = null;
            if (_move != _serverMove) Adopt(_serverMove);
        }

        _errorOffset *= Mathf.Exp(-ErrorDecayPerSecond * (float)delta);
        UpdateTransform(delta);
    }

    private void Adopt(MoveState move)
    {
        var now = ServerNow;
        var shown = ShownPosition(now);
        _move = move;
        _errorOffset = shown - move.PositionAt(now);
        if (_errorOffset.Length() > SnapDistance) _errorOffset = GameVector.Zero;
    }

    private GameVector ShownPosition(double serverNow) => _move.PositionAt(serverNow) + _errorOffset;

    private void UpdateTransform(double delta)
    {
        var now = ServerNow;
        Position = WorldCoords.ToGodot(ShownPosition(now));

        if (_move.IsMovingAt(now))
        {
            var weight = delta <= 0.0 ? 1f : 1f - Mathf.Exp(-TurnSharpness * (float)delta);
            _yaw = Mathf.LerpAngle(_yaw, YawOf(_move.Direction), weight);
        }
        Model.Rotation = new Vector3(0f, _yaw, 0f);
    }

    /// <summary>Yaw that points the model's forward (-Z) along a game-plane direction.</summary>
    private static float YawOf(GameVector direction) => Mathf.Atan2(-direction.X, -direction.Y);
}
