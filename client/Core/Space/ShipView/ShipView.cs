using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;
using GameVector = System.Numerics.Vector2;

namespace SpaceMMO.Client.Space;

/// <summary>
/// Shows one ship: model, name, hull and shield bars, selection ring. Its position comes from a
/// <see cref="MoveState"/> evaluated at the estimated server time. When the course changes, the jump between the
/// old and the new position is spread over a few frames (<see cref="_errorOffset"/>) instead of snapping.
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
    // Turning: the heading chases the course quickly, like the reference footage: a sharp turn swings most of the
    // way within about a quarter of a second, and while the course keeps changing (button held and circled) the
    // nose trails it by about a tenth of a second.
    /// <summary>Turn rate per radian of heading still to turn (1/s), until <see cref="MaxTurnRate"/>.</summary>
    private const float TurnGain = 12f;
    /// <summary>Fastest turn, rad/s (about 1000°/s).</summary>
    private const float MaxTurnRate = 17f;
    /// <summary>How quickly the turn rate follows its target (1/s).</summary>
    private const float TurnRateSharpness = 40f;

    // Banking: a clear lean into the turn. It is full from a moderate turn rate on (so even a short, quick turn
    // shows it) and levels out again within about a fifth of a second after the turn.
    private const float MaxBank = 0.35f;         // ~20°
    /// <summary>Turn rate (rad/s) from which the ship leans by the full <see cref="MaxBank"/>.</summary>
    private const float FullBankTurnRate = 2.5f;
    /// <summary>Lean per share of the speed that goes sideways; from about two thirds sideways the lean is full.</summary>
    private const float SlideBankGain = 1.5f;
    private const float BankStiffness = 22f;     // natural frequency, rad/s
    private const float BankDamping = 0.85f;     // just under critical: settles without visible sway
    private const float MaxStep = 1f / 60f;      // integrate in small steps so a slow frame stays stable
    private const float SameTargetTolerance = 0.5f;
    // Idle sway: a ship standing still bobs and rocks gently (each ship on its own beat), and settles while it flies.
    private const float IdleBobHeight = 0.15f;       // m
    private const float IdleRollAmplitude = 0.045f;  // rad, ~2.5°
    private const float IdlePitchAmplitude = 0.03f;  // rad, ~1.7°
    private const float IdleBlendSharpness = 2.5f;   // how fast the sway comes and goes
    /// <summary>
    /// Bars and name have their designed size seen from this far; closer they shrink so they keep their size on
    /// screen (otherwise zooming in made the name huge and pushed the bars off the screen).
    /// </summary>
    private const float LabelReferenceDistance = 69f;
    /// <summary>Gap between the hull's edge and the bars above it / the name below it, at the reference distance.</summary>
    private const float BarsGap = 1.2f;
    private const float NameGap = 0.5f;
    private const float HullHalfHeight = 1f;
    /// <summary>Full width of a bar fill, in meters (matches the fill quads in the scene).</summary>
    private const float BarWidth = 6f;

    private static readonly Color PlayerColor = new(0.35f, 0.8f, 1f);
    private static readonly Color OtherPlayerColor = new(0.55f, 1f, 0.55f);
    private static readonly Color DrifterColor = new(0.95f, 0.8f, 0.3f);
    private static readonly Color MarauderColor = new(1f, 0.3f, 0.25f);
    private static readonly Color LancerColor = new(0.45f, 0.65f, 1f);
    private static readonly Color BastionColor = new(0.7f, 0.55f, 1f);
    private static readonly Color SelectedColor = new(1f, 1f, 1f, 0.85f);
    /// <summary>Names of the player's group members (also on the minimap).</summary>
    public static readonly Color GroupColor = new(1f, 0.5f, 0.9f);
    private static readonly Color AttackingColor = new(1f, 0.2f, 0.15f, 0.95f);

    /// <summary>Turns toward the direction of travel (or the ship it fires on); the ship's 3D model goes under it.</summary>
    [Export] public Node3D Model { get; set; } = null!;
    [Export] public MeshInstance3D Hull { get; set; } = null!;
    [Export] public Label3D NameLabel { get; set; } = null!;
    /// <summary>The hull and shield bars: kept facing the camera, above the ship on screen.</summary>
    [Export] public Node3D Bars { get; set; } = null!;
    [Export] public MeshInstance3D SelectionRing { get; set; } = null!;
    [Export] public Node3D HullBarFill { get; set; } = null!;
    [Export] public Node3D ShieldBarFill { get; set; } = null!;

    /// <summary>
    /// 3D model of the starter ship (imported .glb: nose toward -Z, origin at its center, real size in metres).
    /// Ship types without a model show the placeholder <see cref="Hull"/>.
    /// </summary>
    [Export] public PackedScene? StarterModel { get; set; }

    public int EntityId { get; private set; }
    public EntityKind Kind { get; private set; }
    /// <summary>The pilot's faction; 0 for NPCs.</summary>
    public Faction Faction { get; private set; }
    public ShipType Type { get; private set; }
    public ShipStats Stats { get; private set; } = ShipCatalog.Get(ShipType.Starter);
    public string ShipName { get; private set; } = "";
    /// <summary>The pilot's clan tag, shown before its name; empty when none.</summary>
    public string ClanTag { get; private set; } = "";
    /// <summary>A member of the player's group (shown in the group color).</summary>
    public bool IsGroupMember { get; private set; }
    public bool IsPlayer { get; private set; }
    /// <summary>
    /// The player holds the button and steers the ship every frame: server courses (sent only now and then) are
    /// not adopted until the button is released.
    /// </summary>
    public bool Steering { get; set; }
    public int HullPoints { get; private set; }
    /// <summary>
    /// A ship this one keeps its nose on, whichever way it flies (the player's target while firing on it).
    /// </summary>
    public ShipView? FaceTarget { get; set; }
    /// <summary>Rough radius of the ship's body in metres, for picking it with the pointer.</summary>
    public float Radius => 4.5f * ScaleFor(Type);
    public int ShieldPoints { get; private set; }

    private MoveState _move;          // course being shown
    private MoveState _serverMove;    // latest course from the server
    private GameVector _errorOffset;
    private float _yaw;
    private float _yawRate;      // rad/s, positive = turning left (counter-clockwise seen from above)
    private float _bank;         // rad, roll about the ship's forward axis; positive = right wing up
    private float _bankVelocity;
    private float _idle;          // 0 flying .. 1 standing: how much of the idle sway shows
    private float _idlePhase;     // seconds; spreads the ships' sway apart
    private GameVector? _predictedTarget;
    private double _predictionExpiresLocalMs;
    private StandardMaterial3D? _ringMaterial;
    private Node3D? _model;
    private PackedScene? _modelOverride;
    private DroneFormation? _drones;
    private ShipView? _shotTarget;            // the ship this one last fired on...
    private double _faceShotTargetUntilLocalMs; // ...and until when it keeps facing it
    /// <summary>How long a ship keeps facing the ship it fired on (they fire about once a second).</summary>
    private const double FaceShotTargetMs = 1500;

    private static double ServerNow => NetworkClient.Instance.FrameServerMs;

    /// <summary>Where the ship is shown right now, on the game plane.</summary>
    public GameVector GamePosition => ShownPosition(ServerNow);

    /// <summary>Where the ship is heading (its own position when it stands still).</summary>
    public GameVector Destination => _move.To;

    public void Setup(EntitySpawnPacket spawn, bool isPlayer)
    {
        EntityId = spawn.EntityId;
        Kind = spawn.Kind;
        Faction = spawn.Faction;
        ShipName = spawn.Name;
        IsPlayer = isPlayer;
        Name = $"Ship{spawn.EntityId}";
        _idlePhase = (float)((uint)spawn.EntityId * 2654435761u % 10_000u) / 10_000f * 30f;
        SetLook(spawn.ShipType, spawn.MaxHull, spawn.MaxShield);

        ClanTag = spawn.ClanTag;
        UpdateNameLabel();

        _ringMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = SelectedColor,
        };
        SelectionRing.MaterialOverride = _ringMaterial;
        SelectionRing.Visible = false;

        SetHealth(spawn.Hull, spawn.Shield);
        SetDrones(spawn.Drones);

        _move = _serverMove = spawn.Move;
        _errorOffset = GameVector.Zero;
        if (spawn.Move.Direction != GameVector.Zero) _yaw = YawOf(spawn.Move.Direction);
        _yawRate = _bank = _bankVelocity = 0f;
        UpdateTransform(0.0);
    }

    /// <summary>Another ship type or other maximums (a player changed ship or equipment).</summary>
    public void ApplyChange(ShipChangedPacket change)
    {
        SetLook(change.ShipType, change.MaxHull, change.MaxShield);
        SetHealth(change.Hull, change.Shield);
        SetDrones(change.Drones);
    }

    /// <summary>The ship's drones (<see cref="DroneLook"/>), flying in formation around it.</summary>
    private void SetDrones(int look)
    {
        var drones = DroneLook.Unpack(look);
        if (drones.Count == 0 && _drones is null) return;
        if (_drones is null)
        {
            _drones = new DroneFormation { Name = "Drones" };
            AddChild(_drones);
        }
        _drones.SetDrones(drones, _idlePhase);
    }

    /// <summary>The player's own ship: all its values, worked out from its hangar.</summary>
    public void SetOwnStats(ShipStats stats)
    {
        Stats = stats;
        SetHealth(HullPoints, ShieldPoints);
    }

    private void SetLook(ShipType type, int maxHull, int maxShield)
    {
        Type = type;
        var catalog = ShipCatalog.IsKnown(type) ? ShipCatalog.Get(type) : ShipCatalog.Get(ShipType.Starter);
        Stats = catalog with { MaxHull = maxHull, MaxShield = maxShield };
        ApplyModel();
    }

    private void ApplyModel()
    {
        var type = Type;
        _model?.QueueFree();
        _model = null;
        if (ModelFor(type) is { } scene)
        {
            _model = scene.Instantiate<Node3D>();
            Model.AddChild(_model);
            Hull.Visible = false;
            Model.Scale = Vector3.One; // modeled at its real size
            SelectionRing.Scale = Vector3.One * ScaleFor(type);
            return;
        }

        Hull.Visible = true;
        var color = ColorFor(type, IsPlayer);
        Hull.MaterialOverride = new StandardMaterial3D
        {
            AlbedoColor = color,
            Metallic = 0.4f,
            Roughness = 0.5f,
            EmissionEnabled = true, // placeholder hull: keep it readable from any angle
            Emission = color,
            EmissionEnergyMultiplier = 0.35f,
        };
        var scale = ScaleFor(type);
        Model.Scale = Vector3.One * scale;
        SelectionRing.Scale = Vector3.One * scale;
    }

    public void SetHealth(int hull, int shield)
    {
        HullPoints = hull;
        ShieldPoints = shield;
        SetBar(HullBarFill, Stats.MaxHull > 0 ? (float)hull / Stats.MaxHull : 0f);
        SetBar(ShieldBarFill, Stats.MaxShield > 0 ? (float)shield / Stats.MaxShield : 0f);
    }

    public void SetSelected(bool selected, bool attacking)
    {
        SelectionRing.Visible = selected;
        if (_ringMaterial is not null) _ringMaterial.AlbedoColor = attacking ? AttackingColor : SelectedColor;
    }

    /// <summary>A course from the server (spawn update or move).</summary>
    public void SetServerMove(MoveState move)
    {
        _serverMove = move;

        if (_predictedTarget is { } predicted && NetworkClient.LocalNowMs < _predictionExpiresLocalMs
            && (Steering || GameVector.Distance(move.To, predicted) > SameTargetTolerance))
            return; // answer to an older click (or the player is steering); the answer to the latest one is on its way

        _predictedTarget = null;
        Adopt(move);
    }

    /// <summary>Starts flying toward <paramref name="target"/> before the server confirms it.</summary>
    public void PredictMoveTo(GameVector target, double confirmWithinMs)
    {
        var now = ServerNow;
        var clamped = WorldConfig.ClampToMap(target);
        // Courses start on whole milliseconds: start the line slightly behind the ship so that it is exactly where
        // it is shown now (otherwise steering every frame while the button is held would nudge it up to 1 ms ahead
        // each time).
        var shown = ShownPosition(now);
        var start = (long)System.Math.Floor(now);
        var direction = clamped == shown ? GameVector.Zero : GameVector.Normalize(clamped - shown);
        var from = shown - direction * Stats.Speed * (float)((now - start) / 1000.0);
        _move = new MoveState(from, clamped, Stats.Speed, start);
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

        var moving = _move.IsMovingAt(now);
        var heading = moving ? YawOf(_move.Direction) : _yaw;
        var facing = false;
        if (FacedShip() is { } faced)
        {
            var toFaced = faced.GamePosition - GamePosition;
            if (toFaced.LengthSquared() > 0.25f)
            {
                heading = YawOf(GameVector.Normalize(toFaced));
                facing = true;
            }
        }
        // Facing a ship, it may fly sideways (e.g. circling it): then it leans the way it slides, not the way its
        // nose turns (circling clockwise turns the nose right but slides the ship to its left).
        GameVector? travel = facing ? (moving ? _move.Direction : GameVector.Zero) : null;
        for (var left = (float)delta; left > 0f; left -= MaxStep)
            StepTurn(Mathf.Min(left, MaxStep), heading, travel);
        _idle = Mathf.Lerp(_idle, moving ? 0f : 1f, 1f - Mathf.Exp(-IdleBlendSharpness * (float)delta));
        var t = (float)(NetworkClient.LocalNowMs / 1000.0) + _idlePhase;
        var bob = Mathf.Sin(t * Mathf.Tau / 3.6f) * IdleBobHeight * _idle;
        var rock = Mathf.Sin(t * Mathf.Tau / 4.7f + 1.3f) * IdleRollAmplitude * _idle;
        var nod = Mathf.Sin(t * Mathf.Tau / 5.9f + 0.4f) * IdlePitchAmplitude * _idle;
        Model.Position = new Vector3(0f, bob, 0f);
        // Euler order YXZ: yaw first, then pitch and roll about the ship's own axes.
        Model.Rotation = new Vector3(nod, _yaw, _bank + rock);
        _drones?.Place(_yaw, Radius, t);
        FaceCamera();
    }

    /// <summary>
    /// The camera's angle and distance change with the zoom: turn the bars to it, keep bars and name the same size on
    /// screen, and keep them just off the hull (above and below it on screen).
    /// </summary>
    private void FaceCamera()
    {
        if (GetViewport().GetCamera3D() is not { } camera) return;
        var view = camera.GlobalBasis;
        var size = Mathf.Min(1f, camera.GlobalPosition.DistanceTo(GlobalPosition) / LabelReferenceDistance);
        // How far the hull reaches up the screen: its length is foreshortened by the tilt, its height is not.
        var up = view.Y;
        var hullReach = Radius * Mathf.Abs(up.Z) + HullHalfHeight * Mathf.Abs(up.Y);
        Bars.Basis = view.Scaled(Vector3.One * size);
        Bars.Position = up * (hullReach + BarsGap * size);
        NameLabel.Scale = Vector3.One * size;
        NameLabel.Position = -up * (hullReach + NameGap * size);
    }

    /// <summary>This ship fired on <paramref name="target"/>: it turns to face it for a while.</summary>
    public void FaceAfterShot(ShipView target)
    {
        _shotTarget = target;
        _faceShotTargetUntilLocalMs = NetworkClient.LocalNowMs + FaceShotTargetMs;
    }

    private ShipView? FacedShip()
    {
        if (FaceTarget is { } target && IsInstanceValid(target) && !target.IsQueuedForDeletion()) return target;
        if (_shotTarget is { } shot && NetworkClient.LocalNowMs < _faceShotTargetUntilLocalMs
            && IsInstanceValid(shot) && !shot.IsQueuedForDeletion())
            return shot;
        return null;
    }

    /// <param name="travel">
    /// Direction of travel while facing another ship (zero when standing), or null when the ship simply turns toward
    /// where it flies.
    /// </param>
    private void StepTurn(float dt, float heading, GameVector? travel)
    {
        var remaining = Mathf.AngleDifference(_yaw, heading);
        var targetRate = Mathf.Clamp(remaining * TurnGain, -MaxTurnRate, MaxTurnRate);
        _yawRate = Mathf.Lerp(_yawRate, targetRate, 1f - Mathf.Exp(-TurnRateSharpness * dt));
        // Never turn past the heading in one step.
        var turn = _yawRate * dt;
        if (Mathf.Abs(turn) > Mathf.Abs(remaining)) turn = remaining;
        _yaw = Mathf.Wrap(_yaw + turn, -Mathf.Pi, Mathf.Pi);

        // Positive bank lifts the right wing (leans left). Turning left (positive rate): lean into the turn.
        float lean;
        if (travel is { } direction)
        {
            // Sliding sideways: lean toward the slide. The ship's right on the game plane is (cos yaw, -sin yaw).
            var slideLeft = -(direction.X * Mathf.Cos(_yaw) - direction.Y * Mathf.Sin(_yaw));
            lean = slideLeft * SlideBankGain;
        }
        else lean = _yawRate / FullBankTurnRate;
        var targetBank = Mathf.Clamp(lean, -1f, 1f) * MaxBank;
        var acceleration = BankStiffness * BankStiffness * (targetBank - _bank)
                           - 2f * BankDamping * BankStiffness * _bankVelocity;
        _bankVelocity += acceleration * dt;
        _bank += _bankVelocity * dt;
    }

    /// <summary>Shrinks a bar toward its left end. The camera never turns sideways, so local X is screen X.</summary>
    private static void SetBar(Node3D fill, float fraction)
    {
        fraction = Mathf.Clamp(fraction, 0f, 1f);
        fill.Visible = fraction > 0f;
        fill.Scale = new Vector3(Mathf.Max(fraction, 0.001f), 1f, 1f);
        fill.Position = fill.Position with { X = -(1f - fraction) * BarWidth / 2f };
    }

    public void SetClanTag(string tag)
    {
        ClanTag = tag;
        UpdateNameLabel();
    }

    public void SetGroupMember(bool member)
    {
        if (IsGroupMember == member) return;
        IsGroupMember = member;
        UpdateNameLabel();
    }

    private void UpdateNameLabel()
    {
        NameLabel.Text = ClanTag.Length > 0 ? $"[{ClanTag}] {ShipName}" : ShipName;
        NameLabel.Modulate = NameColor();
    }

    /// <summary>
    /// NPCs reddish; the player's group in the group color; pilots of other factions orange (they may attack outside
    /// safe zones); the rest pale blue.
    /// </summary>
    private Color NameColor()
    {
        if (Kind == EntityKind.Npc) return new Color(1f, 0.65f, 0.55f);
        if (IsGroupMember && !IsPlayer) return GroupColor;
        var ownFaction = NetworkClient.Instance.Welcome?.Faction;
        return !IsPlayer && ownFaction is { } own && Faction != own
            ? new Color(1f, 0.55f, 0.2f)
            : new Color(0.85f, 0.92f, 1f);
    }

    private static Color ColorFor(ShipType type, bool isPlayer) => type switch
    {
        ShipType.Drifter => DrifterColor,
        ShipType.Marauder => MarauderColor,
        ShipType.Skitter => new Color(0.6f, 0.95f, 0.4f),
        ShipType.Hornet => new Color(1f, 0.55f, 0.15f),
        ShipType.Brute => new Color(0.75f, 0.35f, 0.2f),
        ShipType.Warden => new Color(0.4f, 0.55f, 1f),
        ShipType.Ravager => new Color(0.85f, 0.2f, 0.75f),
        ShipType.Colossus => new Color(0.95f, 0.95f, 0.95f),
        _ when isPlayer => PlayerColor,
        ShipType.Lancer => LancerColor,
        ShipType.Bastion => BastionColor,
        _ => OtherPlayerColor,
    };

    private PackedScene? ModelFor(ShipType type) => _modelOverride ?? type switch
    {
        ShipType.Starter => StarterModel,
        _ => null,
    };

    /// <summary>
    /// Shows another model instead of the ship type's own (dev model showroom); null goes back to the type's model.
    /// Only the look changes: stats, hitbox and everything the server knows stay the same.
    /// </summary>
    public void SetModelOverride(PackedScene? scene)
    {
        if (_modelOverride == scene) return;
        _modelOverride = scene;
        ApplyModel();
    }

    private static float ScaleFor(ShipType type) => type switch
    {
        ShipType.Drifter => 0.8f,
        ShipType.Marauder => 1.4f,
        ShipType.Skitter => 1f,
        ShipType.Hornet => 1.2f,
        ShipType.Brute => 1.9f,
        ShipType.Warden => 2.2f,
        ShipType.Ravager => 2.5f,
        ShipType.Colossus => 4f,
        ShipType.Lancer => 1.2f,
        ShipType.Bastion => 1.5f,
        _ => 1f,
    };

    /// <summary>Yaw that points the model's forward (-Z) along a game-plane direction.</summary>
    private static float YawOf(GameVector direction) => Mathf.Atan2(-direction.X, -direction.Y);
}
