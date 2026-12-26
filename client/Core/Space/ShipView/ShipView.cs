using System;
using System.Collections.Generic;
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
/// Shows one ship: model, drones and selection ring in 3D, while <see cref="SpaceOverlay"/> draws its name and its
/// hull and shield bars on screen. The model and the drones are not nodes: every frame they go to the
/// <see cref="SpaceRenderer"/>'s batches, so all ships of a type are one draw call. Its position comes from a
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

    // Banking: a clear lean into a real turn. Small corrections of the course do not lean the ship: the lean grows with
    // how far it turned just now (LevelTurn, FullBankTurn), and levels out within about a fifth of a second after the turn.
    private const float MaxBank = 0.35f;         // ~20°
    /// <summary>Turn rate (rad/s) from which the ship leans by the full <see cref="MaxBank"/>.</summary>
    private const float FullBankTurnRate = 2.5f;
    /// <summary>Turned by less than this just now (rad, 15°) the ship stays level...</summary>
    private const float LevelTurn = 0.26f;
    /// <summary>...and from this on (45°) it leans fully.</summary>
    private const float FullBankTurn = 0.79f;
    /// <summary>How fast the angle turned is forgotten (1/s): a long, steady curve still leans the ship, a slight one does not.</summary>
    private const float TurnForgetting = 3f;
    /// <summary>Lean per share of the speed that goes sideways; from about two thirds sideways the lean is full.</summary>
    private const float SlideBankGain = 1.5f;
    private const float BankStiffness = 22f;     // natural frequency, rad/s
    private const float BankDamping = 0.85f;     // just under critical: settles without visible sway
    private const float MaxStep = 1f / 60f;      // integrate in small steps so a slow frame stays stable
    private const float SameTargetTolerance = 0.5f;
    /// <summary>
    /// The player's own ship keeps its predicted course when the server's ends at the same point at the same speed
    /// and the two are at most this far apart now (m); see <see cref="KeepsOwnCourse"/>.
    /// </summary>
    private const float KeepOwnCourseWithin = 8f;
    // Idle sway: a ship standing still bobs and rocks gently (each ship on its own beat), and settles while it flies.
    private const float IdleBobHeight = 0.15f;       // m
    private const float IdleRollAmplitude = 0.045f;  // rad, ~2.5°
    private const float IdlePitchAmplitude = 0.03f;  // rad, ~1.7°
    private const float IdleBlendSharpness = 2.5f;   // how fast the sway comes and goes

    private static readonly Color PlayerColor = new(0.35f, 0.8f, 1f);
    private static readonly Color OtherPlayerColor = new(0.55f, 1f, 0.55f);
    private static readonly Color PassiveColor = new(0.95f, 0.8f, 0.3f);
    private static readonly Color AggressiveColor = new(1f, 0.3f, 0.25f);
    private static readonly Color LancerColor = new(0.45f, 0.65f, 1f);
    private static readonly Color BastionColor = new(0.7f, 0.55f, 1f);
    internal static readonly Color SelectedColor = new(1f, 1f, 1f, 0.85f);
    /// <summary>Names of the player's group members (also on the minimap).</summary>
    public static readonly Color GroupColor = new(1f, 0.5f, 0.9f);
    internal static readonly Color AttackingColor = new(1f, 0.2f, 0.15f, 0.95f);

    /// <summary>
    /// Turns toward the direction of travel (or the ship it fires on) and sways; the model is drawn where it is.
    /// It has no meshes of its own.
    /// </summary>
    [Export] public Node3D Model { get; set; } = null!;
    /// <summary>The placeholder hull of ship types without a model: never shown itself, its mesh and place are drawn in a batch.</summary>
    [Export] public MeshInstance3D Hull { get; set; } = null!;
    [Export] public MeshInstance3D SelectionRing { get; set; } = null!;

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
    /// <summary>For a pet, its pilot's ship (0 otherwise).</summary>
    public int OwnerId { get; private set; }
    /// <summary>The player's own pet.</summary>
    public bool IsOwnPet => Kind == EntityKind.Pet && OwnerId != 0 && OwnerId == NetworkClient.Instance.PlayerEntityId;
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
    /// <summary>Where the ore lies that it mines, which it faces the same way (null: none).</summary>
    public GameVector? FaceOre { get; set; }
    /// <summary>Rough radius of the ship's body in metres, for picking it with the pointer.</summary>
    public float Radius => 4.5f * ScaleFor(Type);
    public int ShieldPoints { get; private set; }
    /// <summary>Name as shown (with the clan tag) and its color; drawn by <see cref="SpaceOverlay"/>.</summary>
    public string DisplayName { get; private set; } = "";
    public Color DisplayColor { get; private set; } = Colors.White;
    /// <summary>How full the bars are, 0..1.</summary>
    public float HullFraction { get; private set; }
    public float ShieldFraction { get; private set; }
    /// <summary>Where the ship was drawn this frame, in world space (read without asking the engine).</summary>
    public Vector3 WorldPosition { get; private set; }

    /// <summary>The ships in the scene tree, for <see cref="SpaceOverlay"/>.</summary>
    public static IReadOnlyList<ShipView> Live => LiveShips;
    private static readonly List<ShipView> LiveShips = [];
    private static readonly Dictionary<Color, StandardMaterial3D> HullMaterials = new();

    private MoveState _move;          // course being shown
    private MoveState _serverMove;    // latest course from the server
    private GameVector _errorOffset;
    private float _yaw;
    private float _yawRate;      // rad/s, positive = turning left (counter-clockwise seen from above)
    private float _bank;         // rad, roll about the ship's forward axis; positive = right wing up
    private float _bankVelocity;
    /// <summary>How far the ship turned just now (rad; left and right cancel out), fading by <see cref="TurnForgetting"/>.</summary>
    private float _turned;
    private float _idle;          // 0 flying .. 1 standing: how much of the idle sway shows
    private float _idlePhase;     // seconds; spreads the ships' sway apart
    private GameVector? _predictedTarget;
    private double _predictionExpiresLocalMs;
    /// <summary>Whether this ship's moves are predicted (the player's own ship).</summary>
    private bool _predicts;
    private StandardMaterial3D? _ringMaterial;
    /// <summary>Batches the ship's model is drawn with, and where each part sits in the model.</summary>
    private (InstanceBatch Batch, Transform3D Local)[] _parts = [];
    /// <summary>Where the weapons on the model fire from, relative to the model.</summary>
    private Vector3[] _muzzles = [];
    private PackedScene? _modelOverride;
    private DroneFormation? _drones;
    private WarpGlow? _warpGlow;
    private ShipView? _shotTarget;            // the ship this one last fired on...
    private double _faceShotTargetUntilLocalMs; // ...and until when it keeps facing it
    /// <summary>How long a ship keeps facing the ship it fired on (they fire about once a second).</summary>
    private const double FaceShotTargetMs = 1500;

    private static double ServerNow => NetworkClient.Instance.FrameServerMs;

    /// <summary>Where the ship is shown right now, on the game plane.</summary>
    public GameVector GamePosition => ShownPosition(ServerNow);

    /// <summary>Where the ship is heading (its own position when it stands still).</summary>
    public GameVector Destination => _move.To;

    public override void _EnterTree() => LiveShips.Add(this);

    public override void _ExitTree() => LiveShips.Remove(this);

    public void Setup(EntitySpawnPacket spawn, bool isPlayer)
    {
        EntityId = spawn.EntityId;
        Kind = spawn.Kind;
        Faction = spawn.Faction;
        ShipName = spawn.Name;
        IsPlayer = isPlayer;
        OwnerId = spawn.OwnerId;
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
        _yawRate = _bank = _bankVelocity = _turned = 0f;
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
        _drones.SetDrones(drones, DroneLook.Formation(look));
    }

    /// <summary>The ship gets ready to warp, as everyone sees by its glow.</summary>
    public bool IsWarping { get; private set; }

    /// <summary>Its glow: closing in while it gets ready, flying off for a while once it has come out.</summary>
    public void SetWarpSign(WarpSign sign)
    {
        if (sign == WarpSign.Preparing && IsWarping) return;
        IsWarping = sign == WarpSign.Preparing;
        // The glow of an arrival goes by itself.
        if (IsInstanceValid(_warpGlow)) _warpGlow!.QueueFree();
        _warpGlow = sign == WarpSign.None ? null : WarpGlow.Around(this, arriving: sign == WarpSign.Arriving);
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
        Hull.Visible = false; // drawn in a batch below
        _muzzles = [];
        if (SpaceRenderer.Current is not { } renderer)
        {
            _parts = [];
            return;
        }
        if (ModelFor(type) is { } scene)
        {
            var parts = ModelParts.Of(scene);
            _muzzles = ModelParts.MuzzlesOf(scene);
            _parts = new (InstanceBatch, Transform3D)[parts.Length];
            for (var i = 0; i < parts.Length; i++)
                _parts[i] = (renderer.Batch(parts[i].Mesh, parts[i].Material), parts[i].Local);
            // Modeled at its real size; the stand-in pet model is a full ship, so it is made smaller.
            Model.Scale = Vector3.One * (_modelOverride is null && type == ShipType.Pet ? DevPetModelScale : 1f);
            SelectionRing.Scale = Vector3.One * ScaleFor(type);
            return;
        }

        var color = ColorFor(type, IsPlayer);
        if (!HullMaterials.TryGetValue(color, out var material))
            HullMaterials[color] = material = new StandardMaterial3D
            {
                AlbedoColor = color,
                Metallic = 0.4f,
                Roughness = 0.5f,
                EmissionEnabled = true, // placeholder hull: keep it readable from any angle
                Emission = color,
                EmissionEnergyMultiplier = 0.35f,
            };
        _parts = [(renderer.Batch(Hull.Mesh, material), Hull.Transform)];
        var scale = ScaleFor(type);
        Model.Scale = Vector3.One * scale;
        SelectionRing.Scale = Vector3.One * scale;
    }

    public void SetHealth(int hull, int shield)
    {
        HullPoints = hull;
        ShieldPoints = shield;
        HullFraction = Stats.MaxHull > 0 ? Mathf.Clamp((float)hull / Stats.MaxHull, 0f, 1f) : 0f;
        ShieldFraction = Stats.MaxShield > 0 ? Mathf.Clamp((float)shield / Stats.MaxShield, 0f, 1f) : 0f;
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
        if (!KeepsOwnCourse(move)) Adopt(move);
    }

    /// <summary>
    /// Whether the player's own ship keeps the course it predicted instead of taking the server's: when both end at the
    /// same point at the same speed and are close now. They differ only in timing (the frame clock is a little off
    /// from the server's, and a held press curves locally between sends); taking the server's then would push the ship
    /// a little back or forth, which shows most where it stops: it would slide after coming to rest.
    /// </summary>
    private bool KeepsOwnCourse(MoveState move) =>
        _predicts
        && GameVector.Distance(move.To, _move.To) <= SameTargetTolerance
        && System.MathF.Abs(move.Speed - _move.Speed) < 0.01f
        && GameVector.Distance(move.PositionAt(ServerNow), ShownPosition(ServerNow)) <= KeepOwnCourseWithin;

    /// <summary>Starts flying toward <paramref name="target"/> before the server confirms it.</summary>
    public void PredictMoveTo(GameVector target, double confirmWithinMs)
    {
        var now = ServerNow;
        var clamped = target;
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
        _predicts = true;
    }

    public override void _Process(double delta)
    {
        // The server never confirmed the prediction (e.g. the command was dropped): follow the server.
        if (_predictedTarget is not null && NetworkClient.LocalNowMs >= _predictionExpiresLocalMs)
        {
            _predictedTarget = null;
            if (_move != _serverMove && !KeepsOwnCourse(_serverMove)) Adopt(_serverMove);
        }

        _errorOffset *= Mathf.Exp(-ErrorDecayPerSecond * (float)delta);
        UpdateTransform(delta);
        Draw();
    }

    /// <summary>Puts this frame's model and drones in their batches.</summary>
    private void Draw()
    {
        var ship = GlobalTransform;
        WorldPosition = ship.Origin;
        var model = ship * Model.Transform;
        foreach (var (batch, local) in _parts) batch.Add(model * local);
        _drones?.Draw();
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
        if ((FacedShip()?.GamePosition ?? FaceOre) is { } faced)
        {
            var toFaced = faced - GamePosition;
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
        _drones?.Place(_yaw, t, bob);
    }

    /// <summary>How many weapons its model shows; without any, its shots leave from its middle.</summary>
    public int MuzzleCount => _muzzles.Length;

    /// <summary>Where the muzzle of that weapon is now, in world space (the ship's middle if its model has changed since).</summary>
    public Vector3 MuzzlePosition(int weapon) =>
        weapon < _muzzles.Length ? GlobalTransform * Model.Transform * _muzzles[weapon] : GlobalPosition;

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
        _turned = (_turned + turn) * Mathf.Exp(-TurnForgetting * dt);

        // Positive bank lifts the right wing (leans left). Turning left (positive rate): lean into the turn.
        float lean;
        if (travel is { } direction)
        {
            // Sliding sideways: lean toward the slide. The ship's right on the game plane is (cos yaw, -sin yaw).
            var slideLeft = -(direction.X * Mathf.Cos(_yaw) - direction.Y * Mathf.Sin(_yaw));
            lean = slideLeft * SlideBankGain;
        }
        else lean = Mathf.Clamp(_yawRate / FullBankTurnRate, -1f, 1f) * Mathf.SmoothStep(LevelTurn, FullBankTurn, Mathf.Abs(_turned));
        var targetBank = Mathf.Clamp(lean, -1f, 1f) * MaxBank;
        var acceleration = BankStiffness * BankStiffness * (targetBank - _bank)
                           - 2f * BankDamping * BankStiffness * _bankVelocity;
        _bankVelocity += acceleration * dt;
        _bank += _bankVelocity * dt;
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
        DisplayName = ClanTag.Length > 0 ? $"[{ClanTag}] {ShipName}" : ShipName;
        DisplayColor = NameColor();
    }

    /// <summary>
    /// NPCs reddish; the player's group in the group color; pilots of other factions orange (they may attack outside
    /// safe zones); the rest pale blue.
    /// </summary>
    private Color NameColor()
    {
        if (Kind == EntityKind.Npc)
            return ShipCatalog.RankOf(Type) switch
            {
                ShipRank.Boss => new Color(1f, 0.82f, 0.3f),
                ShipRank.Uber => new Color(1f, 0.35f, 0.85f),
                _ => new Color(1f, 0.65f, 0.55f),
            };
        if (IsOwnPet) return new Color(0.45f, 1f, 0.85f);
        if (IsGroupMember && !IsPlayer) return GroupColor;
        var ownFaction = NetworkClient.Instance.Welcome?.Faction;
        return !IsPlayer && ownFaction is { } own && Faction != own
            ? new Color(1f, 0.55f, 0.2f)
            : new Color(0.85f, 0.92f, 1f);
    }

    /// <summary>A boss or an uber looks like its kind, darker and redder (an uber more so).</summary>
    private static Color ColorFor(ShipType type, bool isPlayer) => ShipCatalog.RankOf(type) switch
    {
        ShipRank.Boss => KindColor(ShipCatalog.KindOf(type), false).Lerp(new Color(1f, 0.75f, 0.2f), 0.35f),
        ShipRank.Uber => KindColor(ShipCatalog.KindOf(type), false).Lerp(new Color(0.8f, 0.1f, 0.6f), 0.5f),
        _ => KindColor(type, isPlayer),
    };

    private static Color KindColor(ShipType type, bool isPlayer) => type switch
    {
        ShipType.Ikarus => PassiveColor,
        ShipType.Hermes => new Color(0.6f, 0.95f, 0.4f),
        ShipType.Spartakus => AggressiveColor,
        ShipType.Atalanta => new Color(1f, 0.55f, 0.15f),
        ShipType.Atlas => new Color(0.55f, 0.6f, 0.7f),
        ShipType.Attila => new Color(0.75f, 0.35f, 0.2f),
        ShipType.Athena => new Color(0.9f, 0.85f, 0.6f),
        ShipType.Leonidas => new Color(0.8f, 0.15f, 0.15f),
        ShipType.Fenrir => new Color(0.4f, 0.55f, 1f),
        ShipType.Ymir => new Color(0.7f, 0.9f, 1f),
        ShipType.Kybele => new Color(0.85f, 0.2f, 0.75f),
        ShipType.Korybant => new Color(0.95f, 0.95f, 0.95f),
        ShipType.Maya => new Color(0.3f, 0.85f, 0.75f),
        ShipType.Korsar => new Color(0.75f, 0.2f, 0.15f),
        ShipType.Turgut => new Color(0.6f, 0.52f, 0.42f),
        ShipType.Barbaros => new Color(0.42f, 0.22f, 0.36f),
        ShipType.Pet => new Color(0.35f, 0.95f, 0.8f),
        _ when isPlayer => PlayerColor,
        ShipType.Lancer => LancerColor,
        ShipType.Bastion => BastionColor,
        ShipType.Falcon => new Color(0.4f, 0.95f, 0.95f),
        ShipType.Titan => new Color(1f, 0.65f, 0.35f),
        ShipType.Admiral => new Color(1f, 0.85f, 0.45f),
        ShipType.Mole or ShipType.Mule or ShipType.Mammoth => new Color(0.85f, 0.7f, 0.35f),
        _ => OtherPlayerColor,
    };

    private PackedScene? ModelFor(ShipType type) => _modelOverride ?? type switch
    {
        ShipType.Starter => StarterModel,
        ShipType.Pet => DevPetModel.Value,
        _ => null,
    };

    /// <summary>
    /// Test stand-in for the pet's model, until it has its own: a showroom model from the git-ignored reference
    /// folder, so only in the editor and only where the folder is; elsewhere the pet keeps its placeholder hull.
    /// </summary>
    private const string DevPetModelPath = "res://Assets/_Reference/Showroom/piranha.glb";
    /// <summary>The stand-in is about 6 m long; this makes it about 4.2 m, smaller than its pilot's ship.</summary>
    private const float DevPetModelScale = 0.7f;
    private static readonly Lazy<PackedScene?> DevPetModel = new(() =>
        OS.HasFeature("editor") && ResourceLoader.Exists(DevPetModelPath) ? ResourceLoader.Load<PackedScene>(DevPetModelPath) : null);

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

    /// <summary>Size against the starter ship: a boss 1.35 times its kind, an uber 1.7 times.</summary>
    private static float ScaleFor(ShipType type) => ShipCatalog.RankOf(type) switch
    {
        ShipRank.Boss => 1.35f * KindScale(ShipCatalog.KindOf(type)),
        ShipRank.Uber => 1.7f * KindScale(ShipCatalog.KindOf(type)),
        _ => KindScale(type),
    };

    private static float KindScale(ShipType type) => type switch
    {
        ShipType.Ikarus => 0.8f,
        ShipType.Hermes => 1f,
        ShipType.Spartakus => 1.3f,
        ShipType.Atalanta => 1.7f,
        ShipType.Atlas => 3f,
        ShipType.Attila => 1.8f,
        ShipType.Athena => 3.2f,
        ShipType.Leonidas => 3f,
        ShipType.Fenrir => 1.9f,
        ShipType.Ymir => 3.6f,
        ShipType.Kybele => 1.7f,
        ShipType.Korybant => 5.5f,
        ShipType.Maya => 1.6f,
        ShipType.Korsar => 1.9f,
        ShipType.Turgut => 2.6f,
        ShipType.Barbaros => 4f,
        ShipType.Pet => 0.55f,
        ShipType.Lancer => 1.2f,
        ShipType.Bastion => 1.5f,
        ShipType.Falcon => 1.6f,
        ShipType.Titan => 1.85f,
        ShipType.Admiral => 2.1f,
        ShipType.Mole => 1.3f,
        ShipType.Mule => 1.7f,
        ShipType.Mammoth => 2.2f,
        _ => 1f,
    };

    /// <summary>Yaw that points the model's forward (-Z) along a game-plane direction.</summary>
    private static float YawOf(GameVector direction) => Mathf.Atan2(-direction.X, -direction.Y);
}
