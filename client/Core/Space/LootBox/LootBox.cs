using System.Collections.Generic;
using Godot;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using GameVector = System.Numerics.Vector2;

namespace SpaceMMO.Client.Space;

/// <summary>
/// A box of materials an NPC left behind for the player (only the killer sees it). It turns and bobs so it stands
/// out; clicking it sends the ship right onto it, where the server lets the player collect it. Built in code: a glowing cube in a faint halo,
/// drawn in two batches shared by all boxes (<see cref="SpaceRenderer"/>).
/// <para>
/// Ore (<see cref="Ore"/> set) is not picked up but targeted and mined from a distance, by anyone (<see cref="MiningBeam"/>): a slowly
/// tumbling clump of stones with what it holds showing in it (<see cref="OreLook"/>), small or large by how much that is,
/// shrinking as it is mined.
/// </para>
/// <para>
/// A wreck (<see cref="WreckOf"/> set) is what is left of a pilot's ship (<see cref="WreckLook"/>). It is collected like a box, by
/// anyone; the overlay writes whose it was under it.
/// </para>
/// </summary>
[GlobalClass]
public partial class LootBox : Node3D
{
    private const float Size = 1.6f;
    private static readonly Color BoxColor = new(0.35f, 1f, 0.7f);
    private static readonly Color BlueprintColor = new(0.35f, 0.6f, 1f);
    private static Mesh? _box;
    private static Mesh? _halo;
    private static (StandardMaterial3D Box, StandardMaterial3D Halo)? _plain;
    private static (StandardMaterial3D Box, StandardMaterial3D Halo)? _withBlueprint;

    private InstanceBatch? _cube;
    private InstanceBatch? _glow;
    private OreLook? _look;
    private WreckLook? _wreck;
    private float _phase;

    /// <summary>
    /// How far below the ships' plane collectables are shown: the ship goes to the exact point and seems to take the
    /// box from below it.
    /// </summary>
    public const float Depth = 9f;

    public int LootId { get; set; }
    /// <summary>A blueprint copy is in the box: it shines in another color.</summary>
    public bool Blueprint { get; set; }
    /// <summary>The pilot whose ship this was (null: not a wreck), and the model of that ship.</summary>
    public string? WreckOf { get; set; }
    public ShipType WreckShip { get; set; }
    /// <summary>The ore's id (0: a loot box).</summary>
    public int OreId { get; set; }
    /// <summary>What the ore is (only with <see cref="OreId"/>).</summary>
    public MaterialType Ore { get; set; }
    /// <summary>How many units the ore holds: more is drawn bigger and takes longer to mine.</summary>
    public int OreAmount { get; set; } = 1;

    /// <summary>One of the large ones (an asteroid).</summary>
    public bool Rock { get; set; }

    /// <summary>The radius (m) ore is drawn with and clicked in: 40 units 2, 150 units 2.7, 1000 units 4.3, 2500 units 5.4.</summary>
    public float OreRadius => 0.5f + 0.55f * Mathf.Pow(OreAmount, 0.28f);

    /// <summary>The radius (m) it can be clicked in, however far the camera is; 0: small, only the usual reach of the pointer.</summary>
    public float ClickRadius => OreId != 0 ? OreRadius : _wreck?.Radius ?? 0f;

    /// <summary>Where it lies, in game coordinates.</summary>
    public GameVector GamePosition { get; set; }

    /// <summary>The box the player's ship was sent to collect (null: none).</summary>
    public static LootBox? Claimed { get; private set; }

    /// <summary>
    /// How far the gathering of the claimed box has come (0..1) while the ship sits on it, or −1. Only a picture of
    /// the server's wait (<see cref="MaterialCatalog.LootGatherMs"/>): the
    /// server takes it when its own timer runs out.
    /// </summary>
    public float GatherProgress { get; private set; } = -1f;

    /// <summary>Within this of it the ship gathers (the server's <c>Map.LootPickupRange</c>).</summary>
    private const float PickupRange = 1.5f;
    private double _gathered;

    /// <summary>The player sent the ship to collect this box.</summary>
    public static void Claim(LootBox box)
    {
        if (Claimed is { } old && old != box) old.GatherProgress = -1f;
        if (Claimed != box) box._gathered = 0;
        Claimed = box;
    }

    /// <summary>The wrecks in the scene tree, for <see cref="SpaceOverlay"/> and the minimap.</summary>
    public static IReadOnlyList<LootBox> Wrecks => LiveWrecks;
    private static readonly List<LootBox> LiveWrecks = [];

    public override void _EnterTree()
    {
        if (WreckOf is not null) LiveWrecks.Add(this);
    }

    public override void _ExitTree()
    {
        LiveWrecks.Remove(this);
        if (Claimed == this) Claimed = null;
    }

    /// <summary>Follows the player's ship onto the claimed box; another destination gives the claim up.</summary>
    private void TrackGathering(double delta)
    {
        ShipView? me = null;
        foreach (var ship in ShipView.Live)
            if (ship.IsPlayer) { me = ship; break; }
        if (me is null || GameVector.Distance(me.Destination, GamePosition) > 0.5f)
        {
            Claimed = null;
            GatherProgress = -1f;
            return;
        }
        if (GameVector.Distance(me.GamePosition, GamePosition) > PickupRange)
        {
            _gathered = 0;
            GatherProgress = -1f;
            return;
        }
        _gathered += delta;
        GatherProgress = Mathf.Min(1f, (float)(_gathered * 1000.0 / MaterialCatalog.LootGatherMs));
    }

    private MeshInstance3D? _ring;

    /// <summary>The ring round ore that is the player's target, as under ships: red while it is mined.</summary>
    public void SetSelected(bool selected, bool mining)
    {
        if (_ring is null)
        {
            if (!selected) return;
            _ring = new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = 0.94f, OuterRadius = 1f, Rings = 48, RingSegments = 6 },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                },
            };
            AddChild(_ring);
        }
        _ring.Visible = selected;
        _ring.Scale = Vector3.One * (OreRadius * 1.3f + 0.6f);
        ((StandardMaterial3D)_ring.MaterialOverride).AlbedoColor = mining ? ShipView.AttackingColor : ShipView.SelectedColor;
    }

    public override void _Ready()
    {
        _phase = GD.Randf() * Mathf.Tau;
        if (OreId != 0)
        {
            _look = OreLook.Of(Ore);
            return;
        }
        if (WreckOf is not null)
        {
            _wreck = new WreckLook(WreckShip, LootId);
            return;
        }
        _box ??= new BoxMesh { Size = Vector3.One * Size };
        _halo ??= new SphereMesh { Radius = Size * 1.3f, Height = Size * 2.6f, RadialSegments = 16, Rings = 8 };
        var (box, halo) = Blueprint ? _withBlueprint ??= Materials(BlueprintColor) : _plain ??= Materials(BoxColor);
        _cube = SpaceRenderer.Current?.Batch(_box, box);
        _glow = SpaceRenderer.Current?.Batch(_halo, halo);
    }

    private static (StandardMaterial3D Box, StandardMaterial3D Halo) Materials(Color color) => (
        new StandardMaterial3D
        {
            AlbedoColor = color,
            Metallic = 0.4f,
            Roughness = 0.3f,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = 1.4f,
        },
        new StandardMaterial3D
        {
            AlbedoColor = color with { A = 0.12f },
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Front,
        });

    public override void _Process(double delta)
    {
        _phase += (float)delta;
        if (Claimed == this) TrackGathering(delta);
        var at = GlobalTransform;
        if (_look is not null)
        {
            var tumble = Basis.FromEuler(new Vector3(_phase * 0.11f + OreId, _phase * 0.17f, OreId * 1.7f));
            _look.Draw(at * new Transform3D(tumble.Scaled(Vector3.One * OreRadius), Vector3.Zero), OreId);
            return;
        }
        if (_wreck is not null)
        {
            _wreck.Draw(at, _phase);
            return;
        }
        var cube = new Transform3D(Basis.FromEuler(new Vector3(0.6f, _phase * 1.4f, 0.3f)),
            new Vector3(0f, Mathf.Sin(_phase * 2f) * 0.25f, 0f));
        _cube?.Add(at * cube);
        _glow?.Add(at);
    }
}
